using UnityEngine;

// 관전 승자 예상: 첫 1분 안에 한쪽을 고르면 적중 기록이 남는다. 보는 재미만 더하고 경기에는 손대지 않는다.
public static class Forecast
{
    public const float WINDOW = 60f;  // 고를 수 있는 시간(경기 시간)
    public const float LINGER = 40f;  // 그 뒤 고른 것을 더 보여 주는 시간

    public static int Pick { get; private set; } = -1; // 0 내 편, 1 적
    public static string Fresh { get; private set; } = "";

    public static int Hits => PlayerPrefs.GetInt("lt.forecast.hits", 0);
    public static int Tries => PlayerPrefs.GetInt("lt.forecast.tries", 0);

    public static void Reset() { Pick = -1; Fresh = ""; }

    public static bool CanPick(float seconds) => Pick < 0 && seconds <= WINDOW;

    public static bool Choose(int team, float seconds)
    {
        if (!CanPick(seconds)) return false;
        Pick = team == 1 ? 1 : 0;
        return true;
    }

    public static void Settle(bool playerWon)
    {
        if (Pick < 0) return;
        bool right = Pick == (playerWon ? 0 : 1);
        PlayerPrefs.SetInt("lt.forecast.tries", Tries + 1);
        int run = right ? PlayerPrefs.GetInt("lt.forecast.run", 0) + 1 : 0;
        PlayerPrefs.SetInt("lt.forecast.run", run);
        if (right)
        {
            PlayerPrefs.SetInt("lt.forecast.hits", Hits + 1);
            Signals.Raise(Signals.Kind.Guessed, Vector3.zero);
        }
        PlayerPrefs.Save();
        Fresh = $"승자 예상 {(right ? run > 1 ? run + "번 연속 적중" : "적중" : "빗나감")}: 지금까지 {Tries}번 중 {Hits}번 맞혔습니다";
        Pick = -1;
    }
}
