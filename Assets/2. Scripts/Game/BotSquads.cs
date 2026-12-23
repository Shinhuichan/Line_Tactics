using System.Collections.Generic;
using UnityEngine;

// 봇의 분대 지휘. 선봉(근접), 본대(원거리), 별동대(빠른 유닛과 비행)로 나눠 목표를 따로 준다.
// 선봉과 본대는 함께 움직이고, 별동대는 다른 갈래를 치거나 공격받는 거점을 구하러 간다.
public static class BotSquads
{
    public const int VAN = 0, MAIN = 1, FLANK = 2, COUNT = 3;
    public static bool Enabled = true;
    public static int Teams = 3; // 분대를 쓰는 편(비트). 모의 시험에서 한쪽만 켜서 비교한다.

    public enum Task { None, Hold, Attack, Defend, Retreat }

    public class Squad
    {
        public Task task;
        public BaseController target;
        public int lane, size;
        public bool hunting; // 일꾼 사냥: 일꾼이 많은 거점을 치고 일꾼부터 쫓는다
    }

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
    }

    public static void Release(int team)
    {
        for (int i = 0; i < COUNT; i++) { squads[team, i].task = Task.None; squads[team, i].size = 0; }
    }

    private static bool Fights(UnitController u) =>
        !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType);

    private static int Role(UnitController u)
    {
        bool fast = u.unitType == UnitType.Cavalry || u.unitType == UnitType.Assassin || u.unitType == UnitType.Skirmisher ||
                    u.unitType == UnitType.Phantom || u.isFlyingUnit;
        return fast ? FLANK : u.isRangedUnit ? MAIN : VAN;
    }

    private static IEnumerable<UnitController> Army(string tag)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag(tag) && Fights(u)) yield return u;
    }

    public static void Think(int team, TacticalState state, bool retreating, int attackLane, bool hunting)
    {
        if (!Enabled || (Teams & (1 << team)) == 0) return;
        string tag = team == 1 ? "Enemy" : "Player";
        var counts = new int[COUNT];
        int army = 0;
        foreach (var u in Army(tag)) { counts[Role(u)]++; army++; }
        // 별동대가 너무 작으면 혼자 보내지 않고 선봉에 붙인다.
        bool flankReady = counts[FLANK] >= 4 && army >= 12;

        // 전진 배치: 두 갈래 모두 앞 거점이 있으면 병력을 나눠 양쪽을 지킨다. 적이 더 몰린 쪽에 주력을 둔다.
        bool forward0 = Front(team, 0) is { isOutpost: true }, forward1 = Front(team, 1) is { isOutpost: true };
        bool guardBoth = state != TacticalState.Attack && forward0 && forward1 && army >= 10;
        int holdLane = attackLane;
        if (state != TacticalState.Attack)
        {
            float left = Pressure(team, Front(team, 0)), right = Pressure(team, Front(team, 1));
            if (left > right) holdLane = 0; else if (right > left) holdLane = 1;
            else if (forward0 != forward1) holdLane = forward0 ? 0 : 1;
        }

        BaseController threatened = BotHelpers.FindThreatenedBase(tag);
        for (int i = 0; i < COUNT; i++)
        {
            var squad = squads[team, i];
            bool apart = i == FLANK && (flankReady || guardBoth);
            squad.lane = apart ? 1 - holdLane : holdLane;
            if (retreating) { squad.task = Task.Retreat; squad.target = Front(team, squad.lane); }
            else if (threatened != null && (state != TacticalState.Attack || (i == FLANK && flankReady)))
            { squad.task = Task.Defend; squad.target = threatened; }
            else if (state == TacticalState.Attack) { squad.task = Task.Attack; squad.target = Objective(team, squad.lane); }
            else { squad.task = Task.Hold; squad.target = Front(team, squad.lane); }
            squad.size = 0;
            squad.hunting = hunting;
            if (hunting && squad.task == Task.Attack) squad.target = Workers(team) ?? squad.target;
        }

        int order = 0;
        foreach (var u in Army(tag))
        {
            int role = Role(u);
            if (role == FLANK && !flankReady) role = VAN;
            // 별동대가 없으면 셋 중 하나를 떼어 다른 갈래의 거점을 지키게 한다.
            if (guardBoth && !flankReady && ++order % 3 == 0) role = FLANK;
            u.botSquad = role;
            var target = squads[team, role].target;
            int lane = hunting && squads[team, role].task == Task.Attack && target != null ? LaneMap.LaneOf(target.transform.position.x) : -1;
            u.botLane = lane >= 0 ? lane : squads[team, role].lane;
            squads[team, role].size++;
        }
    }

    private static int Pressure(int team, BaseController post)
    {
        if (post == null || !post.isOutpost) return 0;
        int near = 0;
        foreach (var u in Army(team == 1 ? "Player" : "Enemy"))
            if ((u.transform.position - post.transform.position).sqrMagnitude < 18f * 18f) near++;
        return near;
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

    private static BaseController Workers(int team)
    {
        BaseController best = null;
        foreach (var b in BaseController.activeBases)
            if (b != null && !b.CompareTag(team == 1 ? "Enemy" : "Player") && (best == null || b.assignedWorkers.Count > best.assignedWorkers.Count))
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
            if (b == null || !b.CompareTag(team == 1 ? "Player" : "Enemy")) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y * toward < best.transform.position.y * toward) best = b;
        }
        return best != null ? best : home;
    }
}
