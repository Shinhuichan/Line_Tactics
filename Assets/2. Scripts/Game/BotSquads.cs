using System.Collections.Generic;
using UnityEngine;

// 봇의 분대 지휘. 선봉(근접), 본대(원거리), 별동대(빠른 유닛과 비행)로 나눠 목표를 따로 준다.
// 선봉과 본대는 함께 움직이고, 별동대는 다른 갈래를 치거나 공격받는 거점을 구하러 간다.
public static class BotSquads
{
    public const int VAN = 0, MAIN = 1, FLANK = 2, COUNT = 3;
    public static bool Enabled = true;
    public static int Teams = 3; // 분대를 쓰는 편(비트). 모의 시험에서 한쪽만 켜서 비교한다.

    public enum Task { None, Hold, Attack, Defend, Retreat, Watch }

    public class Squad
    {
        public Task task;
        public BaseController target;
        public int lane, size;
        public bool hunting; // 일꾼 사냥: 일꾼이 많은 거점을 치고 일꾼부터 쫓는다
    }

    // ───── 후반 본진 노리기 ─────
    // 20분이 지나 본진이 받는 피해가 커지면, 공격할 때 거점 대신 적 본진을 치고 병력의 넷에 하나는 내 본진에 남긴다.
    // 새/옛 BOT 대전으로 더 강한 것이 확인되기 전까지 꺼 둔다. 1 = 내 편, 2 = 적
    public static int SiegeTeams = 0;
    public static readonly int[] Sieges = new int[2]; // 모의 시험 확인용
    private const float SIEGE_FROM = 1200f;
    private const int SIEGE_ARMY = 12;

    private const float KEEP_LANE = 2f;
    private static readonly int[] keptLane = { -1, -1 }; // 마지막으로 주력을 둔 갈래
    private static readonly Squad[,] squads = Make();

    private static Squad[,] Make()
    {
        var made = new Squad[2, COUNT];
        for (int t = 0; t < 2; t++)
            for (int i = 0; i < COUNT; i++) made[t, i] = new Squad();
        return made;
    }

    public static Squad Get(int team, int index) => squads[team, index];
    public static readonly string[] Names = { "선봉", "본대", "별동대" };

    public static void Reset()
    {
        foreach (var s in squads) { s.task = Task.None; s.target = null; s.size = 0; }
        Hearing.Reset();
        nextScout[0] = nextScout[1] = 0f;
        Guards[0] = Guards[1] = 0;
        keptLane[0] = keptLane[1] = -1;
    }

    public static void Release(int team)
    {
        for (int i = 0; i < COUNT; i++) { squads[team, i].task = Task.None; squads[team, i].size = 0; }
        Guards[team] = 0;
        foreach (var u in Army(team == 1 ? "Enemy" : "Player")) u.botTower = false;
    }

    private static bool Fights(UnitController u) =>
        !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsDrone(u.unitType) && !UnitKinds.IsWorker(u.unitType) &&
        u.unitType != UnitType.Skeleton;

    private static int Role(UnitController u)
    {
        bool fast = u.unitType == UnitType.Cavalry || u.unitType == UnitType.Assassin || u.unitType == UnitType.Skirmisher ||
                    u.unitType == UnitType.Phantom || u.isFlyingUnit;
        return fast ? FLANK : u.isRangedUnit ? MAIN : VAN;
    }

