using System.Linq;
using UnityEngine;

// 전략 도감: 상대해 본 봇 전략이 하나씩 열린다. 상대해 보면 이름과 초반이, 이겨 보면 중반과 후반이 보인다.
// 보여 주기만 하고 게임 수치는 바꾸지 않는다.
public static class StrategyDex
{
    public const int UNKNOWN = 0, FACED = 1, BEATEN = 2;

    private static string Key(UnitRace race, string plan) => $"lt.dex.{(int)race}.{plan}";
    public static int State(UnitRace race, string plan) => PlayerPrefs.GetInt(Key(race, plan), UNKNOWN);

    // 이번에 새로 열린 것. 결과 화면에 한 줄로 알린다.
    public static string Fresh { get; private set; } = "";

    public static int Wins(UnitRace race, string plan) => PlayerPrefs.GetInt(Key(race, plan) + ".w", 0);
    public static int Losses(UnitRace race, string plan) => PlayerPrefs.GetInt(Key(race, plan) + ".l", 0);

    // 마지막으로 싸운 전략. 도감을 열면 여기가 골라져 있다.
    public static int LastRace => PlayerPrefs.GetInt("lt.dex.last.race", 0);
    public static int LastPlan => PlayerPrefs.GetInt("lt.dex.last.plan", 0);
    public static bool Complete(UnitRace race) => Count(race, BEATEN) >= StrategyBook.Of(race).Length;

    public static void Record(UnitRace enemy, string plan, bool won)
    {
        Fresh = "";
        if (string.IsNullOrEmpty(plan) || !StrategyBook.Of(enemy).Any(p => p.name == plan)) return;
        string score = Key(enemy, plan) + (won ? ".w" : ".l");
        PlayerPrefs.SetInt(score, PlayerPrefs.GetInt(score, 0) + 1);
        PlayerPrefs.SetInt("lt.dex.last.race", (int)enemy);
        PlayerPrefs.SetInt("lt.dex.last.plan", System.Array.FindIndex(StrategyBook.Of(enemy), p => p.name == plan));
        PlayerPrefs.Save();
        int before = State(enemy, plan), after = Mathf.Max(before, won ? BEATEN : FACED);
        if (after == before) return;
        PlayerPrefs.SetInt(Key(enemy, plan), after);
        PlayerPrefs.Save();
        Fresh = $"전략 도감: '{plan}'의 {(after == BEATEN ? "중반과 후반이" : "초반이")} 열렸습니다 (백과사전)";
    }

    public static void Forget() => Fresh = "";

    public static int Count(UnitRace race, int atLeast) => StrategyBook.Of(race).Count(p => State(race, p.name) >= atLeast);

    // "Shielder:4,Archer:4" → "성벽병 4, 궁수 4". 같은 종류는 더한다.
    public static string Mix(string mix, System.Func<UnitType, string> name) =>
        string.Join(", ", mix.Split(',')
            .Select(part => part.Split(':'))
            .Where(part => part.Length == 2)
            .GroupBy(part => part[0].Trim())
            .Select(g => (System.Enum.TryParse(g.Key, out UnitType type) ? name(type) : g.Key) + " " + g.Sum(part => int.TryParse(part[1], out int n) ? n : 0)));

    public static string Counter(StrategyBook.Counter counter) =>
        counter == StrategyBook.Counter.Melee ? "근접 병력에 강함" : counter == StrategyBook.Counter.Ranged ? "원거리 병력에 강함" :
        counter == StrategyBook.Counter.Flying ? "비행 병력에 강함" : "대공 병력에 강함";
}
