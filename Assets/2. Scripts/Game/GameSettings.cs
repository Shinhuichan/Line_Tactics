// 환경설정 값. 화면과 저장은 Game/MenuUI.cs가 맡는다.
public static class GameSettings
{
    public static float Volume = 0.8f;
    public static bool Sound = true;
    public static float CameraSpeed = 1f;
    public static bool EdgeScroll = true;
    public static bool ScreenShake = true;
    public static bool ConfineCursor = true;

    public static bool MenuOpen;   // 백과사전이나 설정 창이 열려 있으면 게임 조작을 멈춘다.

    public static bool WindowOpen; // 업그레이드 창이 열려 있으면 위에 덮는 표시를 감춘다

    public static void Defaults()
    {
        Volume = 0.8f; CameraSpeed = 1f;
        Sound = EdgeScroll = ScreenShake = ConfineCursor = true;
    }
}
