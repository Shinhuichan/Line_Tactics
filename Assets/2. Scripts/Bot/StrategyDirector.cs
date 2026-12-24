using System.Collections.Generic;
using UnityEngine;

// 전략을 따라 움직이는 봇. 내 편 봇(봇 대 봇)과 적 봇이 같은 방식을 쓴다.
public interface IStrategyBot
{
    int Team { get; }              // 0 = 내 편, 1 = 적
    TacticalState State { get; }
    int Queued { get; }
    void Enqueue(BuildStep step);
    void SwitchStrategy(BotStrategyData data, string reason);
    void Retreat();   // 공격을 거두고 돌아온다
    bool Advance();   // 지금 밀고 나간다
}

// 전략을 고르고 단계에 따라 바꾼다.
// 쉬움: 약한 세 전략 중 하나, 한 갈래 공격. 보통: 일곱 중 하나, 비행 대응, 갈래를 번갈아.
// 어려움: 강한 전략, 상대 병력을 보고 중반·후반 갈아타기, 병력이 넉넉하면 두 갈래.
// 내 편 봇은 늘 보통으로 둔다.
public class StrategyDirector : MonoBehaviour
{
    private static readonly string[] planNames = { "", "" };
    public static string EnemyPlanName => planNames[1];
    public static string PlayerPlanName => planNames[0];

    private static readonly bool[] attacking = new bool[2];
    private static readonly bool[] split = new bool[2];
    private static readonly int[] attackLane = new int[2];
    private static int assigned;

    public static void ResetAll()
    {
        BotSquads.Reset();
        for (int team = 0; team < 2; team++)
        {
            attacking[team] = split[team] = false;
            regroupUntil[team] = 0f;
        }
    }

    private static readonly float[] regroupUntil = new float[2];
    public static bool Regrouping(int side) => Time.time < regroupUntil[side];

    private float judgeTimer;
    private int losing;


    private IStrategyBot brain;
    private StrategyBook.Plan plan;
    private UnitRace race;
    private int team, phase;
    private float airTimer, holdTimer, watchTimer, lastSwitch;

    private Difficulty.Level Level => Difficulty.Of(team);
    private string MyTag => team == 1 ? "Enemy" : "Player";

    public BotStrategyData Begin(IStrategyBot bot, UnitRace myRace)
    {
        brain = bot;
        team = bot.Team;
        race = myRace;
        var plans = StrategyBook.Of(race);
        var pool = StrategyBook.Pool(race, Level);
        int forced = Arena.Plan[team];
        plan = plans[forced >= 0 ? forced % plans.Length : pool[Random.Range(0, pool.Length)]];
        phase = 0;
        watchTimer = lastSwitch = 0f;
        planNames[team] = plan.name;
        attackLane[team] = Random.Range(0, 2);
        attacking[team] = split[team] = false;
        ClearHolds();
        return StrategyBook.Build(plan, 0, race);
    }

    // 직접 지휘로 넘어갈 때 봇이 정한 갈래를 버린다.
    public void Stop()
    {
        attacking[team] = false;
        BotSquads.Release(team); // 직접 조작으로 돌아오면 분대 명령을 거둔다.
    }

    public void Tick(float gameTime)
    {
        if (plan == null) return;

        int now = StrategyBook.PhaseAt(gameTime);
        if (now != phase)
        {
            phase = now;
            // 보통과 쉬움은 고른 전략의 초반·중반·후반을 그대로 이어 간다.
            if (Level == Difficulty.Level.Hard) Adopt(CounterPlan(), gameTime);
            brain.SwitchStrategy(StrategyBook.Build(plan, phase, race), "단계 전환");
        }

        // 어려움은 단계 중간에도 상대 병력을 살펴 유리한 전략으로 갈아탄다.
        watchTimer += Time.deltaTime;
        if (Level == Difficulty.Level.Hard && watchTimer >= 15f)
        {
            watchTimer = 0f;
            if (gameTime >= 90f && gameTime - lastSwitch >= 60f)
            {
                var next = CounterPlan();
                if (next != plan)
                {
                    Adopt(next, gameTime);
                    brain.SwitchStrategy(StrategyBook.Build(plan, phase, race, true), "상대에 맞춰 전환");
                }
            }
        }

        holdTimer += Time.deltaTime;
        if (holdTimer >= 1f)
        {
            holdTimer = 0f;
            DecideHold();
        }

        judgeTimer += Time.deltaTime;
        if (judgeTimer >= 1f)
        {
            judgeTimer = 0f;
            JudgeBattle();
            if (Level != Difficulty.Level.Easy) BotSquads.Think(team, brain.State, Regrouping(team), attackLane[team], plan.finisher == "사냥");
            if (Level == Difficulty.Level.Hard) PunishBoom();
        }

        played += Time.deltaTime;
        bool attackNow = brain.State == TacticalState.Attack;
        if (attackNow && !attacking[team]) ChooseLanes();
        attacking[team] = attackNow;

        airTimer += Time.deltaTime;
        if (airTimer >= (Level == Difficulty.Level.Hard ? 10f : 20f) && Level != Difficulty.Level.Easy)
        {
            airTimer = 0f;
            AnswerAir();
        }
    }

