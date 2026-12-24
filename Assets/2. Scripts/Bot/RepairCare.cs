using System.Collections.Generic;
using UnityEngine;

// 휴머닉 자동 수리. 봇은 항상, 사람은 환경설정에서 켠 경우에 쓴다.
// 안전한 건물부터 고치고, 일꾼이 위험해지면 물린다. 본진이 위태롭고 지키는 병력이 앞설 때만 싸움 중에도 고친다.
public static class RepairCare
{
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
            if (u == null || u.isDead || !u.gameObject.activeInHierarchy || !u.CompareTag(team) || !UnitKinds.IsWorker(u.unitType)) continue;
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

        bool bot = team == "Enemy" || PlayerBot.AutoPlaying;
        if (!bot && !GameSettings.AutoRepair) return;
        if (Difficulty.Of(index) == Difficulty.Level.Easy && bot) return;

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
        if (best != null) { Send(team, best.transform.position, best, null); return; }

        foreach (var seg in RoadWorks.Segments)
        {
            if (!seg.Occupied || !seg.work.CompareTag(team) || seg.work.unitType != UnitType.Palisade) continue;
            var wall = seg.work;
            if (wall.UnderConstruction || wall.currentHP > wall.maxHP * 0.7f || !Safe(seg.at, team, false)) continue;
            if (workers.Exists(w => w.MendWork == wall)) continue;
            Send(team, seg.at, null, wall);
            return;
        }
    }

    private static bool Pays(string team) =>
        team == "Enemy" ? EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(COST + RESERVE, 0)
                        : ResourceManager.I != null && ResourceManager.I.CheckCost(COST + RESERVE, 0);

    private static void Send(string team, Vector3 at, BaseController site, UnitController wall)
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
        if (site != null) best.SetStateToRepair(site);
        else best.SetStateToMend(wall);
        best.autoRepair = true;
    }
}
