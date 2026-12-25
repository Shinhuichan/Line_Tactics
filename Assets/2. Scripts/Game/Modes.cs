using System.Linq;
using UnityEngine;

// 오늘의 전장과 원정. 유닛 수치, 봇의 자원 수급량, 시작 이득은 바꾸지 않고 도전 과제의 규칙만 빌린다.
// 결과는 전적, 업적, 도전 별에 섞지 않고 여기에만 남긴다.
public static class Modes
{
    public enum Kind { None, Daily, Expedition, Protect }
    public static Kind Current = Kind.None;
    public static bool Active => Current != Kind.None && !Arena.Enabled;

    public const int STAGES = 6, RETRIES = 1;
    private static readonly int[] DailyRules = { Challenge.POOR, Challenge.ELITE, Challenge.ROADS, Challenge.TWIN, Challenge.SKY };

    public static string RaceName(int race) => race == 0 ? "휴머닉" : race == 1 ? "데모닉" : "엔젤릭";
    public static string RuleText(int rule) => rule < 0 ? "규칙 없음" : $"{Challenge.All[rule].name}: {Challenge.All[rule].rule}";

    // ── 오늘의 전장 ─────────────────────────────
    public struct Day { public int seed, mine, enemy, plan, rule; }

    public static int Today => Seed(System.DateTime.Now);

    // 같은 날짜는 언제나 같은 조합이다. 게임의 난수와 섞지 않는다.
    public static Day Of(int seed)
    {
        var random = new System.Random(seed);
        var day = new Day { seed = seed };
        day.mine = random.Next(3);
        day.enemy = random.Next(3);
        day.plan = random.Next(StrategyBook.Of((UnitRace)day.enemy).Length);
        day.rule = DailyRules[random.Next(DailyRules.Length)];
        return day;
    }

    private static Day daily;
    public static int Best(int seed) => PlayerPrefs.GetInt("lt.daily." + seed, 0); // 가장 빠른 승리(초). 0 = 아직

    // 오늘부터 거꾸로, 이긴 날이 며칠 이어졌는가. 오늘 아직 못 이겼으면 어제부터 센다.
    public static int Streak(System.DateTime today)
    {
        int n = 0;
        var day = today;
        if (Best(Seed(day)) == 0) day = day.AddDays(-1);
        while (n < 999 && Best(Seed(day)) > 0) { n++; day = day.AddDays(-1); }
        return n;
    }

    public static int Seed(System.DateTime date) => date.Year * 10000 + date.Month * 100 + date.Day;

    // ── 원정 ─────────────────────────────
    public static int Race => PlayerPrefs.GetInt("lt.exp.race", -1);        // -1 = 진행 중인 원정 없음
    public static int Step => Mathf.Clamp(PlayerPrefs.GetInt("lt.exp.step", 0), 0, STAGES - 1);
    public static int Retries => PlayerPrefs.GetInt("lt.exp.retry", RETRIES);
    public static bool Running => Race >= 0;
    public static bool Cleared(int race) => PlayerPrefs.GetInt("lt.exp.done." + race, 0) > 0;

    public static Difficulty.Level StepLevel(int step) => step < 2 ? Difficulty.Level.Easy : step < 4 ? Difficulty.Level.Normal : Difficulty.Level.Hard;

    // 2전과 4전은 둘 중 하나를 고른다.
    public static int[] Choices(int step) => step == 1 ? new[] { Challenge.TWIN, Challenge.POOR } : step == 3 ? new[] { Challenge.ELITE, Challenge.ROADS } : null;

    public static int StepRule(int step)
    {
        var choices = Choices(step);
        if (choices != null)
        {
            int picked = PlayerPrefs.GetInt("lt.exp.rule" + step, choices[0]);
            return choices.Contains(picked) ? picked : choices[0];
        }
        return step == STAGES - 1 ? Challenge.SKY : -1;
    }

    public static void Choose(int step, int rule) { PlayerPrefs.SetInt("lt.exp.rule" + step, rule); PlayerPrefs.Save(); }

    public static int StepEnemy(int step)
    {
        var order = PlayerPrefs.GetString("lt.exp.enemies", "012012");
        return step < order.Length ? Mathf.Clamp(order[step] - '0', 0, 2) : step % 3;
    }

