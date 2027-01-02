using UnityEngine;

// 직접 플레이의 난이도는 적 봇에만 적용한다. 자원 수급량은 건드리지 않는다.
// 행동(생산 예약, 연구, 확장, 공격 명령) 사이 간격과 전략의 적극성만 다르다.
public static class Difficulty
{
    // 약한 순서로 안식, 긴장, 격동, 악몽, 파멸(1~5단계). 1·3·5단계(Easy·Normal·Hard)는 예전의 쉬움·보통·어려움 자리다.
    public enum Level { Easy, Novice, Normal, Expert, Hard }
    public const int COUNT = 5;
    public static Level Current = Level.Normal;

    // 단계별 값. 왼쪽부터 1~5단계이며, 모의 결과에 따라 여기만 고친다.
    private static readonly string[] NAMES = { "안식", "긴장", "격동", "악몽", "파멸" };
    private static readonly float[] INTERVAL = { 2f, 1.5f, 1f, 0.7f, 0.5f };     // 행동 간격(초)
    private static readonly int[] WORKERS = { 8, 14, 24, 32, 40 };               // 일꾼 상한
    private static readonly int[] OUTPOSTS = { 1, 2, 3, 6, 6 };                  // 거점 수 상한
    private static readonly int[] ARMY_POPULATION = { 12, 24, int.MaxValue, int.MaxValue, int.MaxValue }; // 병력 인구 상한
    private static readonly float[] WAVE = { 1.4f, 1.2f, 1f, 1f, 1f };           // 공격 시점 배수
    private static readonly float[] EXPANSION = { 0.5f, 0.75f, 1f, 1.25f, 1.5f };

    private static readonly float[] nextAction = new float[2];

    // 0 = 내 편 봇, 1 = 적. 봇 대 봇 관전에서는 편마다 로비에서 고른 난이도를 쓴다.
    public static Level Of(int team) => team == 1 && Versus.Hosting ? NetBots.Level[1] : Versus.Refereeing ? NetBots.Level[0] : Arena.Enabled ? Arena.Levels[team] : team == 1 ? (Challenge.EasyEnemy ? Level.Easy : Modes.Active ? Modes.Level : Current) : Level.Normal;

    public static string Name(Level level) => NAMES[(int)level];
    public static string Label => Arena.Enabled ? $"{Name(Of(0))} 대 {Name(Of(1))}" : Name(Of(1));

    public static float Interval(Level level) => INTERVAL[(int)level];
    public static int WorkerCap(Level level) => WORKERS[(int)level];
    public static int OutpostCap(Level level) => OUTPOSTS[(int)level];
    public static int ArmyCap(Level level) => ARMY_POPULATION[(int)level];
    public static float Interval(int team) => Interval(Of(team));
    public static float WaveTiming(int team) => WAVE[(int)Of(team)];
    public static float ExpansionWeight(int team) => EXPANSION[(int)Of(team)];
    public static int MaxOutposts(int team) => OutpostCap(Of(team));
    public static int WorkerCap(int team) => WorkerCap(Of(team));
    // 전투 병력이 차지하는 인구의 상한. 일꾼은 세지 않고, 자원 수급은 모든 단계가 같다.
    public static int ArmyPopulationLimit(int team) => ArmyCap(Of(team));
    public const int EASY_ATTACK_ARMY = 3;   // 1단계는 상한 때문에 공격을 못 나가지 않게 출발 병력도 낮춘다.
    public static int AttackArmy(int team, int needed) => Of(team) == Level.Easy ? Mathf.Min(needed, EASY_ATTACK_ARMY) : Challenge.AttackArmy(needed);

    public static bool Defends(int team) => Of(team) >= Level.Novice;
    public static bool Researches(int team) => Of(team) >= Level.Novice;
    // 정찰·일꾼 숨기기·회군·싸움터 판단 같은 지능은 3단계부터다.
    public static bool Smart(int team) => Of(team) >= Level.Normal;

    // 저장된 단계를 읽는다. 예전의 세 단계(0·1·2)는 1·3·5단계로 옮긴다.
    public static Level Load(string key) => (Level)Mathf.Clamp(PlayerPrefs.HasKey(key + ".5") ? PlayerPrefs.GetInt(key + ".5", 2) : PlayerPrefs.GetInt(key, 1) * 2, 0, COUNT - 1);
    public static void Save(string key, Level level) => PlayerPrefs.SetInt(key + ".5", (int)level);

    public static void Reset() => nextAction[0] = nextAction[1] = 0f;
    public static bool Ready(int team) => Time.time >= nextAction[team];
    public static void Used(int team) => nextAction[team] = Time.time + Interval(team);
}
