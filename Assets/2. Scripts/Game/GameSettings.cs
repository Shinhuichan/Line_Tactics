// 환경설정 값. 화면과 저장은 Game/MenuUI.cs가 맡는다.
public static class GameSettings
{
    public static float Volume = 0.8f;
    public static bool Sound = true;
    public static float Music = 0.6f; // 배경음악 크기, 0이면 끔
    public static float Combat = 1f;    // 전투음 크기 (효과음 크기에 곱한다)
    public static bool Ambience = true; // 조용할 때의 바람과 새소리
    public static bool Muted;         // M 키: 효과음과 음악 모두
    public static float CameraSpeed = 1f;
    public static bool EdgeScroll = true;
    public static bool ScreenShake = true;
    public static bool ConfineCursor = true;

    public static bool HurtBarsOnly; // F4: 다친 유닛만 체력 막대를 보인다

    public static void SetHurtBars(bool value)
    {
        HurtBarsOnly = value;
        UnityEngine.PlayerPrefs.SetInt("lt.bars", value ? 1 : 0);
    }

    public static bool MenuOpen;   // 백과사전이나 설정 창이 열려 있으면 게임 조작을 멈춘다.

    public static bool WindowOpen; // 업그레이드 창이 열려 있으면 위에 덮는 표시를 감춘다

    public static void Defaults()
    {
        Volume = 0.8f; CameraSpeed = 1f; Music = 0.6f; Combat = 1f; Ambience = true;
        Sound = EdgeScroll = ScreenShake = ConfineCursor = true;
    }
}