    // 적 종족은 1~3전에 한 번씩, 4~6전에 다시 한 번씩 나온다.
    public static void NewExpedition(int race)
    {
        var random = new System.Random();
        string order = "";
        for (int half = 0; half < 2; half++)
            order += new string("012".OrderBy(c => random.Next()).ToArray());
        PlayerPrefs.SetString("lt.exp.enemies", order);
        PlayerPrefs.SetInt("lt.exp.race", race);
        PlayerPrefs.SetInt("lt.exp.step", 0);
        PlayerPrefs.SetInt("lt.exp.retry", RETRIES);
        PlayerPrefs.SetInt("lt.exp.playing", 0);
        PlayerPrefs.DeleteKey("lt.exp.rule1");
        PlayerPrefs.DeleteKey("lt.exp.rule3");
        PlayerPrefs.Save();
    }

    // 경기 도중에 게임을 끄거나 나갔으면 그 판은 진 것으로 친다.
    public static void SettleAbandoned()
    {
        if (PlayerPrefs.GetInt("lt.exp.playing", 0) == 0) return;
        PlayerPrefs.SetInt("lt.exp.playing", 0);
        Lost();
        PlayerPrefs.Save();
    }

    private static void Lost()
    {
        if (!Running) return;
        if (Retries > 0) PlayerPrefs.SetInt("lt.exp.retry", Retries - 1);
        else PlayerPrefs.SetInt("lt.exp.race", -1);
    }

    // ── 경기 ─────────────────────────────
    private static int playingStep;
    public static int Stage => playingStep; // 지금(방금) 치른 원정의 차례

    private static int protectRace, protectEnemy;

    public static void StartProtect(int race)
    {
        protectRace = race;
        protectEnemy = new System.Random().Next(3);
        Current = Kind.Protect;
    }

    public static void StartDaily()
    {
        daily = Of(Today);
        Current = Kind.Daily;
    }

    public static bool StartExpedition()
    {
        SettleAbandoned();
        if (!Running) return false;
        playingStep = Step;
        Current = Kind.Expedition;
        PlayerPrefs.SetInt("lt.exp.playing", 1);
        PlayerPrefs.Save();
        return true;
    }

    public static int MyRace => Current == Kind.Daily ? daily.mine : Current == Kind.Protect ? protectRace : Race;
    public static int EnemyRace => !Active ? -1 : Current == Kind.Daily ? daily.enemy : Current == Kind.Protect ? protectEnemy : StepEnemy(playingStep);
    public static int Rule => !Active || Current == Kind.Protect ? -1 : Current == Kind.Daily ? daily.rule : StepRule(playingStep);
    public static Difficulty.Level Level => Current == Kind.Daily || Current == Kind.Protect ? Difficulty.Level.Normal : StepLevel(playingStep);
    public static int EnemyPlan => Active && Current == Kind.Daily ? daily.plan : -1;

    public static string Line
    {
        get
        {
            if (!Active) return null;
            if (Current == Kind.Protect) return "나를 지켜라!   군주가 쓰러지면 끝";
            string head = Current == Kind.Daily ? "오늘의 전장" : $"원정 {playingStep + 1}/{STAGES}";
            return head + "   " + (Rule < 0 ? Difficulty.Name(Level) : Challenge.All[Rule].rule);
        }
    }

    public static string Result { get; private set; } = ""; // 결과 화면의 제목

    public static void Finished(bool won, int seconds)
    {
        Result = "";
        if (!Active) return;
        if (Current == Kind.Protect) { Result = global::Protect.Record(protectRace, seconds, won); return; }
        if (Current == Kind.Daily)
        {
            int best = Best(daily.seed);
            if (won && (best == 0 || seconds < best)) PlayerPrefs.SetInt("lt.daily." + daily.seed, Mathf.Max(1, seconds));
            Result = won ? $"오늘의 전장 승리  {seconds / 60}:{seconds % 60:00}" : "오늘의 전장 패배: 다시 도전할 수 있습니다";
        }
        else
        {
            if (PlayerPrefs.GetInt("lt.exp.playing", 0) == 0) return; // 이미 반영했다
            PlayerPrefs.SetInt("lt.exp.playing", 0);
            if (!won)
            {
                Lost();
                Result = Running ? $"원정 {playingStep + 1}전 패배: 한 번 더 도전할 수 있습니다" : "원정 종료: 두 번 졌습니다";
            }
            else if (playingStep + 1 >= STAGES)
            {
                PlayerPrefs.SetInt("lt.exp.done." + Race, 1);
                PlayerPrefs.SetInt("lt.exp.race", -1);
                Result = "원정 완료! 여섯 판을 모두 이겼습니다";
            }
            else
            {
                PlayerPrefs.SetInt("lt.exp.step", playingStep + 1);
                Result = $"원정 {playingStep + 1}전 승리: 다음은 {playingStep + 2}전";
            }
        }
        PlayerPrefs.Save();
    }
}
