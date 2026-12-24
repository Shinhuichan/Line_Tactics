using UnityEngine;

// 온라인 2대2에서 BOT이 맡는 자리(1~3)의 설정. 방장이 대기실에서 고르고, 게임을 껐다 켜도 남는다.
// 혼자 하는 BOT 설정(Arena)과는 따로 둔다. 자리 번호는 Seats와 같다.
public static class NetBots
{
    public static readonly int[] Race = { -1, -1, -1, -1 }; // -1: 팀원 자리는 편 종족, 상대 대표 자리는 무작위
    public static readonly int[] Plan = { -1, -1, -1, -1 }; // -1 무작위
    public static readonly Difficulty.Level[] Level = { Difficulty.Level.Normal, Difficulty.Level.Normal, Difficulty.Level.Normal, Difficulty.Level.Normal };

    private static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        for (int s = 1; s < Seats.COUNT; s++)
        {
            Race[s] = Mathf.Clamp(PlayerPrefs.GetInt("lt.net.botrace" + s, -1), -1, 2);
            Plan[s] = Mathf.Clamp(PlayerPrefs.GetInt("lt.net.botplan" + s, -1), -1, 9);
            Level[s] = (Difficulty.Level)Mathf.Clamp(PlayerPrefs.GetInt("lt.net.botlevel" + s, 1), 0, 2);
        }
    }

    public static void Save()
    {
        for (int s = 1; s < Seats.COUNT; s++)
        {
            PlayerPrefs.SetInt("lt.net.botrace" + s, Race[s]);
            PlayerPrefs.SetInt("lt.net.botplan" + s, Plan[s]);
            PlayerPrefs.SetInt("lt.net.botlevel" + s, (int)Level[s]);
        }
        PlayerPrefs.Save();
    }

    public static string RaceName(int seat) => Race[seat] == 0 ? "휴머닉" : Race[seat] == 1 ? "데모닉" : Race[seat] == 2 ? "엔젤릭" : Seats.IsMate(seat) ? "편 종족" : "무작위 종족";

    // 대기실의 자리 칸에 적는 말. 전략 이름은 종족을 정했을 때만 알 수 있다.
    public static string Summary(int seat)
    {
        string plan = "무작위 전략";
        if (Plan[seat] >= 0)
        {
            if (Race[seat] < 0) plan = $"전략 {Plan[seat] + 1}번";
            else { var plans = StrategyBook.Of((UnitRace)Race[seat]); plan = plans[Plan[seat] % plans.Length].name; }
        }
        return $"{Difficulty.Name(Level[seat])} · {RaceName(seat)} · {plan}";
    }
}