    private static IEnumerable<UnitController> Army(string tag)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag(tag) && !u.mate && Fights(u)) yield return u;
    }

    public static void Think(int team, TacticalState state, bool retreating, int attackLane, bool hunting)
    {
        if (!Enabled || (Teams & (1 << team)) == 0) return;
        Hearing.Listen(team);
        string tag = team == 1 ? "Enemy" : "Player";
        var counts = new int[COUNT];
        int army = 0;
        foreach (var u in Army(tag)) { counts[Role(u)]++; army++; }
        // 별동대가 너무 작으면 혼자 보내지 않고 선봉에 붙인다.
        bool flankReady = counts[FLANK] >= 4 && army >= 12;

        // 전진 배치: 두 갈래 모두 앞 거점이 있으면 병력을 나눠 양쪽을 지킨다. 적이 더 몰린 쪽에 주력을 둔다.
        bool forward0 = Front(team, 0) is { isOutpost: true }, forward1 = Front(team, 1) is { isOutpost: true };
        // 안개 때문에 어느 쪽으로 올지 모르므로 수비할 때는 늘 두 갈래에 병력을 둔다.
        bool guardBoth = state != TacticalState.Attack && army >= 6;
        // 부품 전략의 분대 운영: 한 덩어리면 별동대를 따로 치게 하지 않고, 나눠 운용이면 일찍부터 셋 중 하나를 다른 갈래로 보낸다.
        int mode = PartBot.On(team) ? PartBot.Squad(team) : -1;
        if (mode == 1 && state == TacticalState.Attack) flankReady = false;
        if (mode == 2 && state == TacticalState.Attack && army >= 8) flankReady = true;
        int holdLane = attackLane;
        if (state != TacticalState.Attack)
        {
            // 본 병력이 몰린 쪽, 그리고 적이 확장한 것을 확인한 쪽을 더 경계한다.
            float left = Pressure(team, Front(team, 0)) + Expansions(team, 0) * 3, right = Pressure(team, Front(team, 1)) + Expansions(team, 1) * 3;
            // 눈에 안 보여도 소리가 난 갈래는 조금 더 경계한다.
            left += Mathf.Min(Hearing.Count(team, 0), 3);
            right += Mathf.Min(Hearing.Count(team, 1), 3);
            // 지키던 갈래에 무게를 더 둔다. 적 한둘의 차이로 병력이 두 갈래를 오가지 않는다.
            if (keptLane[team] == 0) left += KEEP_LANE; else if (keptLane[team] == 1) right += KEEP_LANE;
            if (left > right) holdLane = 0; else if (right > left) holdLane = 1;
            else if (forward0 != forward1) holdLane = forward0 ? 0 : 1;
        }

        if (state != TacticalState.Attack) keptLane[team] = holdLane;

        BaseController threatened = BotHelpers.FindThreatenedBase(tag);
        BaseController castle = null, prize = null;
        if ((SiegeTeams & (1 << team)) != 0 && state == TacticalState.Attack && !retreating && army >= SIEGE_ARMY &&
            SpawnManager.I != null && SpawnManager.I.MatchSeconds >= SIEGE_FROM)
        {
            castle = Castle(tag, attackLane);
            prize = Castle(team == 1 ? "Player" : "Enemy", attackLane);
        }
        bool siege = castle != null && prize != null;
        if (siege) Sieges[team]++;
        for (int i = 0; i < COUNT; i++)
        {
            var squad = squads[team, i];
            bool apart = i == FLANK && !siege && (flankReady || guardBoth);
            squad.lane = apart ? 1 - holdLane : holdLane;
            if (retreating) { squad.task = Task.Retreat; squad.target = Front(team, squad.lane); }
            else if (threatened != null && (state != TacticalState.Attack || (i == FLANK && (flankReady || siege))))
            { squad.task = Task.Defend; squad.target = threatened; }
            else if (siege && i == FLANK) { squad.task = Task.Hold; squad.target = castle; squad.lane = LaneMap.LaneOf(castle.transform.position.x); }
            else if (siege) { squad.task = Task.Attack; squad.target = prize; squad.lane = LaneMap.LaneOf(prize.transform.position.x); }
            // 공격을 나가도 병력이 넉넉하면 별동대는 남아서 중앙 거점을 지킨다.
            else if (state == TacticalState.Attack && i == FLANK && flankReady && army >= 16 && Rich(team) != null)
            { squad.task = Task.Hold; squad.target = Rich(team); squad.lane = LaneMap.LaneOf(squad.target.transform.position.x); }
            else if (state == TacticalState.Attack) { squad.task = Task.Attack; squad.target = Objective(team, squad.lane); }
            else { squad.task = Task.Hold; squad.target = Front(team, squad.lane); }
            squad.size = 0;
            squad.hunting = hunting;
            // 병력이 적을 때는 깊이 들어가지 않고 가까운 목표부터 친다.
            if (hunting && !siege && squad.task == Task.Attack && army >= 16) squad.target = Workers(team) ?? squad.target;
        }

        if (guardBoth && !flankReady) PickGuards(tag, army / 3, squads[team, FLANK].target);
        else if (siege) PickGuards(tag, army / 4, castle);
        int order = 0;
        foreach (var u in Army(tag))
        {
            int role = Role(u);
            if (mode == 2 && state == TacticalState.Attack && flankReady) role = order++ % 3 == 0 ? FLANK : role == FLANK ? VAN : role;
            if (role == FLANK && (!flankReady || siege)) role = VAN;
            // 별동대가 없으면 셋 중 하나를 떼어 다른 갈래의 거점을 지키게 한다.
            if ((guardBoth && !flankReady || siege) && guards.Contains(u)) role = FLANK;
            u.botSquad = role;
            var target = squads[team, role].target;
            int lane = hunting && squads[team, role].task == Task.Attack && target != null ? LaneMap.LaneOf(target.transform.position.x) : -1;
            u.botLane = lane >= 0 ? lane : squads[team, role].lane;
            squads[team, role].size++;
        }
        Tower(team, tag, army, retreating || threatened != null, state == TacticalState.Attack);
        if (!retreating && threatened == null && army >= 5) Scout(team, tag);
    }

    // 그 편의 본진. 2대2는 공격하는 갈래의 것을 먼저 고른다.
    private static BaseController Castle(string tag, int lane)
    {
        BaseController any = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || b.isOutpost || b.IsDestroyed || !b.CompareTag(tag)) continue;
            if (LaneMap.LaneOf(b.transform.position.x) == lane) return b;
            any = b;
        }
        return any;
    }

    // 다른 갈래를 지킬 병사를 고른다. 이미 지키던 병사를 먼저 두고, 모자라면 그 거점에서 가까운 병사로 채운다.
    private static readonly HashSet<UnitController> guards = new HashSet<UnitController>();
    private static readonly List<UnitController> spare = new List<UnitController>();
    private static void PickGuards(string tag, int want, BaseController post)
    {
        guards.Clear();
        spare.Clear();
        spare.AddRange(Army(tag));
        Vector3 at = post != null ? post.transform.position : Vector3.zero;
        spare.Sort((a, b) => (a.botSquad == FLANK) != (b.botSquad == FLANK) ? (a.botSquad == FLANK ? -1 : 1)
            : (a.transform.position - at).sqrMagnitude.CompareTo((b.transform.position - at).sqrMagnitude));
        for (int i = 0; i < want && i < spare.Count; i++) guards.Add(spare[i]);
    }

    // ───── 감시탑 분견대 ─────
    // 분대와 별개로 몇 명만 감시탑에 둔다. 거점만큼 지키지는 않지만, 그쪽 길목도 전방이라
    // 적이 다가오면 사람을 더 보내고, 감당하기 어렵거나 거점이 급하면 모두 거둔다.
    public static int TowerTeams = 3; // 모의 시험에서 한쪽만 켜서 비교한다.
    public static readonly int[] Guards = new int[2];
    private const float ALERT = 18f;
    private static readonly List<UnitController> pool = new List<UnitController>();

    // 연결 길 둘레에서 눈에 보이는 적 병력
    private static int Intruders(int team)
    {
        int near = 0;
        foreach (var u in Army(team == 1 ? "Player" : "Enemy"))
            if (((Vector2)(u.transform.position - Watchtower.At(0))).sqrMagnitude < ALERT * ALERT && FogOfWar.Sees(team, u.transform.position)) near++;
        return near;
    }

    // 탑은 시야만 주므로 병력을 많이 떼지 않는다. 맞대결에서 셋을 보내면 승률이 내려갔다.
    public static int TowerParty(int army, bool mine, int intruders, bool busy, bool attacking, bool sealedOff = false)
    {
        if (busy || army < 5) return 0; // 길이 열린 시간의 절반은 병력이 8명이 안 된다(모의 48판)
        // 중앙 거점을 둘 다 가지면 적은 연결 길에 올 수 없다. 탑은 차지만 해 두고 지키지 않는다.
        if (mine && sealedOff) return 0;
        // 공격을 나갈 때는 가진 탑에는 눈만 남기고, 비어 있는 탑은 몇 명만 떼어 빠르게 차지한다.
        if (attacking) return mine ? (army >= 16 ? 1 : 0) : (intruders > 0 ? 0 : army >= 14 ? 2 : army >= 8 ? 1 : 0);
        int want = mine ? (army >= 16 ? 2 : 1) : (army >= 8 ? 2 : 1);
        if (intruders > 0)
        {
            int limit = army * 2 / 5; // 병력의 다섯에 둘까지만
            int need = intruders + 1 + intruders / 4;
            // 가진 탑은 지킬 만큼 보내고, 못 가진 탑은 뻔히 지는 곳에 보내지 않는다.
            if (need > limit) return mine ? limit : 0;
            want = Mathf.Max(want, need);
        }
        return want;
    }

    // 가깝고 덜 센 병사부터 보낸다. 주력은 전선에 남긴다.
    private static float Cost(UnitController u, Vector3 at) => Vector3.Distance(u.transform.position, at) + ArmyPower.Of(u, 0f) * 0.15f;

    // 위아래 중앙 거점을 모두 이 편이 가졌는가(완공된 것만)
    private static bool BothCenters(string tag)
    {
        bool top = false, bottom = false;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isOutpost || !b.isConstructed || !b.CompareTag(tag) || !ConstructionManager.IsCenter(b.transform.position)) continue;
            if (b.transform.position.x < 0f) bottom = true; else top = true;
        }
        return top && bottom;
    }

    private static void Tower(int team, string tag, int army, bool busy, bool attacking)
    {
        bool use = (TowerTeams & (1 << team)) != 0 && RoadPath.CrossOpen(tag);
        int want = use ? TowerParty(army, Watchtower.Owner[0] == team, Intruders(team), busy, attacking, BothCenters(tag)) : 0;
        pool.Clear();
        foreach (var u in Army(tag))
            if (!u.scoutPoint.HasValue) pool.Add(u);
        // 한 번 맡은 병사는 본진이 바쁘거나 공격을 나가도 그대로 둔다. 탑을 지킬 필요가 없어졌을 때만 거둔다.
        if (use && !(Watchtower.Owner[0] == team && BothCenters(tag)))
        {
            int standing = 0;
            foreach (var u in pool)
                if (u.botTower) standing++;
            want = Mathf.Max(want, standing);
        }
        // 이미 가 있던 병사를 그대로 두고, 모자라면 가까운 병사부터 뽑는다.
        Vector3 at = Watchtower.At(0);
        pool.Sort((a, b) => a.botTower != b.botTower ? (a.botTower ? -1 : 1)
                            : Cost(a, at).CompareTo(Cost(b, at)));
        int sent = 0;
        foreach (var u in pool)
        {
            u.botTower = sent < want;
            if (!u.botTower) continue;
            sent++;
            if (u.botSquad >= 0) squads[team, u.botSquad].size--;
        }
        Guards[team] = sent;
    }

    private static readonly float[] nextScout = new float[2];
    private static readonly int[] scoutStep = new int[2];
    private const float SCOUT_EVERY = 45f;

    // 공격 전에 살필 곳으로 병력 하나를 보낸다. 이미 살피러 나간 병력이 있으면 두 번 보내지 않는다.
    public static bool Peek(int team, Vector3 at)
    {
        if (!Enabled || (Teams & (1 << team)) == 0) return false;
        UnitController best = null;
        float rank = float.MinValue;
        foreach (var u in Army(team == 1 ? "Enemy" : "Player"))
        {
            if (u.scoutPoint.HasValue) return false;
            if (u.botTower || u.botSquad < 0) continue;
            float value = (u.isFlyingUnit ? 1000f : Role(u) == FLANK ? 500f : 0f) - Vector2.Distance(u.transform.position, at);
            if (value > rank) { best = u; rank = value; }
        }
        if (best == null) return false;
        best.scoutPoint = at;
        best.scoutUntil = Time.time + 35f;
        best.botLane = at.x < 0f ? LaneMap.LEFT : LaneMap.RIGHT;
        return true;
    }

    // 가끔 병력 하나를 보내 상대 쪽 거점 자리를 차례로 살핀다. 비행 유닛, 빠른 유닛 순으로 고른다.
    private static void Scout(int team, string tag)
    {
        if (!FogOfWar.Enabled || Time.time < nextScout[team]) return;
        UnitController best = null;
        int bestRank = -1;
        foreach (var u in Army(tag))
        {
            if (u.scoutPoint.HasValue) return;
            if (u.botTower) continue; // 감시탑에 있기로 한 병사는 정찰을 나가지 않는다
            int rank = u.isFlyingUnit ? 2 : Role(u) == FLANK ? 1 : 0;
            if (rank > bestRank) { best = u; bestRank = rank; }
        }
        if (best == null) return;
        nextScout[team] = Time.time + SCOUT_EVERY;
        // 위아래 갈래를 번갈아, 상대 쪽 거점 자리와 가운데 자리를 본다.
        int step = scoutStep[team]++ % 4;
        float x = step % 2 == 0 ? -LaneMap.LANE_X : LaneMap.LANE_X;
        float y = (step < 2 ? LaneMap.BEND : 0f) * (team == 0 ? 1f : -1f);
        // 소리를 들은 곳이 있으면 거기부터 살핀다.
        if (Hearing.Investigate(team, out var heard)) { x = heard.x; y = heard.y; }
        best.scoutPoint = new Vector3(x, y, 0f);
        best.scoutUntil = Time.time + 35f;
        best.botLane = x < 0f ? LaneMap.LEFT : LaneMap.RIGHT;
    }

    private static int Pressure(int team, BaseController post)
    {
        if (post == null || !post.isOutpost) return 0;
        int near = 0;
        foreach (var u in Army(team == 1 ? "Player" : "Enemy"))
            if (FogOfWar.Sees(team, u.transform.position) && (u.transform.position - post.transform.position).sqrMagnitude < 18f * 18f) near++;
        return near;
    }

    // 확인한 적 확장 거점 수
    private static int Expansions(int team, int lane)
    {
        int count = 0;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && !b.CompareTag(team == 1 ? "Enemy" : "Player") &&
                LaneMap.LaneOf(b.transform.position.x) == lane && FogOfWar.Knows(team, b)) count++;
        return count;
    }

    // 그 갈래에서 상대에게 가장 가까운 내 거점. 없으면 본진.
    private static BaseController Front(int team, int lane)
    {
        float toward = team == 1 ? -1f : 1f;
        BaseController home = null, best = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team == 1 ? "Enemy" : "Player")) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (LaneMap.LaneOf(b.transform.position.x) != lane) continue; // 짓는 중인 전진 거점도 지킨다
            if (best == null || b.transform.position.y * toward > best.transform.position.y * toward) best = b;
        }
        return best != null ? best : home;
    }

    // 일꾼이 셋 이상인 확장 거점은 수비가 센 본진보다 먼저 노린다.
    private static int Prey(BaseController b) => b.assignedWorkers.Count + (b.isOutpost && b.assignedWorkers.Count >= 3 ? 100 : 0);

    // 내가 가진 중앙 거점
    private static BaseController Rich(int team)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.isConstructed && b.CompareTag(team == 1 ? "Enemy" : "Player") &&
                ConstructionManager.IsCenter(b.transform.position)) return b;
        return null;
    }

    private static BaseController Workers(int team)
    {
        BaseController best = null;
        foreach (var b in BaseController.activeBases)
            if (b != null && !b.CompareTag(team == 1 ? "Enemy" : "Player") && FogOfWar.Knows(team, b) && (best == null || Prey(b) > Prey(best)))
                best = b;
        return best;
    }

    // 그 갈래의 적 거점 중 내 쪽에 가장 가까운 곳. 없으면 적 본진.
    private static BaseController Objective(int team, int lane)
    {
        float toward = team == 1 ? -1f : 1f;
        BaseController home = null, best = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team == 1 ? "Player" : "Enemy") || !FogOfWar.Knows(team, b)) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y * toward < best.transform.position.y * toward) best = b;
        }
        if (best != null || home != null || !LaneMap.Team) return best != null ? best : home;
        // 2대2에서 상대 왕성이 없고 그 갈래에도 거점이 없으면 어디든 남은 것을 친다.
        return BaseController.activeBases.Find(b => b != null && b.CompareTag(team == 1 ? "Player" : "Enemy"));
    }
}
