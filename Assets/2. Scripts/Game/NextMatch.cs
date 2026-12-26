// 원정과 튜토리얼: 한 판·한 장이 끝나면 로비를 거치지 않고 다음으로 이어 간다.
public static class NextMatch
{
    public static string Race; // 장면이 다시 열리면 로비가 이 종족으로 바로 시작한다
    // 연속 대전의 판 사이 로딩 화면도 같다.
    public static bool Loading => Covering || Arena.HasNext && Arena.Played > 0 && GameManager.I != null && !GameManager.I.isGameStarted;
    public static bool Covering; // 넘어가는 동안: 로딩 그림만 보이고 다른 UI는 그리지 않는다

    public static bool Expedition => Modes.Active && Modes.Current == Modes.Kind.Expedition;
    public static bool Lesson => Practice.Active && Practice.Completed;
    public static bool HasLesson => Lesson && Practice.Current + 1 < Practice.All.Length;

    public static bool ToMap; // 로비가 열리면 원정 지도부터 보인다

    // 원정의 지금 판(졌으면 다시 도전)
    public static void Battle()
    {
        if (!Modes.StartExpedition()) return;
        Race = ((UnitRace)Modes.MyRace).ToString();
        Covering = true;
        GameManager.I.RestartGame();
    }

    public static void Map()
    {
        ToMap = true;
        Arena.Running = false;
        GameManager.I.RestartGame();
    }

    public static void Chapter()
    {
        if (!HasLesson) return;
        Race = GameManager.I.playerRace.ToString();
        Practice.Current++;
        Covering = true;
        GameManager.I.RestartGame();
    }

    // 다시 하기 단축키: 고를 것이 하나뿐일 때만 이어 간다.
    public static void Key()
    {
        if (Expedition) { if (!Modes.Running) return; if (GameManager.I.PlayerWon) Map(); else Battle(); }
        else if (Lesson) Chapter();
        else GameManager.I.RestartGame();
    }
}
