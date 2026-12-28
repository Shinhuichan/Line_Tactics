using System.Collections.Generic;
using UnityEngine;

// 양 팀 공통 일꾼 대피 규칙.
// 버티는 거점의 일꾼은 밀려도 거점 안으로 들어가 남고, 버티지 않는데 밀리는 거점의 일꾼은 안전한 거점으로 옮긴다.
// 옮길 곳이 없으면 그 거점 안에서 버틴다. 위험이 지나가면 원래 자리로 돌아온다.
public static class WorkerShelter
{
    private const float NEAR = 10f, CLEAR = 13f;
    private static readonly HashSet<BaseController> pushed = new HashSet<BaseController>();
    private static float timer;

    public static void Reset() { pushed.Clear(); timer = 0f; }
    public static bool Pushed(BaseController b) => pushed.Contains(b);

    private static float Power(UnitController u) => u.currentHP * 0.1f + u.attackDamage;

    private static bool Fighter(UnitController u) =>
        u != null && !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType);

    private static float EnemyPower(BaseController b, float range)
    {
        float sum = 0f;
        foreach (var u in UnitController.activeUnits)
            if (Fighter(u) && !u.CompareTag(b.tag) && (u.transform.position - b.transform.position).sqrMagnitude < range * range) sum += Power(u);
        return sum;
    }

    private static float OwnPower(BaseController b)
    {
        float sum = 0f;
        foreach (var u in UnitController.activeUnits)
            if (Fighter(u) && u.CompareTag(b.tag) && (u.transform.position - b.transform.position).sqrMagnitude < NEAR * NEAR) sum += Power(u);
        foreach (var u in b.garrisonedUnits)
            if (Fighter(u)) sum += Power(u);
        return sum;
    }

    // 이 거점이 버티기 중인가: 병력이 들어가 있거나, 플레이어가 버티기를 건 거점
    public static bool Holding(BaseController b)
    {
        foreach (var u in b.garrisonedUnits)
            if (Fighter(u)) return true;
        if (LaneHold.IsHeld(b)) return true;
        string team = b.CompareTag("Enemy") ? "Enemy" : "Player";
        if (!Versus.Human(team) && team == "Enemy") return false;
        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            var slot = ArmySquads.Get(i, team);
            if (slot.order == ArmySquads.Order.Hold && slot.target == b) return true;
        }
        return false;
    }

    public static void Tick()
    {
        timer += Time.deltaTime;
        if (timer < 0.5f) return;
        timer = 0f;

        pushed.RemoveWhere(b => b == null);
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed) continue;
            // 적이 더 강하면 밀리는 것. 한번 밀리면 적이 물러가거나 아군이 확실히 앞설 때까지 유지한다.
            if (pushed.Contains(b))
            {
                float enemy = EnemyPower(b, CLEAR);
                if (enemy <= 0f || OwnPower(b) > enemy * 1.3f) pushed.Remove(b);
            }
            else
            {
                float enemy = EnemyPower(b, NEAR);
                if (enemy > 0f && enemy > OwnPower(b)) pushed.Add(b);
            }
        }

        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed) continue;
            bool losing = pushed.Contains(b), holding = !(b.CompareTag("Player") && TeamMate.Owns(b)) && Holding(b); // 내 버티기 명령은 아군 일꾼에게 닿지 않는다
            var safe = losing && !holding ? Safe(b) : null; // 버티기를 건 거점에서는 달아나지 않는다
            bool bare = losing && safe == null && Unguarded(b);

            foreach (var w in b.assignedWorkers.ToArray())
            {
                if (w == null || w.owner == null || w.owner.isDead) continue;
                if (w.currentState == WorkerState.Building) continue;
                // 달아나던 중에 원래 거점에 버티기를 걸면, 아직 가까운 일꾼은 돌아가 숨는다.
                var origin = w.evacuatedFrom;
                if (origin != null && origin != b && w.gameObject.activeSelf && origin.gameObject.activeInHierarchy && origin.CompareTag(w.tag) &&
                    (w.transform.position - origin.transform.position).sqrMagnitude < RECALL * RECALL && Holding(origin))
                {
                    w.evacuatedFrom = null;
                    w.shelter = null;
                    Move(w, origin);
                    continue;
                }
                if (safe != null)
                {
                    if (w.evacuatedFrom == null) w.evacuatedFrom = b;
                    w.shelter = null;
                    // 안에 들어가 있던 일꾼도 꺼내서 보낸다.
                    if (!w.gameObject.activeSelf) b.ReleaseWhere(u => u == w.owner);
                    Move(w, safe);
                }
                else if (losing || holding)
                {
                    // 봇: 막을 것이 하나도 없는 거점에서 모두 숨으면 철이 끊겨 끝까지 못 막는다. 적이 바로 옆에 온 일꾼만 숨는다.
                    if (losing && bare && !Near(w.owner, DANGER))
                    {
                        w.shelter = null;
                        if (!w.gameObject.activeSelf) b.ReleaseWhere(u => u == w.owner);
                    }
                    else w.shelter = b;
                }
                else
                {
                    w.shelter = null;
                    if (!w.gameObject.activeSelf) b.ReleaseWhere(u => u == w.owner);
                    Return(w);
                }
            }
        }
    }

    private const float DANGER = 3f, RECALL = 12f;

    private static bool Unguarded(BaseController b)
    {
        int bit = b.CompareTag("Enemy") ? 2 : 1;
        bool bot = bit == 2 ? !Versus.Human("Enemy") : PlayerBot.AutoPlaying;
        return bot && (BotHelpers.GuardTeams & bit) != 0 && SpawnManager.CastleCount(b) == 0;
    }

    private static bool Near(UnitController worker, float range)
    {
        foreach (var u in UnitController.activeUnits)
            if (Fighter(u) && !u.CompareTag(worker.tag) && (u.transform.position - worker.transform.position).sqrMagnitude < range * range) return true;
        return false;
    }

    // 가장 가까운 안전한 거점. 캘 자원이 있는 곳을 먼저 고른다.
    private static BaseController Safe(BaseController from)
    {
        BaseController best = null;
        float score = float.MaxValue;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || b == from || !b.isConstructed || !b.CompareTag(from.tag) || pushed.Contains(b) || b.Struck || EnemyPower(b, CLEAR) > 0f) continue; // 공격받는 거점으로는 가지 않는다
            float d = (b.transform.position - from.transform.position).magnitude + (b.HasIronNear || b.HasOilNear ? 0f : 1000f);
            if (d < score) { score = d; best = b; }
        }
        return best;
    }

    private static void Return(WorkerAbility w)
    {
        var home = w.evacuatedFrom;
        if (home == null) return;
        if (!home.gameObject.activeInHierarchy || !home.CompareTag(w.tag)) { w.evacuatedFrom = null; return; }
        if (pushed.Contains(home) || EnemyPower(home, CLEAR) > 0f) return;
        w.evacuatedFrom = null;
        if (w.assignedBase != home) Move(w, home);
    }

    private static void Move(WorkerAbility w, BaseController to)
    {
        var want = w.targetResourceType;
        if (to.GetAvailableResource(want) == null) want = want == ResourceType.Iron ? ResourceType.Oil : ResourceType.Iron;
        w.TransferBase(to);
        w.SetStateToMine(want);
    }
}
