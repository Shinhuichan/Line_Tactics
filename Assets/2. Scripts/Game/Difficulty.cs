using UnityEngine;

// 난이도는 적 봇에만 적용한다. 자원 수급량은 건드리지 않는다.
// 행동(생산 예약, 연구, 확장, 공격 명령) 사이 간격과 전략의 적극성만 다르다.
public static class Difficulty
{
    public enum Level { Easy, Normal, Hard }
    public static Level Current = Level.Normal;

    private static float nextAction;

    public static string Name(Level level) => level == Level.Easy ? "쉬움" : level == Level.Hard ? "어려움" : "보통";
    public static float Interval => Current == Level.Easy ? 2f : Current == Level.Hard ? 0.5f : 1f;
    public static float WaveTiming => Current == Level.Easy ? 1.4f : Current == Level.Hard ? 0.8f : 1f;
    public static float ExpansionWeight => Current == Level.Easy ? 0.5f : Current == Level.Hard ? 1.5f : 1f;
    public static int MaxOutposts => Current == Level.Easy ? 1 : 6;
    // 쉬움의 적은 전투 병력이 차지하는 인구가 여기까지다. 일꾼은 세지 않고, 자원 수급도 그대로다.
    public const int EASY_ARMY_POPULATION = 12;
    public const int EASY_ATTACK_ARMY = 3;   // 상한 때문에 공격을 못 나가지 않게 출발 병력도 낮춘다.
    public static int ArmyPopulationLimit => Current == Level.Easy ? EASY_ARMY_POPULATION : int.MaxValue;
    public static int AttackArmy(int needed) => Current == Level.Easy ? Mathf.Min(needed, EASY_ATTACK_ARMY) : needed;

    public static bool Defends => Current != Level.Easy;
    public static bool Researches => Current != Level.Easy;

    public static void Reset() => nextAction = 0f;
    public static bool Ready => Time.time >= nextAction;
    public static void Used() => nextAction = Time.time + Interval;
}
