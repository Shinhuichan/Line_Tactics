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
        CastleCare.Reset();
        SurrenderCare.Reset();
        PartBot.Reset();
        ExpansionScout.Reset();
        WorkerHide.Reset();
        for (int i = 0; i < 2; i++) regroupUntil[i] = waryUntil[i] = beaten[i] = 0f;
        for (int team = 0; team < 2; team++)
        {
            attacking[team] = split[team] = false;
            regroupUntil[team] = 0f;
        }
    }

    private static readonly float[] regroupUntil = new float[2], waryUntil = new float[2], beaten = new float[2];
    public const float REGROUP = 20f, WARY = 75f, STRONGER = 1.25f;

    // 물러난 뒤에는 잠시 모으고, 그 뒤에도 물러났을 때보다 뚜렷이 세지기 전에는 다시 나서지 않는다.
    // 수비병에게 밀려 물러났다가 곧바로 다시 나서기를 되풀이하던 것을 막는다.
    public static bool Regrouping(int side) =>
        Time.time < regroupUntil[side] || Time.time < waryUntil[side] && Strength(side) < beaten[side] * STRONGER;

    public static void FellBack(int side)
    {
        regroupUntil[side] = Time.time + REGROUP;
        waryUntil[side] = Time.time + WARY;
        beaten[side] = Strength(side);
    }

    private static float Strength(int side)
    {
        float sum = 0f;
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag(side == 1 ? "Enemy" : "Player")) sum += Power(u, 0f); // 내 병력끼리의 앞뒤 비교라 상성은 보지 않는다
        return sum;
    }

    private float judgeTimer;
    private int losing;


    private IStrategyBot brain;
    private StrategyBook.Plan plan;
    private UnitRace race;
    private int team, phase;
    private float airTimer, holdTimer, watchTimer, lastSwitch;

    // BOT 지능 후보 4: 본 거대형·기계에 맞는 병력을 섞는다. 효과를 재기 전이라 꺼 둔다(비트 0 = 파랑, 1 = 빨강).
    public static int TagTeams = 3;
    public static readonly int[] Tagged = new int[2]; // 모의 시험 확인용

    private Difficulty.Level Level => Difficulty.Of(team);
    private string MyTag => team == 1 ? "Enemy" : "Player";

    public BotStrategyData Begin(IStrategyBot bot, UnitRace myRace)
    {
        brain = bot;
        team = bot.Team;
        race = myRace;
        var pool = StrategyBook.Pool(race, Level);
        int forced = team == 1 && Challenge.EnemyPlan(race) >= 0 ? Challenge.EnemyPlan(race) : team == 1 && Versus.Hosting ? NetBots.Plan[1] : Versus.Refereeing ? -1 : Arena.Plan[team];
        // 번호를 정해 준 판(도전, 모의)은 상위 10종에서, 아니면 난이도의 전략표에서 무작위로 고른다.
        plan = forced >= 0 ? StrategyBook.Of(race)[forced % StrategyBook.Of(race).Length]
                           : StrategyBook.For(race, Level)[pool[Random.Range(0, pool.Length)]];
        // 보통·어려움은 전략 부품(통째 전략이 있으면 쉬움까지)을 이어 붙인다. 번호를 정해 준 판, 도전, 특별 모드는 위의 전략표대로 한다.
        if (forced < 0 && (Level >= Difficulty.Level.Normal || PartBot.Has(race)) && !Challenge.Active && !Modes.Active && (PartBot.Teams & (1 << team)) != 0)
            plan = PartBot.Begin(team, race);
        phase = 0;
        watchTimer = lastSwitch = 0f;
        planNames[team] = plan.name;
        attackLane[team] = Random.Range(0, 2);
        attacking[team] = split[team] = false;
        ClearHolds();
        AttackJudge.Reset(team);
        aimed = false;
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
            // 쉬움은 고른 전략을 그대로 이어 간다. 보통은 단계가 바뀔 때, 어려움은 그 사이에도 상대를 보고 갈아탄다.
            if (PartBot.On(team)) Adopt(PartBot.Next(team, race, phase), gameTime);
            else if (Level >= Difficulty.Level.Normal) Adopt(CounterPlan(), gameTime);
            brain.SwitchStrategy(StrategyBook.Build(plan, phase, race), "단계 전환");
        }

        // 어려움은 단계 중간에도 상대 병력을 살펴 유리한 전략으로 갈아탄다.
        watchTimer += Time.deltaTime;
        if (Level == Difficulty.Level.Hard && !PartBot.On(team) && watchTimer >= 15f)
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
            if (Level >= Difficulty.Level.Normal) BotSquads.Think(team, brain.State, Regrouping(team), attackLane[team], plan.finisher == "사냥");
        }

        played += Time.deltaTime;
        bool attackNow = brain.State == TacticalState.Attack;
        if (attackNow && !attacking[team])
        {
            if (!aimed) ChooseLanes();
            aimed = false;
        }
        attacking[team] = attackNow;

        airTimer += Time.deltaTime;
        if (airTimer >= 20f && Level >= Difficulty.Level.Normal)
        {
            airTimer = 0f;
            AnswerAir();
            if ((TagTeams & (1 << team)) != 0) AnswerTags();
        }
    }

    private float played; // 판이 시작되고 지난 시간

    // 싸움터의 전력을 보고, 불리하면 물러나 다시 모이고 크게 앞서면 밀고 나간다. (쉬움은 하지 않는다)
    private void JudgeBattle()
    {
        if (Level < Difficulty.Level.Normal) return;

        Vector3 front = Vector3.zero;
        int fighting = 0, army = 0;
        float mine = 0f, theirs = 0f;
        string foe = team == 1 ? "Player" : "Enemy";
        float theirAir = ArmyPower.Air(foe, team), myAir = ArmyPower.Air(MyTag);
        foreach (var u in UnitController.activeUnits)
        {
            float power = Power(u, u != null && u.CompareTag(MyTag) ? theirAir : myAir);
            if (power <= 0f) continue;
            if (!u.CompareTag(MyTag)) { if (FogOfWar.Remembers(team, u)) theirs += power; continue; }
            mine += power;
            army++;
            if (brain.State == TacticalState.Attack && u.HasEnemyInDetectRange()) { front += u.transform.position; fighting++; }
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
                // 성채 유닛은 체력이 사실상 끝이 없어 공격력으로만 센다(ArmyPower.Judged).
                float power = ArmyPower.Judged(u, u.CompareTag(MyTag) ? theirAir : myAir);
                if (u.CompareTag(MyTag)) here += power; else there += power;
            }
            // 거의 부순 본진 앞에서는 물러나지 않는다.
            foreach (var b in BaseController.activeBases)
                if (b != null && !b.isOutpost && !b.CompareTag(MyTag) && b.currentHP < b.maxHP * 0.3f &&
                    Vector3.Distance(b.transform.position, front) < 16f) { losing = 0; return; }
            // 속결 전략은 밀어붙이는 것이 힘이라 물러나지 않는다.
            if (plan.finisher == "속결") return;
            losing = there > here * 1.9f ? losing + 1 : 0;
            if (losing < 2) return;
            losing = 0;
            FellBack(team);
            brain.Retreat();
            return;
        }

        losing = 0;
        if (brain.State != TacticalState.Defend) return;
        if (AttackJudge.Uses(team) && (AttackJudge.Parts & 16) != 0)
        {
            // 안 보인다고 없는 것으로 치지 않는다. 한 번도 못 봤으면 정찰이 먼저다(시각이 된 공격은 따로 나간다).
            theirs = Mathf.Max(theirs, AttackJudge.Known(team));
            if (!AttackJudge.Met(team) && played <= 900f) return;
        }
        // 다시 모여 전력이 앞서면 쉬는 시간을 줄인다.
        if (Regrouping(team) && mine > theirs * 1.3f && mine >= beaten[team] * STRONGER && army >= 6) regroupUntil[team] = waryUntil[team] = 0f;
        if (!Regrouping(team) && army >= 12 && mine > theirs * 2.2f) brain.Advance();
        // 상대 병력이 크게 비었으면 12명을 채우기 전에도 그 틈을 친다.
        else if (played > 240f && !Regrouping(team) && army >= 8 && mine > theirs * 3f) brain.Advance();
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

    // 대공과 상성까지 본 전투력. 고정 화력은 여기서 세지 않는다.
    private static float Power(UnitController u, float enemyAir) =>
        u == null || u.IsStaticUnit ? 0f : ArmyPower.Judged(u, enemyAir);

    // 거점마다 따로 판단한다: 둘레 전력이 상대의 절반 아래면 그 거점만 버틴다. 상대가 물러나면 푼다.
    private void DecideHold()
    {
        bool allowed = Level >= Difficulty.Level.Novice && brain.State != TacticalState.Attack;
        float theirAir = ArmyPower.Air(team == 1 ? "Player" : "Enemy", team), myAir = ArmyPower.Air(MyTag);
        foreach (var home in BaseController.activeBases)
        {
            if (home == null || !home.isConstructed || !home.CompareTag(MyTag)) continue;
            bool hold = false;
            if (allowed)
            {
                float theirs = 0f, mine = 0f;
                // 성채 유닛이 둘 이상이면 병력을 숨기고 성채에 맡기는 편이 낫다.
                bool walled = SpawnManager.CastleCount(home) >= 2;
                foreach (var u in UnitController.activeUnits)
                {
                    if (u == null || Vector3.Distance(u.transform.position, home.transform.position) > 10f) continue;
                    if (walled && u.IsStaticUnit) continue;
                    if (u.CompareTag(MyTag)) mine += Power(u, theirAir); else theirs += Power(u, myAir);
                }
                foreach (var u in home.garrisonedUnits) if (!UnitKinds.IsWorker(u.unitType)) mine += Power(u, theirAir);
                // 숨길 병력이 없으면 여기서는 버티지 않는다. 일꾼이 맞서도 지는 때만 WorkerHide 가 버티게 한다.
                hold = mine > 0f && (LaneHold.IsHeld(home) ? theirs > mine * 0.8f : theirs > mine * (walled ? 1.1f : 2f));
            }
            LaneHold.Set(home, hold | WorkerHide.Wants(team, home)); // 내 편 봇은 플레이어의 버티기와 같은 것을 쓴다
        }
    }

    private void ClearHolds()
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(MyTag)) LaneHold.Set(b, false);
    }


    private bool aimed; // 출발 전에 갈래를 이미 골랐는가

    // 공격을 기다리는 동안 갈래를 먼저 정해 그쪽을 살핀다.
    public void PrepareLane()
    {
        if (aimed) return;
        ChooseLanes();
        aimed = true;
    }

    // 공격할 갈래의 상대 왕성 앞
    public Vector3 RivalFront()
    {
        float y = (LaneMap.END - 8f) * (team == 0 ? 1f : -1f);
        return new Vector3(RoadPath.X(attackLane[team] == LaneMap.LEFT ? -1 : 1, y), y, 0f);
    }

    private void ChooseLanes()
    {
        split[team] = false; // 두 갈래로 나누면 각개격파돼 모든 난이도가 한 갈래로 몬다.
        if (Level == Difficulty.Level.Normal || Level == Difficulty.Level.Expert) attackLane[team] = 1 - attackLane[team];
        // 말려 죽이기는 상대 병력이 적은 갈래로 돌아간다.
        if (plan.finisher == "말려 죽이기" && Level >= Difficulty.Level.Normal)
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
        int forced = team == 1 ? Challenge.NextLane() : -1;
        if (forced >= 0) attackLane[team] = forced;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.mate && u.CompareTag(MyTag)) u.botLane = -1;
    }

    // 확인한 적 확장 거점이 있는 갈래를 노린다. 그 갈래에 본 병력이 훨씬 많으면 돌아간다.
    private void AimAtExpansions()
    {
        if (Level < Difficulty.Level.Normal) return;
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
        // 어려움은 강한 전략들 안에서만 갈아탄다.
        var all = StrategyBook.For(race, Level);
        var strong = System.Array.ConvertAll(StrategyBook.Pool(race, Difficulty.Level.Hard), i => all[i]);
        foreach (var candidate in Level == Difficulty.Level.Hard ? strong : all)
            if (air ? AirCover(candidate) >= 0.3f && (candidate.counter == want || AirCover(candidate) >= 0.5f)
                    : candidate.counter == want)
                fits.Add(candidate);
        return fits.Count > 0 ? fits[Random.Range(0, fits.Count)] : plan;
    }

    // 거인병·천벌포는 때리지 못하는 공중 병력(기구병·석상병·천검사)으로, 휴머닉은 방주를 노포병으로 상대한다.
    // 상대 하나에 둘까지만 갖춘다.
    private void AnswerTags()
    {
        if (brain.Queued > 4) return;
        int huge = 0, arks = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || u.CompareTag(MyTag) || !FogOfWar.Remembers(team, u)) continue;
            if (u.unitType == UnitType.Giant || u.unitType == UnitType.Luminar) huge++;
            else if (u.unitType == UnitType.Ark) arks++;
        }
        Mix(race == UnitRace.Demonic ? UnitType.Gargoyle : race == UnitRace.Angelic ? UnitType.SkyBlade : UnitType.Balloon, huge * 2);
        if (race == UnitRace.Humanic) Mix(UnitType.Ballista, arks * 2);
    }

    private void Mix(UnitType type, int enough)
    {
        if (enough <= 0) return;
        int have = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.CompareTag(MyTag) && u.unitType == type) have++;
        int want = Mathf.Min(enough - have, 2);
        for (int i = 0; i < want; i++)
        {
            brain.Enqueue(new BuildStep { stepType = BuildStepType.Unit, unitType = type, count = 1, weight = 50f });
            Tagged[team]++;
        }
    }

    private void AnswerAir()
    {
        CountOpponent(out _, out _, out int flying);
        if (flying < 2 || brain.Queued > 4) return;
        // 본 비행 둘마다 대공 하나 (한 번에 여섯까지)
        int want = Mathf.Clamp((flying + 1) / 2, 1, 6);
        for (int i = 0; i < want; i++)
        {
            var type = race == UnitRace.Demonic ? UnitType.Medusa : race == UnitRace.Angelic ? UnitType.Radiant
                     : flying >= 3 && Random.value < 0.35f ? UnitType.Ballista : UnitType.Archer; // 비행이 많으면 노포병도 섞는다
            brain.Enqueue(new BuildStep { stepType = BuildStepType.Unit, unitType = type, count = 1, weight = 50f });
        }
    }
}
