using System.Collections.Generic;
using UnityEngine;

// 봇의 일꾼 살림: 죽은 만큼 다시 뽑고, 거점이 늘면 더 뽑고, 거점마다 나눠 배치하고, 습격을 받으면 대피시킨다.
// 직접 조작하는 플레이어에게는 쓰지 않는다(일꾼은 직접 뽑는다).
public class WorkerCare
{
    public const int MAIN_WORKERS = 12, OUTPOST_WORKERS = 8, RICH_OUTPOST_WORKERS = 12, MAX_WORKERS = 40;
    private const float DANGER = 7f, SAVE_AFTER = 15f;

    private readonly string team;
    private float careTimer, lastBought;
    private readonly List<WorkerAbility> workers = new List<WorkerAbility>();
    private readonly HashSet<WorkerAbility> fled = new HashSet<WorkerAbility>();

    public int Target { get; private set; }
    public int Count { get; private set; } // 살아 있는 일꾼과 예약 중인 일꾼

    public WorkerCare(string teamTag)
    {
        team = teamTag;
        lastBought = Time.time;
    }

    private static bool Productive(BaseController b) => b.HasIronNear || b.HasOilNear;

    // 중앙 거점(y=0)은 자원이 두 배라 일꾼을 더 둔다.
    private static int Quota(BaseController b, int main) =>
        !b.isOutpost ? main : Mathf.Abs(b.transform.position.y) < 6f ? RICH_OUTPOST_WORKERS : OUTPOST_WORKERS;

    private bool Mine(BaseController b) => b != null && b.isConstructed && b.CompareTag(team);

    private bool Threatened(Vector3 point, float range)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isDecoy && !u.CompareTag(team) && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType) &&
                (u.transform.position - point).sqrMagnitude < range * range) return true;
        return false;
    }

    private void Census()
    {
        workers.Clear();
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(team) || !UnitKinds.IsWorker(u.unitType)) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w != null) workers.Add(w);
        }
        int count = workers.Count;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(team))
                foreach (var u in b.garrisonedUnits)
                    if (u != null && !u.isDead && UnitKinds.IsWorker(u.unitType)) count++;
        foreach (var order in SpawnManager.I.Orders(team))
            if (UnitKinds.IsWorker(order.data.type)) count++;
        Count = count;
    }

    private int QueuedWorkers()
    {
        int n = 0;
        foreach (var order in SpawnManager.I.Orders(team))
            if (UnitKinds.IsWorker(order.data.type)) n++;
        return n;
    }

    private static int MainQuota(int planned) => Mathf.Max(planned, MAIN_WORKERS);

    // 지금 거점 수에 알맞은 일꾼 수. 본진이 없으면 0.
    public static int Recommended(string team, int planned)
    {
        int target = 0;
        bool hasMain = false;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag(team) || (b.isOutpost && !Productive(b))) continue;
            target += Quota(b, MainQuota(planned));
            hasMain |= !b.isOutpost;
        }
        return hasMain ? Mathf.Min(target, MAX_WORKERS) : 0;
    }

    // 필요한 일꾼을 예약한다. true면 일꾼 값을 모으는 중이니 다른 곳에 자원을 쓰지 말라는 뜻.
    public bool Produce(int planned, UnitType type, bool mayAct, out bool bought)
    {
        bought = false;
        if (SpawnManager.I == null) return false;
        Census();

        Target = Recommended(team, planned);
        if (Target == 0) return false;
        if (Count >= Target) { lastBought = Time.time; return false; }

        // 절반 아래로 떨어지면 비상: 한꺼번에 여럿 예약하고 병력보다 먼저 만든다.
        bool crisis = Count < Target / 2;
        if (QueuedWorkers() >= (crisis ? 3 : 1)) return false;

        var data = SpawnManager.I.GetUnitDataByType(type);
        if (data == null) return false;
        bool affordable = team == "Player"
            ? ResourceManager.I != null && ResourceManager.I.CheckCost(data.ironCost, data.oilCost)
            : EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost);

        // 본진이 공격받는 중에는 병력이 먼저다.
        bool underAttack = false;
        foreach (var b in BaseController.activeBases)
            if (Mine(b) && !b.isOutpost && Threatened(b.transform.position, 12f)) underAttack = true;

        if (affordable && mayAct)
        {
            if (!SpawnManager.I.ReserveWorkerFirst(data, team)) return false;
            bought = true;
            lastBought = Time.time;
            Count++;
            return false;
        }
        return !underAttack && (crisis || (!affordable && Time.time - lastBought > SAVE_AFTER));
    }

    // 1초마다: 습격받는 일꾼은 대피시키고, 거점 사이의 인원을 맞춘다.
    public void Manage(int planned)
    {
        careTimer += Time.deltaTime;
        if (careTimer < 1f || SpawnManager.I == null) return;
        careTimer = 0f;
        Census();
        Evacuate();
        Balance(planned);
    }

    private static bool Busy(WorkerAbility w) =>
        w.currentState == WorkerState.Building || w.currentState == WorkerState.Repairing || w.currentState == WorkerState.Attack;

    // 적 전투 병력이 다가온 거점의 일꾼은 안전한 거점으로 옮기고, 적이 물러가면 다시 나눠진다.
    private void Evacuate()
    {
        fled.RemoveWhere(w => w == null || w.owner.isDead);
        foreach (var w in workers)
        {
            var home = w.assignedBase;
            if (home == null || Busy(w) || !Threatened(w.transform.position, DANGER)) continue;
            BaseController safe = null;
            float near = float.MaxValue;
            foreach (var b in BaseController.activeBases)
            {
                if (!Mine(b) || b == home || !Productive(b) || Threatened(b.transform.position, 9f)) continue;
                float d = (b.transform.position - w.transform.position).sqrMagnitude;
                if (d < near) { near = d; safe = b; }
            }
            if (safe == null) continue;
            Send(w, safe);
            fled.Add(w);
        }
    }

    private void Balance(int planned)
    {
        var bases = new List<BaseController>();
        int total = 0;
        foreach (var b in BaseController.activeBases)
        {
            if (!Mine(b) || !Productive(b) || Threatened(b.transform.position, 9f)) continue;
            bases.Add(b);
            total += Quota(b, MainQuota(planned));
        }
        if (bases.Count < 2) return;

        // 인원이 모자라면 정원 비율대로 나눈다.
        BaseController most = null, least = null;
        float over = 0f, under = 0f;
        foreach (var b in bases)
        {
            float share = (float)workers.Count * Quota(b, MainQuota(planned)) / total;
            int here = 0;
            foreach (var w in workers) if (w.assignedBase == b) here++;
            float gap = here - share;
            if (gap > over) { over = gap; most = b; }
            if (-gap > under) { under = -gap; least = b; }
        }
        if (most == null || least == null || over < 1f || under < 1f) return;

        int move = Mathf.Min(3, Mathf.FloorToInt(Mathf.Min(over, under)));
        foreach (var w in workers)
        {
            if (move <= 0) break;
            if (w.assignedBase != most || Busy(w)) continue;
            Send(w, least);
            move--;
        }
    }

    private static void Send(WorkerAbility w, BaseController to)
    {
        var want = w.targetResourceType;
        if (to.GetAvailableResource(want) == null) want = want == ResourceType.Iron ? ResourceType.Oil : ResourceType.Iron;
        w.TransferBase(to);
        w.SetStateToMine(want);
    }
}
