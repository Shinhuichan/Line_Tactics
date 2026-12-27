using UnityEngine;

// 내 최고 기록: 종족마다 가장 빠른 승리와 한 판 최다 처치. 직접 지휘한 보통 판만 센다. 게임 수치는 바꾸지 않는다.
public static class Records
{
    // 방금 끝난 판에서 새로 세운 기록. 결과 화면이 보여 준다.
    public static string Fresh = "";

    private static readonly string[] RACES = { "휴머닉", "데모닉", "엔젤릭" };

    private static string Time(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

    public static void Evaluate(bool won, UnitRace race, int seconds, int kills)
    {
        Fresh = "";
        StatsDatabase.Expire();
        int i = Mathf.Clamp((int)race, 0, 2);
        int fastest = PlayerPrefs.GetInt("lt.rec.fast." + i, 0), most = PlayerPrefs.GetInt("lt.rec.kill." + i, 0);
        if (won && seconds > 0 && (fastest == 0 || seconds < fastest))
        {
            PlayerPrefs.SetInt("lt.rec.fast." + i, seconds);
            if (fastest > 0) Fresh = $"신기록: {RACES[i]} 최단 승리 {Time(seconds)} (이전 {Time(fastest)})";
        }
        if (kills > most)
        {
            PlayerPrefs.SetInt("lt.rec.kill." + i, kills);
            if (most > 0 && Fresh.Length == 0) Fresh = $"신기록: {RACES[i]} 최다 처치 {kills} (이전 {most})";
        }
        PlayerPrefs.Save();
    }

    public static string Summary()
    {
        StatsDatabase.Expire();
        var text = "최단 승리 / 최다 처치";
        for (int i = 0; i < 3; i++)
        {
            int fastest = PlayerPrefs.GetInt("lt.rec.fast." + i, 0), most = PlayerPrefs.GetInt("lt.rec.kill." + i, 0);
            text += $"   {RACES[i]} {(fastest > 0 ? Time(fastest) : "-")} / {(most > 0 ? most.ToString() : "-")}";
        }
        return text;
    }
}
