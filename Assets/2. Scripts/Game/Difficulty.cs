using UnityEngine;

// 직접 플레이의 난이도는 적 봇에만 적용한다. 자원 수급량은 건드리지 않는다.
// 행동(생산 예약, 연구, 확장, 공격 명령) 사이 간격과 전략의 적극성만 다르다.
public static class Difficulty
{
    public enum Level { Easy, Normal, Hard }
    public static Level Current = Level.Normal;

    private static readonly float[] nextAction = new float[2];

    // 0 = 내 편 봇, 1 = 적. 봇 대 봇 관전에서는 편마다 로비에서 고른 난이도를 쓴다.
    public static Level Of(int team) => team == 1 && Versus.Hosting ? NetBots.Level[1] : Versus.Refereeing ? NetBots.Level[0] : Arena.Enabled ? Arena.Levels[team] : team == 1 ? (Challenge.EasyEnemy ? Level.Easy : Modes.Active ? Modes.Level : Current) : Level.Normal;

    public static string Name(Level level) => level == Level.Easy ? "쉬움" : level == Level.Hard ? "어려움" : "보통";
    public static string Label => Arena.Enabled ? $"{Name(Of(0))} 대 {Name(Of(1))}" : Name(Of(1));
    public static float Interval(int team) => Of(team) == Level.Easy ? 2f : Of(team) == Level.Hard ? 0.5f : 1f;
    public static float WaveTiming(int team) => Of(team) == Level.Easy ? 1.4f : 1f;
    public static float ExpansionWeight(int team) => Of(team) == Level.Easy ? 0.5f : Of(team) == Level.Hard ? 1.5f : 1f;
    public static int MaxOutposts(int team) => Of(team) == Level.Easy ? 1 : 6;
    // 쉬움의 봇은 전투 병력이 차지하는 인구가 여기까지다. 일꾼은 세지 않고, 자원 수급도 그대로다.
    public const int EASY_ARMY_POPULATION = 12;
    public const int EASY_ATTACK_ARMY = 3;   // 상한 때문에 공격을 못 나가지 않게 출발 병력도 낮춘다.
    public static int ArmyPopulationLimit(int team) => Of(team) == Level.Easy ? EASY_ARMY_POPULATION : int.MaxValue;
    public static int AttackArmy(int team, int needed) => Of(team) == Level.Easy ? Mathf.Min(needed, EASY_ATTACK_ARMY) : Challenge.AttackArmy(needed);

    public static bool Defends(int team) => Of(team) != Level.Easy;
    public static bool Researches(int team) => Of(team) != Level.Easy;

    public static void Reset() => nextAction[0] = nextAction[1] = 0f;
    public static bool Ready(int team) => Time.time >= nextAction[team];
    public static void Used(int team) => nextAction[team] = Time.time + Interval(team);
}
