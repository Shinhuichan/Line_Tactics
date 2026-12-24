using System.Collections.Generic;
using UnityEngine;

// 휴머닉 수리의 순서(거점, 그다음 인접한 길목 건물)와 봇의 자동 수리.
// 사람은 자동으로 수리하지 않는다. 수리 단추로 명령한 일꾼만 고친다.
// 봇은 안전한 건물부터 고치고, 일꾼이 위험해지면 물린다. 본진이 위태롭고 지키는 병력이 앞설 때만 싸움 중에도 고친다.
public static class RepairCare
{
    private static bool Adjacent(RoadWorks.Segment seg, BaseController home) =>
        (seg.a - home.transform.position).sqrMagnitude < 9f || (seg.b - home.transform.position).sqrMagnitude < 9f;

    private static bool Mended(UnitController wall, WorkerAbility self)
    {
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !UnitKinds.IsWorker(u.unitType)) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w != null && w != self && w.MendWork == wall) return true;
        }
        return false;
    }

    // 거점에 붙은 내 길목 건물 가운데 상한 것. 적 진영에 가까운 것이 먼저다.
    private static UnitController Wall(BaseController home, string team, WorkerAbility self, float below)
    {
        float toward = team == "Enemy" ? -1f : 1f;
        RoadWorks.Segment best = null;
        foreach (var seg in RoadWorks.Segments)
        {
            if (!seg.Occupied || !seg.work.CompareTag(team) || seg.work.UnderConstruction || !Adjacent(seg, home)) continue;
            if (seg.work.currentHP >= seg.work.maxHP * below || Mended(seg.work, self)) continue;
            if (best == null || seg.at.y * toward > best.at.y * toward) best = seg;
        }
        return best != null ? best.work : null;
    }

    // 다음에 고칠 것: 거점이 먼저, 그다음 인접한 길목 건물
    public static bool Next(BaseController home, WorkerAbility self, out BaseController site, out UnitController wall)
    {
        site = null;
        wall = null;
        if (home == null || !home.gameObject.activeInHierarchy) return false;
        if (home.currentHP < home.maxHP) { site = home; return true; }
        wall = Wall(home, home.tag, self, 1f);
        return wall != null;
    }

    // 이 거점의 수리 명령을 거둔다. 거둔 일꾼이 있으면 true.
    public static bool Cancel(BaseController home, string team)
    {
        bool any = false;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.mate || !u.CompareTag(team) || !UnitKinds.IsWorker(u.unitType)) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w == null || w.RepairHome != home) continue;
            w.StopRepair();
            any = true;
        }
        return any;
    }

    public static bool Active(BaseController home, string team)
    {
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.mate || !u.CompareTag(team) || !UnitKinds.IsWorker(u.unitType)) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w != null && w.RepairHome == home) return true;
        }
        return false;
    }

    // 명령을 내릴 때 알려 줄 수리 순서
    public static string Plan(BaseController home, string team)
    {
        int walls = 0;
        foreach (var seg in RoadWorks.Segments)
            if (seg.Occupied && seg.work.CompareTag(team) && !seg.work.UnderConstruction && Adjacent(seg, home) && seg.work.currentHP < seg.work.maxHP) walls++;
        string name = BaseNames.Of(home);
        if (home.currentHP >= home.maxHP) return $"수리 명령: {name} 앞 길목 건물 {walls}곳";
        return walls > 0 ? $"수리 명령: {name}, 이어서 길목 건물 {walls}곳" : $"수리 명령: {name}";
    }

    // 이 거점에 수리 명령을 내릴 일이 있는가 (이미 맡은 일꾼이 있으면 없다)
    public static bool Needs(BaseController home, string team)
    {
        if (home == null || !home.isConstructed || home.buildingRace != UnitRace.Humanic) return false;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.mate || !u.CompareTag(team) || !UnitKinds.IsWorker(u.unitType)) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w != null && w.RepairHome == home) return false;
        }
        return home.currentHP < home.maxHP || Wall(home, team, null, 1f) != null;
    }

    private const float DANGER = 9f, GUARD = 12f, EVERY = 2f;
    private const int COST = 5, RESERVE = 30, MAX_JOBS = 3;
    private static readonly float[] next = new float[2];
    private static readonly List<WorkerAbility> workers = new List<WorkerAbility>();

    public static void Tick()
    {
        if (SpawnManager.I == null || GameManager.I == null) return;
        Run("Player", 0, GameManager.I.playerRace);
        Run("Enemy", 1, GameManager.I.enemyRace);
    }

    private static bool Fighter(UnitController u) =>
        u != null && !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType);

    private static void Power(Vector3 at, string team, out float enemy, out float own)
    {
        enemy = own = 0f;
        foreach (var u in UnitController.activeUnits)
        {
            if (!Fighter(u)) continue;
            float d = (u.transform.position - at).sqrMagnitude;
            float power = u.currentHP * 0.1f + u.attackDamage;
            if (u.CompareTag(team)) { if (d < GUARD * GUARD) own += power; }
            else if (d < DANGER * DANGER) enemy += power;
        }
    }

    // 고쳐도 되는가: 주변에 적이 없거나, 위태로운 본진을 지키는 병력이 확실히 앞선다.
    private static bool Safe(Vector3 at, string team, bool critical)
    {
        Power(at, team, out float enemy, out float own);
        return enemy <= 0f || (critical && own > enemy * 1.5f);
    }

    private static bool Critical(BaseController b) => b != null && !b.isOutpost && b.currentHP < b.maxHP * 0.5f;

    private static void Run(string team, int index, UnitRace race)
    {
        float now = SpawnManager.I.MatchSeconds;
        if (now < next[index] && next[index] - now < EVERY * 2f) return;
        next[index] = now + EVERY;
        if (race != UnitRace.Humanic) return;

        workers.Clear();
        int jobs = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.gameObject.activeInHierarchy || u.mate || !u.CompareTag(team) || !UnitKinds.IsWorker(u.unitType)) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w == null) continue;
            workers.Add(w);
            if (w.currentState != WorkerState.Repairing) continue;
            var site = w.RepairSite;
            var work = w.MendWork;
            Vector3 at = site != null ? site.transform.position : work != null ? work.transform.position : w.transform.position;
            if (w.autoRepair && !Safe(at, team, Critical(site))) w.StopRepair();
            else jobs++;
        }

        // 사람 편은 자동으로 수리하지 않는다.
        if (Versus.Human(team)) return;
        if (Difficulty.Of(index) == Difficulty.Level.Easy) return;

        // 본진이 먼저, 그다음 많이 상한 거점, 마지막으로 목책
        BaseController best = null;
        float worst = 0f;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag(team) || b.buildingRace != UnitRace.Humanic) continue;
            float missing = b.maxHP - b.currentHP;
            if (missing < b.maxHP * 0.1f || missing < 100f || b.IsBeingRepaired) continue;
            if (!Safe(b.transform.position, team, Critical(b))) continue;
            float need = missing / b.maxHP + (b.isOutpost ? 0f : 0.5f);
            if (need > worst) { worst = need; best = b; }
        }
        if (jobs >= MAX_JOBS || !Pays(team)) return;
        if (best != null) { Send(team, best.transform.position, best); return; }

        // 거점이 멀쩡하면 인접한 목책을 고치러 간다.
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag(team) || b.buildingRace != UnitRace.Humanic || !Needs(b, team)) continue;
            var wall = Wall(b, team, null, 0.7f);
            if (wall == null || !Safe(wall.transform.position, team, false)) continue;
            Send(team, wall.transform.position, b);
            return;
        }
    }

    private static bool Pays(string team) =>
        team == "Enemy" ? EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(COST + RESERVE, 0)
                        : ResourceManager.I != null && ResourceManager.I.CheckCost(COST + RESERVE, 0);

    private static void Send(string team, Vector3 at, BaseController home)
    {
        WorkerAbility best = null;
        float nearest = 30f * 30f;
        foreach (var w in workers)
        {
            if (!w.Free || !w.CanRepair || w.evacuatedFrom != null) continue;
            float d = (w.transform.position - at).sqrMagnitude;
            if (w.currentState == WorkerState.Idle) d *= 0.25f;
            if (d < nearest) { nearest = d; best = w; }
        }
        if (best == null) return;
        if (team == "Enemy") EnemyResourceManager.I.SpendResource(COST, 0);
        else ResourceManager.I.SpendResource(COST, 0);
        best.SetStateToRepair(home);
        best.autoRepair = true;
    }
}
