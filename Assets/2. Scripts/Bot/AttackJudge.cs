using System.Collections.Generic;
using UnityEngine;

// 공격 판단(보통·어려움). 안개 속에서 본 거점만 목표로 하고, 못 본 적도 서서히 줄여 가며 기억한다(Parts 8, 16 = 켜 둠).
// 출발을 미루는 판단(1 전력 비교, 2 핵심 유닛·연구, 4 상대 왕성 앞 정찰)은 사용자 결정(12-26)으로 켠다. MAX_WAIT 넘게 미루지 않는다. 유닛이 스스로 하는 행동은 바꾸지 않는다. 두 편이 같은 규칙이다.
public static class AttackJudge
{
    public static int Teams = 3; // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적
    public static int Parts = 1 | 2 | 4 | 8 | 16; // 1 전력, 2 핵심, 4 정찰, 8 목표, 16 기억
    public static float MAX_WAIT = 15f, ENOUGH = 0.6f;
    public const float SCOUT_LEAD = 25f, FRESH = 60f, HALF_LIFE = 120f;

    private struct Sighting { public float power, at; }
    private static readonly Dictionary<UnitController, Sighting>[] seen =
        { new Dictionary<UnitController, Sighting>(), new Dictionary<UnitController, Sighting>() };
    private static readonly List<UnitController> gone = new List<UnitController>();
    private static readonly float[] known = new float[2];
    private static readonly float[] since = { -1f, -1f };
    private static readonly float[] asked = new float[2];
    private static readonly bool[] peeked = new bool[2], met = new bool[2];

    public static bool Uses(int team) => (Teams & (1 << team)) != 0 && Difficulty.Of(team) != Difficulty.Level.Easy;

    public static void Reset(int team)
    {
        seen[team].Clear();
        known[team] = asked[team] = 0f;
        since[team] = -1f;
        peeked[team] = met[team] = false;
    }

    // 마지막으로 본 규모. 1분이 지난 것은 없애지 않고 서서히 줄여 셈한다.
    public static float Known(int team) => known[team];

    // 상대 병력을 한 번이라도 본 적이 있는가
    public static bool Met(int team) => met[team];

    // 봇의 정찰 담당이 1초마다 부른다.
    public static void Observe(int team)
    {
        string mine = team == 0 ? "Player" : "Enemy";
        float air = ArmyPower.Air(mine), now = Time.time;
        foreach (var u in UnitController.activeUnits)
        {
            if (!ArmyPower.Counts(u) || u.CompareTag(mine) || !FogOfWar.Remembers(team, u)) continue;
            seen[team][u] = new Sighting { power = ArmyPower.Of(u, air), at = now };
            met[team] = true;
        }
        float sum = 0f;
        gone.Clear();
        foreach (var pair in seen[team])
        {
            var u = pair.Key;
            // 쓰러졌거나(자리를 다시 쓴 것 포함) 내 편이 된 것은 지운다.
            if (u == null || u.isDead || u.CompareTag(mine)) { gone.Add(u); continue; }
            float old = now - pair.Value.at - FRESH;
            float weight = old <= 0f ? 1f : Mathf.Pow(0.5f, old / HALF_LIFE);
            if (weight < 0.1f) gone.Add(u);
            else sum += pair.Value.power * weight;
        }
        foreach (var u in gone) seen[team].Remove(u);
        known[team] = sum;
    }

    // 정해진 시각의 공격을 지금 내보내도 되는가
    public static bool Ready(TeamBot brain, float myPower)
    {
        int team = brain.Team;
        if (!Uses(team)) return true;
        float now = Time.time;
        // 한동안 묻지 않았으면(병력이 모자랐으면) 처음부터 다시 기다린다.
        if (since[team] < 0f || now - asked[team] > 5f)
        {
            since[team] = now;
        }
        asked[team] = now;


        bool ready = ((Parts & 1) == 0 || met[team] && myPower >= known[team] * ENOUGH) && ((Parts & 2) == 0 || CoreReady(brain));
        if (!ready && now - since[team] < MAX_WAIT) return false;
        since[team] = -1f;
        peeked[team] = false;
        return true;
    }

    // 출발 시각이 가까우면 갈래를 정하고 병력 하나로 상대 왕성 앞을 한 번 살핀다. 살피느라 출발을 붙잡지는 않는다.
    public static void Scout(TeamBot brain)
    {
        int team = brain.Team;
        if (!Uses(team) || (Parts & 4) == 0 || brain.Director == null || peeked[team]) return;
        brain.Director.PrepareLane();
        Vector3 front = brain.Director.RivalFront();
        peeked[team] = FogOfWar.Sees(team, front) || BotSquads.Peek(team, front);
    }

    // 전략의 핵심 유닛(비중이 가장 큰 것)과 첫 연구가 갖춰졌는가
    private static bool CoreReady(TeamBot brain)
    {
        var strategy = brain.Strategy;
        if (strategy == null) return true;
        BuildStep core = default;
        bool hasCore = false;
        UpgradeData research = null;
        foreach (var step in strategy.midGameComposition)
        {
            if (step.stepType == BuildStepType.Unit && (!hasCore || step.weight > core.weight)) { core = step; hasCore = true; }
            if (step.stepType == BuildStepType.Upgrade && research == null) research = step.upgradeData;
        }
        if (research != null && UpgradeManager.I != null && !UpgradeManager.I.IsUnlocked(research, brain.myTeamTag)) return false;
        if (!hasCore) return true;
        int need = GameRules.Population(core.unitType) >= 3 ? 1 : 2, have = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.mate && u.unitType == core.unitType && u.CompareTag(brain.myTeamTag)) have++;
        return have >= need;
    }
}
