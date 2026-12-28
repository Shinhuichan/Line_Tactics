using System.Linq;
using UnityEngine;

// 거점을 짓기 전의 확인(보통·어려움 BOT).
// 1) 본 적(안개 속 기억 포함)이 자리 35 안에 있으면 짓지 않는다.
// 2) 자리가 안 보이면 가장 빠른 병사 한 명을 먼저 보내고, 25초가 지나도 못 보면 짓는다.
// 유닛의 행동은 바꾸지 않고 사람이 내리는 공격 이동과 같은 명령만 쓴다.
public static class ExpansionScout
{
    private const float FOE_RADIUS = 35f, SCOUT_WAIT = 25f;
    // 정찰을 기다리는 자리: 처음 고른 시각, 마지막으로 고른 시각, 다음에 명령할 시각
    private static readonly Vector3[] spot = new Vector3[2];
    private static readonly float[] first = new float[2], asked = { -99f, -99f }, order = new float[2];

    public static void Reset()
    {
        asked[0] = asked[1] = -99f;
        order[0] = order[1] = 0f;
    }

    public static bool Refuses(string teamTag, int team, Vector3 at)
    {
        if (Difficulty.Of(team) == Difficulty.Level.Easy) return false;
        if (UnitController.activeUnits.Any(u => ArmyPower.Counts(u) && !u.CompareTag(teamTag) &&
                (u.transform.position - at).sqrMagnitude <= FOE_RADIUS * FOE_RADIUS && FogOfWar.Remembers(team, u))) return true;
        // 상대 병력을 한 번도 못 본 초반에는 정찰을 기다리지 않는다.
        if (!AttackJudge.Met(team) || FogOfWar.Sees(team, at)) return false;
        float now = Time.time;
        if (now - asked[team] > 40f || (spot[team] - at).sqrMagnitude > 1f && now - asked[team] > 1f)
        {
            spot[team] = at;
            first[team] = asked[team] = now;
        }
        if ((spot[team] - at).sqrMagnitude > 1f) return true;
        asked[team] = now;
        return now - first[team] < SCOUT_WAIT;
    }

    // 0.5초마다 봇 전술에서 부른다.
    public static void Drive(TeamBot brain)
    {
        int team = brain.Team;
        if (brain.State == TacticalState.Attack) return;
        float now = Time.time;
        if (now - asked[team] >= 2f || now < order[team] || FogOfWar.Sees(team, spot[team])) return;
        var scout = UnitController.activeUnits.Where(u => ArmyPower.Counts(u) && !u.mate && u.CompareTag(brain.myTeamTag))
            .OrderByDescending(u => u.moveSpeed).ThenBy(u => (u.transform.position - spot[team]).sqrMagnitude).FirstOrDefault();
        if (scout == null) return;
        scout.SetStateToAttackMove(spot[team]);
        order[team] = now + 6f;
    }
}
