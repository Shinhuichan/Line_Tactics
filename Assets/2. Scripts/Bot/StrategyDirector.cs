using System.Collections.Generic;
using UnityEngine;

// 적 봇의 전략을 고르고 단계에 따라 바꾼다.
// 쉬움: 앞의 세 전략 중 하나를 끝까지, 한 갈래 공격. 보통: 일곱 중 하나, 비행 대응, 갈래를 번갈아.
// 어려움: 상대 병력을 보고 중반·후반을 다른 전략 것으로 바꾸고, 두 갈래로 나눠 공격.
public class StrategyDirector : MonoBehaviour
{
    // 시험할 때 특정 전략을 고정한다. -1이면 무작위.
    public static int Forced = -1;
    public static string EnemyPlanName { get; private set; } = "";

    private static int attackLane;
    private static bool split;
    private static int assigned;

    private EnemyBot brain;
    private StrategyBook.Plan plan;
    private UnitRace race;
    private int phase;
    private float airTimer, holdTimer;
    private static readonly bool[] held = new bool[2];
    public static bool IsHeld(int lane) => lane >= 0 && lane < 2 && held[lane];
    private bool attacking;

    public BotStrategyData Begin(EnemyBot bot, UnitRace enemyRace)
    {
        brain = bot;
        race = enemyRace;
        var plans = StrategyBook.Of(race);
        var pool = StrategyBook.Pool(race, Difficulty.Current);
        int index = Forced >= 0 ? Forced % plans.Length : pool[Random.Range(0, pool.Length)];
        plan = plans[index];
        phase = 0;
        EnemyPlanName = plan.name;
        attackLane = Random.Range(0, 2);
        split = false;
        held[0] = held[1] = false;
        return StrategyBook.Build(plan, 0, race);
    }

    public void Tick(float gameTime)
    {
        if (plan == null) return;

        int now = StrategyBook.PhaseAt(gameTime);
        if (now != phase)
        {
            phase = now;
            var next = Difficulty.Current == Difficulty.Level.Hard ? CounterPlan() : plan;
            if (next != plan) EnemyPlanName += " → " + next.name;
            plan = next;
            brain.SwitchStrategy(StrategyBook.Build(plan, phase, race), "단계 전환");
        }

        holdTimer += Time.deltaTime;
        if (holdTimer >= 1f)
        {
            holdTimer = 0f;
            DecideHold();
        }

        bool attackNow = brain.tactics.currentState == TacticalState.Attack;
        if (attackNow && !attacking) ChooseLanes();
        attacking = attackNow;

        airTimer += Time.deltaTime;
        if (airTimer >= 20f && Difficulty.Current != Difficulty.Level.Easy)
        {
            airTimer = 0f;
            AnswerAir();
        }
    }

    // 그 갈래에서 플레이어에게 가장 가까운 적 거점. 없으면 적 본진.
    private static BaseController Front(int lane)
    {
        BaseController home = null, best = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Enemy")) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (!b.isConstructed || LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y < best.transform.position.y) best = b;
        }
        return best != null ? best : home;
    }

    private static float Power(UnitController u) =>
        u == null || u.isDead || u.IsStaticUnit || u.unitType == UnitType.Worker || u.unitType == UnitType.Slave
            ? 0f : u.currentHP * 0.1f + u.attackDamage;

    // 맨 앞 거점 주변 전력이 상대의 절반 아래면 그 갈래만 버틴다. 상대가 물러나면 푼다.
    private void DecideHold()
    {
        for (int lane = 0; lane < 2; lane++)
        {
            var front = Difficulty.Current == Difficulty.Level.Easy || brain.tactics.currentState == TacticalState.Attack ? null : Front(lane);
            if (front == null) { held[lane] = false; continue; }
            float theirs = 0f, mine = 0f;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || Vector3.Distance(u.transform.position, front.transform.position) > 10f) continue;
                if (u.CompareTag("Player")) theirs += Power(u); else mine += Power(u);
            }
            foreach (var u in front.garrisonedUnits) mine += Power(u);
            held[lane] = held[lane] ? theirs > mine * 0.8f : theirs > 0f && theirs > mine * 2f;
        }
    }

    public static int Resolve(int current, float x)
    {
        if (current >= 0) return held[current] ? current : -1;
        int side = LaneMap.LaneOf(x);
        if (side >= 0) return held[side] ? side : -1;
        for (int i = 0; i < 2; i++)
        {
            var front = held[i] ? Front(i) : null;
            if (front != null && !front.isOutpost) return i;
        }
        return -1;
    }

    private void ChooseLanes()
    {
        // 병력이 적을 때 둘로 나누면 각개격파당하므로 넉넉할 때만 두 갈래로 간다.
        int army = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag("Enemy") && Power(u) > 0f) army++;
        split = Difficulty.Current == Difficulty.Level.Hard && army >= 20;
        if (Difficulty.Current == Difficulty.Level.Normal) attackLane = 1 - attackLane;
        // 말려 죽이기는 상대 병력이 적은 갈래로 돌아간다.
        if (plan.finisher == "말려 죽이기" && Difficulty.Current != Difficulty.Level.Easy)
        {
            int left = 0, right = 0;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || !u.CompareTag("Player")) continue;
                int side = LaneMap.LaneOf(u.transform.position.x);
                if (side == LaneMap.LEFT) left++; else if (side == LaneMap.RIGHT) right++;
            }
            attackLane = left <= right ? LaneMap.LEFT : LaneMap.RIGHT;
            split = false;
        }
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag("Enemy")) u.botLane = -1;
    }

    // 공격 중인 적 병력이 먼저 지나갈 곳. 중앙선을 넘었으면 없다.
    public static Vector3? Waypoint(UnitController unit)
    {
        if (unit.transform.position.y <= 3f) return null;
        if (unit.botLane < 0) unit.botLane = split ? assigned++ % 2 : attackLane;
        float x = unit.botLane == LaneMap.LEFT ? -LaneMap.LANE_X : LaneMap.LANE_X;
        return new Vector3(x, 0f, 0f);
    }

    private void CountPlayer(out int melee, out int ranged, out int flying)
    {
        melee = ranged = flying = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag("Player") || u.IsStaticUnit) continue;
            if (u.unitType == UnitType.Worker || u.unitType == UnitType.Slave) continue;
            if (u.isFlyingUnit) flying++; else if (u.isRangedUnit) ranged++; else melee++;
        }
    }

    // 상대가 가장 많이 가진 것에 맞는 전략. 맞는 것이 지금 전략이면 그대로 간다.
    private StrategyBook.Plan CounterPlan()
    {
        CountPlayer(out int melee, out int ranged, out int flying);
        if (melee + ranged + flying < 4) return plan;
        var want = flying >= 3 ? StrategyBook.Counter.Flying
                 : ranged > melee ? StrategyBook.Counter.Ranged : StrategyBook.Counter.Melee;
        if (plan.counter == want) return plan;
        var fits = new List<StrategyBook.Plan>();
        var all = StrategyBook.Of(race);
        foreach (int i in StrategyBook.Pool(race, Difficulty.Current))
            if (all[i].counter == want) fits.Add(all[i]);
        return fits.Count > 0 ? fits[Random.Range(0, fits.Count)] : plan;
    }

    private void AnswerAir()
    {
        CountPlayer(out _, out _, out int flying);
        if (flying < 2 || brain.production.GetQueueCount() > 4) return;
        var type = race == UnitRace.Demonic ? UnitType.Medusa : UnitType.Archer;
        brain.production.EnqueueStep(new BuildStep { stepType = BuildStepType.Unit, unitType = type, count = 1, weight = 50f });
    }
}
