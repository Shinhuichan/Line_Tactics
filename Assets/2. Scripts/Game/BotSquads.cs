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

    public static void Think(int team, TacticalState state, bool retreating, int attackLane)
    {
        if (!Enabled || (Teams & (1 << team)) == 0) return;
        string tag = team == 1 ? "Enemy" : "Player";
        var counts = new int[COUNT];
        int army = 0;
        foreach (var u in Army(tag)) { counts[Role(u)]++; army++; }
        // 별동대가 너무 작으면 혼자 보내지 않고 선봉에 붙인다.
        bool flankReady = counts[FLANK] >= 4 && army >= 12;

        BaseController threatened = BotHelpers.FindThreatenedBase(tag);
        for (int i = 0; i < COUNT; i++)
        {
            var squad = squads[team, i];
            squad.lane = i == FLANK && flankReady ? 1 - attackLane : attackLane;
            if (retreating) { squad.task = Task.Retreat; squad.target = Front(team, squad.lane); }
            else if (threatened != null && (state != TacticalState.Attack || (i == FLANK && flankReady)))
            { squad.task = Task.Defend; squad.target = threatened; }
            else if (state == TacticalState.Attack) { squad.task = Task.Attack; squad.target = Objective(team, squad.lane); }
            else { squad.task = Task.Hold; squad.target = Front(team, squad.lane); }
            squad.size = 0;
        }

        foreach (var u in Army(tag))
        {
            int role = Role(u);
            if (role == FLANK && !flankReady) role = VAN;
            u.botSquad = role;
            u.botLane = squads[team, role].lane;
            squads[team, role].size++;
        }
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
            if (!b.isConstructed || LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y * toward > best.transform.position.y * toward) best = b;
        }
        return best != null ? best : home;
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
