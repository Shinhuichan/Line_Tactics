using UnityEngine;

// 팀 색. 색약 표시를 켜면 적을 빨강 대신 주황으로 칠하고, 모양(점선 고리, 속 빈 점)으로도 구분한다.
public static class TeamColors
{
    private const string KEY = "lt.colorblind";
    private static int cached = -1;

    public static bool ColorBlind
    {
        get { if (cached < 0) cached = PlayerPrefs.GetInt(KEY, 0); return cached == 1; }
        set { cached = value ? 1 : 0; PlayerPrefs.SetInt(KEY, cached); }
    }

    // 적에게 쓰는 색. normal은 평소의 빨강 계열이다.
    public static Color Enemy(Color normal) =>
        ColorBlind ? new Color(1f, 0.58f, 0.05f, normal.a) : normal;
}