    private bool HomeInDanger()
    {
        BaseController home = null, foe = null;
        foreach (var b in BaseController.activeBases)
            if (b != null && !b.isOutpost) { if (b.CompareTag(MyTag)) home = b; else foe = b; }
        if (home == null || (foe != null && foe.currentHP < foe.maxHP * 0.35f)) return false;
        float enemy = 0f, own = 0f;
        foreach (var u in UnitController.activeUnits)
        {
            float power = Power(u);
            if (power <= 0f || Vector3.Distance(u.transform.position, home.transform.position) > 12f) continue;
            if (u.CompareTag(MyTag)) own += power; else if (FogOfWar.Sees(team, u.transform.position)) enemy += power;
        }
        // 일꾼 몇 마리를 건드리는 정도로는 돌아오지 않는다.
        return enemy > 60f && enemy > own * 1.3f;
    }

    private float played; // 판이 시작되고 지난 시간

    // 싸움터의 전력을 보고, 불리하면 물러나 다시 모이고 크게 앞서면 밀고 나간다. (쉬움은 하지 않는다)
    private void JudgeBattle()
    {
        if (Level == Difficulty.Level.Easy) return;
        bool hard = Level == Difficulty.Level.Hard;

        Vector3 front = Vector3.zero;
        int fighting = 0, army = 0;
        float mine = 0f, theirs = 0f;
        foreach (var u in UnitController.activeUnits)
        {
            float power = Power(u);
            if (power <= 0f) continue;
            if (!u.CompareTag(MyTag)) { if (FogOfWar.Remembers(team, u)) theirs += power; continue; }
            mine += power;
            army++;
            if (brain.State == TacticalState.Attack && u.HasEnemyInDetectRange()) { front += u.transform.position; fighting++; }
        }

        // 어려움: 나가 있는 사이에 본진이 털리고 있으면 끝내기 직전이 아닌 한 돌아와 지킨다.
        if (hard && brain.State == TacticalState.Attack && HomeInDanger())
        {
            losing = 0;
            regroupUntil[team] = Time.time + 8f;
            brain.Retreat();
            return;
        }

        if (brain.State == TacticalState.Attack)
        {
            if (fighting == 0) { losing = 0; return; }
            front /= fighting;
            float here = 0f, there = 0f;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || u.isDecoy || UnitKinds.IsWorker(u.unitType)) continue;
                if (Vector3.Distance(u.transform.position, front) > 12f) continue;
                if (!u.CompareTag(MyTag) && !FogOfWar.Sees(team, u.transform.position)) continue;
                float power = u.currentHP * 0.1f + u.attackDamage;
                if (u.CompareTag(MyTag)) here += power; else there += power;
            }
            // 거의 부순 본진 앞에서는 물러나지 않는다.
            foreach (var b in BaseController.activeBases)
                if (b != null && !b.isOutpost && !b.CompareTag(MyTag) && b.currentHP < b.maxHP * 0.3f &&
                    Vector3.Distance(b.transform.position, front) < 16f) { losing = 0; return; }
            // 속결 전략은 밀어붙이는 것이 힘이라 물러나지 않는다.
            if (plan.finisher == "속결") return;
            losing = there > here * (hard ? 1.6f : 1.9f) ? losing + 1 : 0;
            if (losing < 2) return;
            losing = 0;
            regroupUntil[team] = Time.time + (hard ? 15f : 20f);
            brain.Retreat();
            return;
        }

        losing = 0;
        if (brain.State != TacticalState.Defend) return;
        // 다시 모여 전력이 앞서면 쉬는 시간을 줄인다.
        if (Regrouping(team) && mine > theirs * 1.3f && army >= 6) regroupUntil[team] = 0f;
        if (!Regrouping(team) && army >= 12 && mine > theirs * (hard ? 1.8f : 2.2f)) brain.Advance();
        // 상대 병력이 크게 비었으면 12명을 채우기 전에도 그 틈을 친다.
        else if (played > 240f && !Regrouping(team) && army >= 8 && mine > theirs * (hard ? 2.5f : 3f)) brain.Advance();
        // 길게 끌린 판: 아는 적 병력이 거의 없으면 수가 적어도 밀고 나가 끝낸다(양쪽 다 자원이 말라 멈추는 것을 막는다).
        else if (played > 900f && !Regrouping(team) && army >= 4 && mine > theirs * 3f) brain.Advance();
    }

    // 그 갈래에서 상대에게 가장 가까운 내 거점. 없으면 본진.
    private BaseController Front(int lane) => FrontFor(lane, team);

    public static BaseController FrontOf(int lane) => FrontFor(lane, 1);

    private static BaseController FrontFor(int lane, int team)
    {
        BaseController home = null, best = null;
        float toward = team == 1 ? -1f : 1f;
        string MyTag = team == 1 ? "Enemy" : "Player";
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(MyTag)) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (!b.isConstructed || LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y * toward > best.transform.position.y * toward) best = b;
        }
        return best != null ? best : home;
    }

    private static float Power(UnitController u) =>
        u == null || u.isDead || u.IsStaticUnit || u.isDecoy || UnitKinds.IsWorker(u.unitType)
            ? 0f : u.currentHP * 0.1f + u.attackDamage;

    // 거점마다 따로 판단한다: 둘레 전력이 상대의 절반 아래면 그 거점만 버틴다. 상대가 물러나면 푼다.
    private void DecideHold()
    {
        bool allowed = Level != Difficulty.Level.Easy && brain.State != TacticalState.Attack;
        foreach (var home in BaseController.activeBases)
        {
            if (home == null || !home.isConstructed || !home.CompareTag(MyTag)) continue;
            bool hold = false;
            if (allowed)
            {
                float theirs = 0f, mine = 0f;
                foreach (var u in UnitController.activeUnits)
                {
                    if (u == null || Vector3.Distance(u.transform.position, home.transform.position) > 10f) continue;
                    if (u.CompareTag(MyTag)) mine += Power(u); else theirs += Power(u);
                }
                foreach (var u in home.garrisonedUnits) if (!UnitKinds.IsWorker(u.unitType)) mine += Power(u);
                hold = LaneHold.IsHeld(home) ? theirs > mine * 0.8f : theirs > 0f && theirs > mine * 2f;
            }
            LaneHold.Set(home, hold); // 내 편 봇은 플레이어의 버티기와 같은 것을 쓴다
        }
    }

    private void ClearHolds()
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(MyTag)) LaneHold.Set(b, false);
    }


    private void ChooseLanes()
    {
        // 병력이 적을 때 둘로 나누면 각개격파당하므로 넉넉할 때만 두 갈래로 간다.
        int army = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag(MyTag) && Power(u) > 0f) army++;
        split[team] = Level == Difficulty.Level.Hard && army >= 20;
        if (Level == Difficulty.Level.Normal) attackLane[team] = 1 - attackLane[team];
        // 말려 죽이기는 상대 병력이 적은 갈래로 돌아간다.
        if (Level == Difficulty.Level.Hard || (plan.finisher == "말려 죽이기" && Level != Difficulty.Level.Easy))
        {
            int left = 0, right = 0;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || u.CompareTag(MyTag) || !FogOfWar.Remembers(team, u)) continue;
                int side = LaneMap.LaneOf(u.transform.position.x);
                if (side == LaneMap.LEFT) left++; else if (side == LaneMap.RIGHT) right++;
            }
            attackLane[team] = left <= right ? LaneMap.LEFT : LaneMap.RIGHT;
            if (plan.finisher == "말려 죽이기") split[team] = false;
        }
        AimAtExpansions();
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag(MyTag)) u.botLane = -1;
    }

    // 확인한 적 확장 거점이 있는 갈래를 노린다. 그 갈래에 본 병력이 훨씬 많으면 돌아간다.
    private void AimAtExpansions()
    {
        if (Level == Difficulty.Level.Easy) return;
        var score = new int[2];
        bool found = false;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isOutpost || b.CompareTag(MyTag) || !FogOfWar.Knows(team, b)) continue;
            int side = LaneMap.LaneOf(b.transform.position.x);
            if (side < 0) continue;
            score[side] += 6;
            found = true;
        }
        if (!found) return;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.IsStaticUnit || u.CompareTag(MyTag) || UnitKinds.IsWorker(u.unitType) || !FogOfWar.Remembers(team, u)) continue;
            int side = LaneMap.LaneOf(u.transform.position.x);
            if (side >= 0) score[side]--;
        }
        if (score[0] != score[1]) attackLane[team] = score[0] > score[1] ? LaneMap.LEFT : LaneMap.RIGHT;
    }

    // 공격 중인 봇 병력이 먼저 지나갈 곳. 중앙선을 넘었거나 직접 지휘 중이면 없다.
    public static Vector3? Waypoint(UnitController unit)
    {
        int t = unit.CompareTag("Enemy") ? 1 : 0;
        if (!attacking[t]) return null;
        float y = unit.transform.position.y;
        if (t == 1 ? y <= 3f : y >= -3f) return null;
        if (unit.botLane < 0) unit.botLane = split[t] ? assigned++ % 2 : attackLane[t];
        float x = unit.botLane == LaneMap.LEFT ? -LaneMap.LANE_X : LaneMap.LANE_X;
        return new Vector3(x, 0f, 0f);
    }

    private bool punished;

    private void PunishBoom()
    {
        float time = SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
        if (punished || plan.finisher == "사냥" || plan.finisher == "성장" || time < 60f || time > 360f) return;
        int theirs = 0, army = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.CompareTag(MyTag) || !FogOfWar.Remembers(team, u)) continue;
            if (UnitKinds.IsWorker(u.unitType)) theirs++; else if (!u.IsStaticUnit) army++;
        }
        if (theirs < 14 || army > theirs / 2) return;
        punished = true;
        Adopt(StrategyBook.Of(race)[8], time);
        brain.SwitchStrategy(StrategyBook.Build(plan, phase, race, true), "일꾼 불리기 저격");
    }

    private void CountOpponent(out int melee, out int ranged, out int flying)
    {
        melee = ranged = flying = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.CompareTag(MyTag) || !FogOfWar.Remembers(team, u) || u.IsStaticUnit) continue;
            if (UnitKinds.IsWorker(u.unitType)) continue;
            if (u.isFlyingUnit) flying++; else if (u.isRangedUnit) ranged++; else melee++;
        }
    }

    private void Adopt(StrategyBook.Plan next, float gameTime)
    {
        if (next == plan) return;
        plan = next;
        lastSwitch = gameTime;
        planNames[team] = plan.name;
        Debug.Log($"[{MyTag}] 전략 전환: {plan.name}");
    }

    // 지금 단계의 조합 중에서 비행을 칠 수 있는 병력의 비율
    private float AirCover(StrategyBook.Plan candidate)
    {
        float total = 0f, air = 0f;
        foreach (var entry in StrategyBook.Parse(candidate.phases[phase].mix))
        {
            var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(entry.Key) : null;
            total += entry.Value;
            if (data != null && (data.isRangedUnit && data.attackDamage > 0f || entry.Key == UnitType.SkyBlade)) air += entry.Value;
        }
        return total > 0f ? air / total : 0f;
    }

    // 상대가 가장 많이 가진 것에 맞는 전략. 지금 전략이 이미 맞으면 그대로 간다.
    private StrategyBook.Plan CounterPlan()
    {
        CountOpponent(out int melee, out int ranged, out int flying);
        if (melee + ranged + flying < 4) return plan;
        bool air = flying >= 3;
        var want = air ? StrategyBook.Counter.Flying
                 : ranged > melee ? StrategyBook.Counter.Ranged : StrategyBook.Counter.Melee;
        if (plan.counter == want && (!air || AirCover(plan) >= 0.3f)) return plan;

        var fits = new List<StrategyBook.Plan>();
        foreach (var candidate in StrategyBook.Of(race))
            if (air ? AirCover(candidate) >= 0.3f && (candidate.counter == want || AirCover(candidate) >= 0.5f)
                    : candidate.counter == want)
                fits.Add(candidate);
        return fits.Count > 0 ? fits[Random.Range(0, fits.Count)] : plan;
    }

    private void AnswerAir()
    {
        CountOpponent(out _, out _, out int flying);
        if (flying < (Level == Difficulty.Level.Hard ? 1 : 2) || brain.Queued > 4) return;
        var type = race == UnitRace.Demonic ? UnitType.Medusa : race == UnitRace.Angelic ? UnitType.Radiant
                 : flying >= 3 && Random.value < 0.35f ? UnitType.Ballista : UnitType.Archer; // 비행이 많으면 노포병도 섞는다
        brain.Enqueue(new BuildStep { stepType = BuildStepType.Unit, unitType = type, count = 1, weight = 50f });
    }
}
