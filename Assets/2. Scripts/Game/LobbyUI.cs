using TMPro;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 로비: 첫 화면(게임 시작, 전적표, 기록실, 백과사전, 환경설정) → 대전 방식 → 방식별 설정.
public class LobbyUI : MonoBehaviour
{
    public enum Screens { Home, Mode, Solo, Watch, Challenges, Courses, Daily, Expedition, Versus, Protect, Wardrobe, Profile, Lab }
    public static Screens Current = Screens.Home;
    // 로비 그림은 로비(첫 화면, 방식 고르기)와 판 사이 로딩에서만 배경으로 깐다.
    // 판 사이(연속 대전)에는 DrawBetween 이 그림을 직접 깔므로 LTWorld 의 로비 그림은 끈다. 둘 다 켜면 겹쳐 보인다.
    public static bool Backdrop => !(Arena.HasNext && Arena.Played > 0) && (Current == Screens.Home || Current == Screens.Mode);

    private Canvas canvas;
    private RectTransform root;
    private GameObject picture; // 첫 화면과 방식 화면에 까는 로비 그림
    private string shown = "";
    private int waited;
    private static int edits; // 설정을 바꾸면 눌린 버튼이 남지 않도록 다시 그린다(Enter가 두 번 먹는 것을 막는다)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Current = Screens.Home;
        LaneMap.Team = false;
        NextMatch.Race = null;
        NextMatch.Covering = false;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[Lobby]", typeof(LobbyUI));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    public static void Go(Screens screen)
    {
        ModeGuide.Close();
        Current = screen;
        if (LaneMap.Team) ToggleMap(); // 화면을 옮기면 1대1로 돌아간다. 2대2는 직접 플레이와 관전 화면에서 켠다.
        Challenge.Current = -1; // 도전 과제와 연습은 목록에서 고른 직후에만 걸린다.
        Practice.Current = -1;
        Modes.Current = Modes.Kind.None;
        if (screen != Screens.Versus) CloseRoom();
        if (screen == Screens.Daily || screen == Screens.Expedition || screen == Screens.Protect) { Arena.Enabled = false; Arena.Running = false; }
        if (screen == Screens.Expedition) Modes.SettleAbandoned();
        if (screen == Screens.Solo) { Arena.Enabled = false; Arena.Running = false; }
        if (screen == Screens.Watch) Arena.Enabled = true;
    }

    // 맵은 장면이 열릴 때 만들어지므로 바꾸면 장면을 다시 연다.
    internal static void ToggleMap()
    {
        LaneMap.Team = !LaneMap.Team;
        edits++;
        if (GameManager.I != null) GameManager.I.RestartGame();
    }

    // Esc: 한 단계 앞 화면으로. 첫 화면이면 false.
    public static bool Back()
    {
        if (Current == Screens.Home) return false;
        Go(Current == Screens.Mode || Current == Screens.Challenges || Current == Screens.Wardrobe || Current == Screens.Profile ? Screens.Home : Screens.Mode);
        return true;
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || Ltk.Font == null) return;
        if (canvas == null) canvas = Ltk.Canvas(transform, "LtkLobby", 390);
        // 연속 대전의 다음 판은 로비를 거치지 않는다. 판 사이에는 종족 선택 UI를 빼고 안내만 띄운다.
        bool between = Arena.HasNext && Arena.Played > 0;
        if (NextMatch.Covering) Cover();
        canvas.sortingOrder = between ? 30000 : 390; // 판 사이의 로딩 화면은 다른 모든 UI 위에
        canvas.gameObject.SetActive(!game.isGameStarted);
        if (guide != null) guide.gameObject.SetActive(!game.isGameStarted && !GameSettings.MenuOpen);
        if (game.isGameStarted || Current != Screens.Versus) LeaveList();
        if (game.isGameStarted) { ModeGuide.Close(); return; }
        if (NextMatch.ToMap) { NextMatch.ToMap = false; Go(Screens.Expedition); edits++; }
        // 이어하기: 장면의 다른 것들이 자리를 잡은 다음 틀에 바로 시작한다.
        if (NextMatch.Race != null)
        {
            if (++waited < 2) return;
            var next = NextMatch.Race;
            NextMatch.Race = null;
            uncoverAt = Time.unscaledTime + 0.6f; // 전장의 UI가 자리를 잡은 뒤에 걷는다
            var cards = FindFirstObjectByType<RaceSelectionUI>();
            if (cards != null) cards.OnClickRace(next);
            else game.SelectRaceAndStart(next);
            return;
        }
        if (between)
        {
            if (shown != "between") { shown = "between"; DrawBetween(); }
            return;
        }
        if (Current == Screens.Versus) TickRoom();
        if (!GameSettings.MenuOpen && !ModeGuide.Open && Current == Screens.Mode)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) Go(Screens.Watch);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Go(Screens.Solo);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Go(Screens.Courses);
            if (Input.GetKeyDown(KeyCode.Alpha4)) Go(Screens.Versus);
            if (Input.GetKeyDown(KeyCode.Alpha5)) Go(Screens.Daily);
            if (Input.GetKeyDown(KeyCode.Alpha6)) Go(Screens.Expedition);
            if (Input.GetKeyDown(KeyCode.Alpha7)) Go(Screens.Protect);
            if (Input.GetKeyDown(KeyCode.Alpha8)) Go(Screens.Lab);
        }
        if (!GameSettings.MenuOpen && !ModeGuide.Open && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            if (Current == Screens.Home) { Go(Screens.Mode); return; }
            if (Current == Screens.Watch) { StartWatch(); return; }
            if (Current == Screens.Solo) { StartSolo(); return; }
        }
        string key = Current + "|" + Challenge.Current + "|" + Practice.Current + "|" + edits + "|" + Achievements.Count + "|" + WardrobeUI.Stamp + "|" + ProfileUI.Stamp + "|" + LabUI.Stamp + "|" + RoomKey() + "|" + (Current == Screens.Watch ? Summary() : Current == Screens.Solo ? SoloSummary() : "");
        if (key != shown) { shown = key; Draw(); Guide(); }
    }

    private Canvas guide;

    // 처음 켰을 때와 모드 화면에 처음 들어갈 때 설명을 들을지 묻는다. 설정 창보다 위에 둔다.
    private void Guide()
    {
        if (guide == null) guide = Ltk.Canvas(transform, "LtkGuide", 500);
        if (Current == Screens.Home) { ModeGuide.Welcome(guide.transform, () => { Go(Screens.Courses); }); return; }
        int mode = ModeGuide.Index(Current == Screens.Expedition ? "expedition" : Current == Screens.Daily ? "daily" : Current == Screens.Protect ? "protect" :
                                   Current == Screens.Challenges ? "challenge" : Current == Screens.Watch ? "watch" : Current == Screens.Versus ? "versus" : "");
        if (mode < 0) return;
        Size(Ltk.Button(root, 30f, 30f, 190f, 58f, "모드 설명", Ltk.Gold, Ltk.Ink, () => ModeGuide.Ask(guide.transform, mode), 24f), 26f);
        ModeGuide.Offer(guide.transform, mode);
    }

    // 이어하기 로딩: 모든 UI 위에 그림과 한 줄만 덮는다. 누르기도 막는다.
    private Canvas cover;
    private float uncoverAt;

    private void Cover()
    {
        if (cover == null)
        {
            cover = Ltk.Canvas(transform, "LtkCover", 30000);
            var back = Ltk.Box(cover.transform, 0f, 0f, 0f, 0f, Ltk.Ink).rectTransform;
            back.anchorMin = Vector2.zero;
            back.anchorMax = Vector2.one;
            back.offsetMin = back.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            LobbyArt.Make(cover.transform, false);
            var panel = Ltk.Box(cover.transform, 0f, 0f, 620f, 120f, Ltk.Paper);
            Ltk.Text(panel.transform, 0f, 20f, 620f, 80f, Practice.Active ? "다음 장 준비 중" : "다음 판 준비 중", 44f, Ltk.Ink, TextAlignmentOptions.Center);
            var place = panel.rectTransform;
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
            place.anchoredPosition = Vector2.zero;
        }
        if (NextMatch.Race == null && Time.unscaledTime >= uncoverAt)
        {
            NextMatch.Covering = false;
            Destroy(cover.gameObject);
        }
    }

    private void DrawBetween()
    {
        Clear();
        var cards = FindFirstObjectByType<RaceSelectionUI>();
        if (cards != null) cards.HideChoices();
        Canvas.ForceUpdateCanvases(); // 화면 배율을 먼저 잡고 그림을 놓는다
        picture = LobbyArt.Make(canvas.transform, false); // 판 사이의 그림도 잘리지 않게
        var panel = Column(660f, 380f, 600f, 240f);
        Ltk.Text(panel, 20f, 30f, 560f, 60f, "다음 경기 준비 중", 40f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 20f, 110f, 560f, 40f, $"{Arena.Played + 1} / {Arena.Games}판", 30f, Ltk.Purple, TextAlignmentOptions.Center);
        Ltk.Text(panel, 20f, 160f, 560f, 40f, $"{Sides.Color(0)} {Arena.MyWins}승 · {Sides.Color(1)} {Arena.EnemyWins}승", 26f, Ltk.Ink, TextAlignmentOptions.Center);
    }

    private void Clear()
    {
        if (root != null) Destroy(root.gameObject);
        if (picture != null) Destroy(picture);
        root = Ltk.Area(canvas.transform, 0f, 0f, 0f, 0f);
        // 1920x1080 배치를 화면 가운데에 둔다. 가로로 긴 휴대폰에서 왼쪽으로 쏠리지 않는다.
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = UILayout.Reference;
    }

    private static string RaceName(int race) => race == 0 ? "휴머닉" : race == 1 ? "데모닉" : race == 2 ? "엔젤릭" : "무작위";

    private static string Summary() => LaneMap.Team
        ? $"{Sides.Color(0)} {RaceName(Arena.MyRace)} ({Difficulty.Name(Arena.Levels[0])}) + {RaceName(Arena.MateRace[0])} ({Difficulty.Name(Arena.MateLevels[0])})\n{Sides.Color(1)} {RaceName(Arena.EnemyRace)} ({Difficulty.Name(Arena.Levels[1])}) + {RaceName(Arena.MateRace[1])} ({Difficulty.Name(Arena.MateLevels[1])})\n{Arena.Games}판 · {Arena.Speed}배속"
        : $"{Sides.Color(0)} {RaceName(Arena.MyRace)} ({Difficulty.Name(Arena.Levels[0])})\n{Sides.Color(1)} {RaceName(Arena.EnemyRace)} ({Difficulty.Name(Arena.Levels[1])})\n{Arena.Games}판 · {Arena.Speed}배속";

    private static string SoloSummary() => Practice.Active ? "튜토리얼: 적은 먼저 공격하지 않습니다" : Challenge.EnemyRace >= 0 ? $"난이도 {Difficulty.Name(Difficulty.Of(1))} · {Challenge.Stage + 1}/3 상대 {Challenge.StageName}" : $"난이도 {Difficulty.Name(Difficulty.Of(1))} · 상대 {RaceName(Arena.DirectEnemy)}";

    private void Draw()
    {
        Clear();

        // 첫 화면은 로비 그림을 그대로 보이고, 방식 고르기와 설정 화면에는 흐린 전장 그림을 깐다.
        bool art = Current == Screens.Home && LayPicture();
        bool laid = Current == Screens.Home ? art : Current == Screens.Watch || Current == Screens.Solo ? LayBackdrop("LTArt/Stage/backdrop") : LayBackdrop("LTArt/World/menu_bg");
        if (!laid)
        {
            var back = Ltk.Box(root, 0f, 0f, 0f, 0f, new Color(0.11f, 0.13f, 0.15f, 1f), false).rectTransform;
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(0.5f, 0.5f);
            back.anchoredPosition = Vector2.zero;
            back.sizeDelta = new Vector2(4000f, 3000f); // 어떤 화면 비율에서도 다 덮는다
        }

        if (Current == Screens.Watch || Current == Screens.Solo) { VsStage.Make(root); return; } // 오른쪽 설정 창은 ArenaUI가 그린다

        if (Current == Screens.Challenges) { DrawChallenges(); return; }
        if (Current == Screens.Courses) { DrawCourses(); return; }
        if (Current == Screens.Daily) { DrawDaily(); return; }
        if (Current == Screens.Expedition) { DrawExpedition(); return; }
        if (Current == Screens.Versus) { DrawVersus(); return; }
        if (Current == Screens.Protect) { DrawProtect(); return; }
        if (Current == Screens.Wardrobe) { WardrobeUI.Draw((RectTransform)Column(160f, 140f, 1600f, 790f), () => Back()); return; }

        if (Current == Screens.Lab) { LabUI.Draw((RectTransform)Column(40f, 30f, 1840f, 1020f), () => Back()); return; }
        if (Current == Screens.Profile) { ProfileUI.Draw((RectTransform)Column(160f, 140f, 1600f, 790f), () => Back()); return; }
        if (Current == Screens.Home) { DrawHome(art); return; }
        DrawModes();
    }

    // 승인된 시안: 로비 그림을 90 올려 보이고, 아래 띠 160에 단추를 한 줄로 둔다. 제목은 그림에 있다.
    private void DrawHome(bool art)
    {
        if (!art) Ltk.Text(root, 560f, 150f, 800f, 80f, "LINE TACTICS", 56f, Ltk.Cream, TextAlignmentOptions.Center);
        // 가로로 긴 화면에서도 띠가 끝까지 닿게 넓게 깐다.
        Ltk.Box(root, -1040f, 916f, 4000f, 4f, Ltk.Ink, false);
        Ltk.Box(root, -1040f, 920f, 4000f, 900f, Ltk.Paper, false);
        Dock(40f, "도전 과제", () => Go(Screens.Challenges));
        if (Challenge.Cleared == Challenge.All.Length) ModeStage.Art(root, 200f, 900f, 96f, 96f, "Icons/Stamp_Win"); // 모두 깬 장식
        Dock(260f, "전략 전적표", () => ArenaUI.OpenRecords());
        Dock(480f, "기록실", () => ArenaUI.OpenArchive());
        Size(Ltk.Button(root, 730f, 940f, 460f, 120f, "게임 시작", Ltk.Gold, Ltk.Ink, () => Go(Screens.Mode), 48f), 56f);
        Dock(1235f, "옷장", () => Go(Screens.Wardrobe));
        var me = Ltk.Button(root, 30f, 30f, 140f, 176f, "", Ltk.Card, Ltk.Ink, () => Go(Screens.Profile)).transform;
        ProfileUI.Picture(me, 10f, 10f, 120f, Profile.Current);
        Ltk.Text(me, 0f, 132f, 140f, 36f, "프로필", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        Dock(1455f, "백과사전", MenuUI.ToggleCodex);
        Dock(1675f, "환경설정", MenuUI.ToggleSettings);
        if (RecordUpload.Enabled) // 기록이 전송된다는 것을 알린다
        {
            var notice = Ltk.Box(root, 1440f, 30f, 450f, 76f, Ltk.Paper).transform;
            Ltk.Text(notice, 10f, 6f, 430f, 64f, "플레이 기록은 게임 개선을 위해\n만든 사람에게 자동 전송됩니다.", 22f, Ltk.Ink, TextAlignmentOptions.Center);
        }
    }

    private void Dock(float x, string name, UnityEngine.Events.UnityAction click) =>
        Size(Ltk.Button(root, x, 958f, 205f, 84f, name, Ltk.Card, Ltk.Ink, click, 30f), 30f);

    // Ltk.Text는 글씨를 세 크기로 맞춘다. 시안의 큰 단추 글씨는 따로 키운다.
    private static void Size(Button button, float size)
    {
        var text = button.GetComponentInChildren<TextMeshProUGUI>();
        text.fontSize = text.fontSizeMax = size;
    }

    // 한 창에 방식 일곱 가지를 두 줄씩 놓고, 최종 보상 광고는 오른쪽에 세운다.
    private void DrawModes()
    {
        var panel = Column(100f, 110f, 1720f, 860f);
        Ltk.Text(panel, 30f, 30f, 1660f, 60f, "방식 선택", 40f, Ltk.Ink, TextAlignmentOptions.Center);
        Mode(panel, 0, "BOT 대 BOT", Ltk.Card, () => Go(Screens.Watch));
        Mode(panel, 1, "플레이어 대 BOT", Ltk.Gold, () => Go(Screens.Solo));
        Mode(panel, 2, "튜토리얼", Ltk.Card, () => Go(Screens.Courses));
        Mode(panel, 3, "함께 하기", Ltk.Card, () => Go(Screens.Versus));
        Mode(panel, 4, "오늘의 전장", Ltk.Card, () => Go(Screens.Daily));
        Mode(panel, 5, Modes.Running ? $"원정 이어하기 {Modes.Step + 1}/{Modes.STAGES}" : "원정", Ltk.Card, () => Go(Screens.Expedition));
        Mode(panel, 6, "나를 지켜라!", Ltk.Card, () => Go(Screens.Protect));
        Mode(panel, 7, "유닛 실험실", Ltk.Card, () => Go(Screens.Lab));
        RewardAd.Make(panel, 1140f, 100f, 530f, 232f, RewardAd.Kind.Christmas, "원정", "한 종족으로 원정 완료", ChristmasProgress(), ChristmasCount() == 3);
        RewardAd.Make(panel, 1140f, 344f, 530f, 232f, RewardAd.Kind.NewYear, "나를 지켜라!", "20분의 마지막 공세 막아내기", NewYearProgress(), NewYearCount() == 3);
        RewardAd.Make(panel, 1140f, 588f, 530f, 232f, RewardAd.Kind.Summer, "업적", "모든 업적 달성하기", $"달성한 업적 {Achievements.Count}/{Achievements.All.Length}", Achievements.SummerEarned);
        Size(Ltk.Button(panel, 40f, 756f, 205f, 72f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 30f), 30f);
    }

    // 흐린 배경이라 비율을 지키며 화면을 덮고 넘치는 쪽은 잘라도 된다.
    private bool LayBackdrop(string path)
    {
        var texture = Resources.Load<Texture2D>(path);
        if (texture == null) return false;
        var image = new GameObject("MenuBackdrop", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(canvas.transform, false);
        image.transform.SetAsFirstSibling();
        image.texture = texture;
        if (path == "LTArt/Stage/backdrop") { VsStage.Fit(image); picture = image.gameObject; return true; }
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)texture.width / texture.height;
        picture = image.gameObject;
        return true;
    }

    private bool LayPicture()
    {
        picture = LobbyArt.Make(canvas.transform, Current == Screens.Home);
        return picture != null;
    }

    private static int ChristmasCount() => (Modes.Cleared(0) ? 1 : 0) + (Modes.Cleared(1) ? 1 : 0) + (Modes.Cleared(2) ? 1 : 0);
    private static int NewYearCount() => (Protect.SkinEarned(0) ? 1 : 0) + (Protect.SkinEarned(1) ? 1 : 0) + (Protect.SkinEarned(2) ? 1 : 0);
    private static string ChristmasProgress() => $"획득한 종족 {ChristmasCount()}/3" + (Modes.Running ? $" · 진행 중 {Modes.Step + 1}/{Modes.STAGES}전" : "");
    private static string NewYearProgress()
    {
        int best = Mathf.Max(Protect.Best(0), Protect.Best(1), Protect.Best(2));
        return $"획득한 종족 {NewYearCount()}/3 · 최고 {best / 60}:{best % 60:00} / 20:00";
    }

    private void DrawProtect()
    {
        var panel = Column(160f, 150f, 1060f, 700f);
        Ltk.Text(panel, 30f, 24f, 1000f, 56f, "나를 지켜라!", 44f, Ltk.Ink, TextAlignmentOptions.Center);
        string[] rules =
        {
            "본진이 없습니다. 병력과 일꾼은 맵 밖의 길에서 걸어옵니다.",
            "낮과 밤이 바뀔 때마다 호위가 채워집니다. 거점을 다 잃어도 끝나지 않습니다.",
            "군주는 5분마다 거점 자리를 옮기며, 조종할 수 없습니다.",
            "겁이 많아 밀리면 달아나고, 심심하면 밖을 돌아다닙니다.",
            "적은 세 종족이 섞여 다섯 길목에서 옵니다. 20분에 오는 적 군주를 쓰러뜨리면 승리!",
        };
        for (int i = 0; i < rules.Length; i++)
            Ltk.Text(panel, 50f, 100f + i * 44f, 960f, 40f, rules[i], 24f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 30f, 340f, 1000f, 34f, "종족을 누르면 시작합니다", 24f, Ltk.Purple, TextAlignmentOptions.Center);
        for (int i = 0; i < 3; i++)
        {
            int race = i, best = Protect.Best(i);
            var card = Ltk.Button(panel, 50f + i * 330f, 382f, 300f, 208f, "", Protect.SkinEarned(i) ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                                  () => { Modes.StartProtect(race); StartMode(); }).transform;
            var lord = (UnitRace)i;
            Ltk.Text(card, 10f, 6f, 280f, 40f, $"{Modes.RaceName(i)} {Protect.MonarchName(lord)}", 30f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(card, 10f, 48f, 280f, 28f, $"{Protect.Trait(lord)} · {Protect.SkillName(lord)}", 21f, Ltk.Purple, TextAlignmentOptions.Center);
            var about = Ltk.Text(card, 14f, 78f, 272f, 88f, Protect.SkillText(lord), 18f, Ltk.Ink, TextAlignmentOptions.Center);
            about.textWrappingMode = TextWrappingModes.Normal;
            Ltk.Text(card, 10f, 170f, 280f, 30f, best == 0 ? "기록 없음" : $"최고 {best / 60}:{best % 60:00} {(Protect.SkinEarned(i) ? "금" : Protect.Mark(best))}", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        Ltk.Button(panel, 380f, 610f, 300f, 64f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
        RewardAd.Make(root, 1260f, 150f, 560f, 700f, RewardAd.Kind.NewYear, "나를 지켜라!", "20분의 마지막 공세 막아내기", NewYearProgress(), NewYearCount() == 3);
    }

    private void DrawDaily()
    {
        var day = Modes.Of(Modes.Today);
        var panel = Column(510f, 130f, 900f, 780f);
        Ltk.Text(panel, 30f, 24f, 840f, 56f, "오늘의 전장", 44f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 30f, 90f, 840f, 34f, $"{day.seed / 10000}년 {day.seed / 100 % 100}월 {day.seed % 100}일 · 난이도 {Difficulty.Name(Difficulty.Level.Normal)}", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 30f, 160f, 840f, 40f, $"내 종족 {Modes.RaceName(day.mine)}   ·   상대 {Modes.RaceName(day.enemy)}", 32f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 60f, 230f, 780f, 80f, Modes.RuleText(day.rule), 28f, Ltk.Purple, TextAlignmentOptions.Center);
        int best = Modes.Best(day.seed);
        Ltk.Text(panel, 30f, 340f, 840f, 34f, best > 0 ? $"오늘의 가장 빠른 승리 {best / 60}:{best % 60:00}" : "오늘은 아직 이기지 못했습니다", 26f, Ltk.Ink, TextAlignmentOptions.Center);
        // 지난 7일의 기록
        var now = System.DateTime.Now;
        int streak = Modes.Streak(now);
        Ltk.Text(panel, 30f, 392f, 840f, 34f, streak > 0 ? $"연속 {streak}일 승리" : "지난 7일", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = 0; i < 7; i++)
        {
            var date = now.AddDays(i - 6);
            int time = Modes.Best(Modes.Seed(date));
            var cell = Ltk.Box(panel, 30f + i * 121f, 434f, 114f, 80f, time > 0 ? Ltk.Gold : Ltk.Card).transform;
            Ltk.Text(cell, 4f, 8f, 106f, 30f, $"{date.Month}/{date.Day}", 22f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(cell, 4f, 42f, 106f, 30f, time > 0 ? $"{time / 60}:{time % 60:00}" : "-", 22f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        Ltk.Button(panel, 200f, 560f, 500f, 90f, "도전 시작", Ltk.Gold, Ltk.Ink, () => { Modes.StartDaily(); StartMode(); }, 34f);
        Ltk.Button(panel, 300f, 680f, 300f, 64f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
    }

    private void DrawExpedition()
    {
        RewardAd.Make(root, 1600f, 130f, 300f, 340f, RewardAd.Kind.Christmas, "원정", "원정 완료", $"획득 {ChristmasCount()}/3", ChristmasCount() == 3);
        Modes.SettleAbandoned(); // 도중에 로비로 나온 판
        var panel = Column(410f, 110f, 1100f, 820f);
        Ltk.Text(panel, 30f, 20f, 1040f, 56f, "원정", 44f, Ltk.Ink, TextAlignmentOptions.Center);
        if (!Modes.Running)
        {
            Ltk.Text(panel, 30f, 100f, 1040f, 34f, "종족을 골라 여섯 판을 갑니다. 갈림길을 고르고 전리품을 모으세요. 재도전은 한 번입니다.", 22f, Ltk.Ink, TextAlignmentOptions.Center);
            for (int i = 0; i < 3; i++)
            {
                int race = i;
                Ltk.Button(panel, 70f + i * 330f, 200f, 300f, 140f, Modes.RaceName(i) + (Modes.Cleared(i) ? "\n<size=70%>원정 완료</size>" : "\n<size=70%>새 원정</size>"),
                           Modes.Cleared(i) ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { Modes.NewExpedition(race); edits++; }, 34f);
            }
            Ltk.Button(panel, 400f, 730f, 300f, 64f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
            return;
        }
        int step = Modes.Step;
        Ltk.Text(panel, 30f, 78f, 1040f, 34f, $"{Modes.RaceName(Modes.Race)} · 남은 재도전 {Modes.Retries}번 · 왕성 상처 {Mathf.RoundToInt(Expedition.Wound * 100f)}%", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        if (Expedition.Picks > 0) { DrawLoot(panel); return; }
        if (Expedition.Offered >= 0) { DrawEvent(panel); return; }
        DrawCampaignMap(panel, step);
        DrawCarried(panel);
        int ways = Expedition.Ways(step);
        for (int i = 0; i < ways; i++)
        {
            int pick = i;
            var node = Expedition.At(step, i);
            bool chosen = Expedition.Pick == i;
            float width = ways == 1 ? 700f : 505f, x = ways == 1 ? 200f : 40f + i * 515f;
            var card = Ltk.Button(panel, x, 514f, width, 150f, "", chosen ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { Expedition.Choose(pick); edits++; }).transform;
            string road = ways == 1 ? "" : node.hard ? "험한 길 · " : "평탄한 길 · ";
            Ltk.Text(card, 10f, 8f, width - 20f, 34f, $"{(chosen ? "▶ " : "")}{road}{Expedition.FieldNames[(int)node.field]}", 24f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(card, 10f, 46f, width - 20f, 30f, $"{node.General} ({Expedition.TraitNames[(int)node.trait]})", 20f, Ltk.Purple, TextAlignmentOptions.Center);
            Ltk.Text(card, 10f, 78f, width - 20f, 30f, Expedition.Goals[(int)node.field], 20f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(card, 10f, 112f, width - 20f, 30f, node.hard ? "페널티 1개를 안고, 전리품 2개" : "전리품 1개", 20f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        if (Expedition.Event >= 0)
            Ltk.Text(panel, 30f, 668f, 1040f, 30f, "이번 판 사건: " + Expedition.Events[Expedition.Event].name, 22f, Ltk.Red, TextAlignmentOptions.Center);
        Ltk.Button(panel, 300f, 700f, 500f, 56f, $"{step + 1}전 시작", Ltk.Gold, Ltk.Ink, () => { if (Modes.StartExpedition()) StartMode(); else edits++; }, 32f);
        Ltk.Button(panel, 200f, 764f, 300f, 46f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 24f);
        Ltk.Button(panel, 600f, 764f, 300f, 46f, "새 원정 (종족 바꾸기)", Ltk.Shade, Ltk.Ink, () => { PlayerPrefs.SetInt("lt.exp.race", -1); PlayerPrefs.Save(); edits++; }, 20f);
    }

    // 지닌 전리품과 페널티. 지도 아래 두 줄
    private void DrawCarried(Transform panel)
    {
        var loot = Expedition.Loot;
        var pen = Expedition.Penalty;
        string mine = loot.Count == 0 ? "없음" : string.Join(", ", loot.ConvertAll(i => Expedition.Loots[i].name));
        string bad = pen.Count == 0 ? "없음" : string.Join(", ", pen.ConvertAll(i => $"{Expedition.Penalties[i].name}({Expedition.Penalties[i].text})"));
        Ltk.Text(panel, 30f, 450f, 1040f, 30f, "전리품: " + mine, 20f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 30f, 480f, 1040f, 30f, "페널티: " + bad, 20f, pen.Count == 0 ? Ltk.Ink : Ltk.Red, TextAlignmentOptions.Center);
    }

    private void DrawLoot(Transform panel)
    {
        Ltk.Text(panel, 30f, 150f, 1040f, 44f, $"전리품을 고르세요 (남은 선택 {Expedition.Picks}번)", 34f, Ltk.Ink, TextAlignmentOptions.Center);
        var offer = Expedition.Offer;
        for (int i = 0; i < offer.Count; i++)
        {
            int loot = offer[i];
            var card = Ltk.Button(panel, 40f + i * 345f, 240f, 330f, 250f, "", Ltk.Card, Ltk.Ink, () => { Expedition.Take(loot); edits++; }).transform;
            Ltk.Text(card, 10f, 30f, 310f, 44f, Expedition.Loots[loot].name, 32f, Ltk.Ink, TextAlignmentOptions.Center);
            var about = Ltk.Text(card, 16f, 100f, 298f, 120f, Expedition.Loots[loot].text, 24f, Ltk.Purple, TextAlignmentOptions.Center);
            about.textWrappingMode = TextWrappingModes.Normal;
        }
        DrawCarried(panel);
        Ltk.Button(panel, 400f, 736f, 300f, 60f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
    }

    private void DrawEvent(Transform panel)
    {
        var happening = Expedition.Events[Expedition.Offered];
        Ltk.Text(panel, 30f, 150f, 1040f, 44f, "사건: " + happening.name, 36f, Ltk.Red, TextAlignmentOptions.Center);
        var about = Ltk.Text(panel, 80f, 230f, 940f, 170f, happening.text, 26f, Ltk.Ink, TextAlignmentOptions.Center);
        about.textWrappingMode = TextWrappingModes.Normal;
        DrawCarried(panel);
        Ltk.Button(panel, 90f, 560f, 440f, 90f, "받아들인다", Ltk.Gold, Ltk.Ink, () => { Expedition.Answer(true); edits++; }, 32f);
        Ltk.Button(panel, 570f, 560f, 440f, 90f, "지나친다", Ltk.Card, Ltk.Ink, () => { Expedition.Answer(false); edits++; }, 32f);
        Ltk.Button(panel, 400f, 736f, 300f, 60f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
    }

    // 원정 지도: 여섯 지점을 길 따라 걸어간다. 지난 곳에는 승리 도장, 지금 갈 곳에는 내 군주가 서 있다.
    private void DrawCampaignMap(Transform panel, int step)
    {
        var map = Ltk.Box(panel, 30f, 116f, 1040f, 328f, new Color32(214, 196, 150, 255)).transform;
        var art = Resources.Load<Texture2D>("LTArt/Expedition/map"); // 그림이 있으면 바탕으로 쓴다
        if (art != null)
        {
            var image = Ltk.Area(map, 6f, 6f, 1028f, 316f).gameObject.AddComponent<RawImage>();
            image.texture = art;
            image.raycastTarget = false;
        }
        else Ltk.Box(map, 6f, 6f, 1028f, 316f, new Color32(236, 222, 180, 255));
        var spots = new[] { new Vector2(95f, 200f), new Vector2(260f, 150f), new Vector2(425f, 205f),
                            new Vector2(590f, 150f), new Vector2(755f, 205f), new Vector2(935f, 155f) };
        for (int i = 0; i + 1 < spots.Length; i++) // 점선 길
            for (int k = 1; k < 8; k++)
            {
                var p = Vector2.Lerp(spots[i], spots[i + 1], k / 8f);
                Ltk.Box(map, p.x - 6f, p.y - 6f, 12f, 12f, i < step ? Ltk.Red : new Color32(150, 128, 92, 255));
            }
        for (int i = 0; i < Modes.STAGES; i++)
        {
            var at = spots[i];
            bool final = i == Modes.STAGES - 1;
            float size = final ? 96f : 76f;
            Color fill = i == step ? Ltk.Gold : i < step ? Ltk.Shade : final ? Ltk.Purple : Ltk.Card;
            Ltk.Box(map, at.x - size / 2f - 5f, at.y - size / 2f - 5f, size + 10f, size + 10f, Ltk.Ink);
            var node = Ltk.Box(map, at.x - size / 2f, at.y - size / 2f, size, size, fill).transform;
            ProfileUI.Picture(node, 8f, 8f, size - 16f, Profile.Lord((UnitRace)Modes.StepEnemy(i)));
            if (i < step && !ModeStage.Art(map, at.x - 36f, at.y - 36f, 72f, 72f, "Icons/Stamp_Win"))
            {
                var stamp = Ltk.Box(map, at.x - 34f, at.y - 24f, 68f, 48f, Ltk.Red).rectTransform;
                Ltk.Text(stamp, 0f, 6f, 68f, 36f, "승", 36f, Ltk.Cream, TextAlignmentOptions.Center);
                stamp.localRotation = Quaternion.Euler(0f, 0f, 12f);
            }
            string field = i < step || Expedition.Ways(i) == 1 ? Expedition.FieldNames[(int)Expedition.At(i, 0).field]
                         : i == step ? Expedition.FieldNames[(int)Expedition.At(i, Expedition.Pick).field] : "갈림길";
            var sign = Ltk.Box(map, at.x - 75f, at.y + 52f, 150f, 66f, i == step ? Ltk.Gold : Ltk.Card).transform;
            Ltk.Text(sign, 4f, 4f, 142f, 30f, $"{(final ? "결전" : $"{i + 1}전")} {Difficulty.Name(Modes.StepLevel(i))}", 22f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(sign, 4f, 34f, 142f, 28f, field, 20f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        // 지금 갈 곳 위의 내 군주
        var here = spots[step];
        Ltk.Box(map, here.x - 36f, here.y - 122f, 72f, 72f, Ltk.Blue);
        ProfileUI.Picture(map, here.x - 31f, here.y - 117f, 62f, Profile.Lord((UnitRace)Modes.Race));
    }

    // ───────── 함께 하기: 방 만들기, 참가, 대기실 ─────────
    // 방은 Versus가 들고 있어, 경기가 끝나 장면을 다시 불러와도 남는다.
    private static string address = "";
    private static bool hadGuest, wasRevealed;
    private static bool edited; // 손으로 지운 주소를 다시 채우지 않는다

    private static void CloseRoom() => Versus.Leave();

    // 주소 칸에 글자를 치는 중이면 글자 단축키를 받지 않는다.
    public static bool Typing => Current == Screens.Versus && Versus.Room == null && !Versus.Dialing;
    private static TouchScreenKeyboard keyboard;
    private const int LONGEST = 15;

    // IP 주소에는 점이 있고, 인터넷 방 코드에는 없다.
    private static bool IsCode(string text) => text.Length > 0 && !text.Contains(".");
    private static bool Fits(char c) => c >= '0' && c <= '9' || c >= 'A' && c <= 'Z' || c == '.';

    private static string Clean(string text)
    {
        var kept = new string((text ?? "").ToUpperInvariant().Where(Fits).ToArray());
        return kept.Length > LONGEST ? kept.Substring(0, LONGEST) : kept;
    }

    private static string RoomKey()
    {
        if (Current != Screens.Versus) return "";
        var room = Versus.Room;
        if (room == null || !room.Alive)
            return address + Versus.LastWords + Versus.Dialing + (room != null ? room.Status : "") + RoomBrowser.Sign + page + nameText + Input.compositionString + typingName + Versus.PrivateRoom;
        return
            $"{Versus.RoomCode}{room.Status}{room.Layout}{room.Seat}{room.Watchers}{room.MyRace}{room.RivalPicked}{room.MyReady}{room.RivalReady}{room.Revealed}{room.Alive}{room.DelayWatchers}{room.TeamGame}{room.HostWatching}{room.Lanes[0]}{room.Lanes[1]}{BotKey(room)}{room.IconKey}{Mathf.CeilToInt((float)room.CountLeft)}";
    }

    private void TickRoom()
    {
        var room = Versus.Room;
        if (room != null && room.Alive)
        {
            LeaveList();
            // 누가 들어오거나 종족이 공개되면 소리로 알린다.
            if ((room.HasGuest && !hadGuest) || (room.Revealed && !wasRevealed)) Signals.Raise(Signals.Kind.Joined, Vector3.zero);
            hadGuest = room.HasGuest;
            wasRevealed = room.Revealed;
            return;
        }
        hadGuest = wasRevealed = false;
        LobbyIcons.Forget();
        if (address.Length == 0 && !edited) address = PlayerPrefs.GetString("lt.net.ip", "");
        if (nameText == null) nameText = Versus.PlayerName;
        if (Versus.Dialing) LeaveList(); else RoomBrowser.Tick(Application.version);
        // 휴대폰은 화면 글자판으로 받는다.
        if (keyboard != null)
        {
            if (typingName) SetName(keyboard.text);
            else
            {
                string typed = Clean(keyboard.text);
                if (typed != address) { address = typed; edited = true; edits++; }
            }
            if (keyboard.status != TouchScreenKeyboard.Status.Visible) keyboard = null;
            return;
        }
        // IP 주소나 방 코드(글자와 숫자)를 받는다. Ctrl+V로 붙여 넣을 수 있다.
        if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.V)) { Paste(); return; }
        if (typingName)
        {
            foreach (char c in Input.inputString)
                if (c == '\b') { if (nameText.Length > 0) SetName(nameText.Substring(0, nameText.Length - 1)); }
                else if (c == '\n' || c == '\r') Focus(false);
                else SetName(nameText + c);
            return;
        }
        if (Input.inputString.Length > 0) edited = true;
        foreach (char c in Input.inputString)
            if (c == '\b') { if (address.Length > 0) address = address.Substring(0, address.Length - 1); }
            else if (Fits(char.ToUpperInvariant(c)) && address.Length < LONGEST) address += char.ToUpperInvariant(c);
    }

    // ───────── 내 이름 ─────────
    private static string nameText;
    private static bool typingName; // 글자를 이름 칸이 받는다(아니면 코드 칸)
    private static int page;
    private const int ROWS = 4;

    private static void SetName(string text)
    {
        if (text.Length > RoomAd.NAME_LENGTH) text = text.Substring(0, RoomAd.NAME_LENGTH);
        // 치는 동안의 빈칸은 살려 두고, 저장할 때 다듬는다.
        var kept = new string(text.Where(c => char.IsLetterOrDigit(c) || " _-.!?".IndexOf(c) >= 0).ToArray());
        if (kept == nameText) return;
        nameText = kept;
        Versus.PlayerName = kept;
        edits++;
    }

    private static void Focus(bool name)
    {
        typingName = name;
        Input.imeCompositionMode = name ? IMECompositionMode.On : IMECompositionMode.Auto; // 한글 이름
        edits++;
    }

    private static void LeaveList()
    {
        RoomBrowser.Stop();
        if (typingName) Focus(false);
    }

    private static void Paste()
    {
        string pasted = (GUIUtility.systemCopyBuffer ?? "").Trim();
        pasted = pasted.ToUpperInvariant();
        if (pasted.Length > LONGEST || pasted.Length == 0 || !pasted.All(Fits)) return;
        address = pasted;
        edited = true;
    }

    private static void Enter(NetRoom made)
    {
        Versus.Leave();
        Versus.LastWords = "";
        Application.runInBackground = true; // 창을 벗어나도 상대의 경기는 계속되어야 한다
        Versus.Room = made;
        edits++;
    }

    private void DrawVersus()
    {
        var room = Versus.Room;
        var panel = Column(460f, 100f, 1000f, 880f);
        Ltk.Text(panel, 30f, 20f, 940f, 56f, "함께 하기", 40f, Ltk.Ink, TextAlignmentOptions.Center);
        if (room == null || !room.Alive) { DrawDoor(panel, room); return; }
        DrawWaiting(panel, room);
    }

    private void DrawDoor(Transform panel, NetRoom failed)
    {
        MobileNet.AskPermission();
        // 접속이 안 된 까닭이나 방금 끝난 경기의 사정이 있으면 안내 말 대신 보여 준다.
        string words = failed != null ? failed.Status : Versus.LastWords;
        if (words.Length > 0) Ltk.Text(panel, 30f, 80f, 940f, 34f, words, 22f, Ltk.Red, TextAlignmentOptions.Center);
        else Ltk.Text(panel, 30f, 80f, 940f, 34f, "PC와 휴대폰끼리 1대1이나 2대2로 싸웁니다. 2대2의 빈 자리는 BOT이 채웁니다.", 22f, Ltk.Purple, TextAlignmentOptions.Center);
        if (Versus.Dialing)
        {
            Ltk.Text(panel, 30f, 330f, 940f, 40f, "중계 서버에 연결하는 중입니다", 28f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Button(panel, 350f, 420f, 300f, 70f, "취소", Ltk.Card, Ltk.Ink, () => { Versus.Leave(); edits++; }, 26f);
            return;
        }

        // 내 이름과 공개 여부
        Ltk.Text(panel, 60f, 128f, 130f, 50f, "내 이름", 24f, Ltk.Ink, TextAlignmentOptions.Right);
        string shownName = (nameText ?? "") + (typingName && !TouchInput.Active ? Input.compositionString + "_" : "");
        Ltk.Button(panel, 210f, 124f, 420f, 60f, shownName.Length > 0 ? shownName : "눌러서 이름 입력", typingName ? Ltk.Gold : Ltk.Card, Ltk.Ink, () =>
        {
            Focus(true);
            if (TouchInput.Active) keyboard = TouchScreenKeyboard.Open(nameText, TouchScreenKeyboardType.Default, false);
        }, 24f);
        Ltk.Button(panel, 650f, 124f, 260f, 60f, Versus.PrivateRoom ? "만들 방: 비공개" : "만들 방: 공개", Versus.PrivateRoom ? Ltk.Shade : Ltk.Card, Ltk.Ink,
                   () => { Versus.PrivateRoom = !Versus.PrivateRoom; edits++; }, 24f);
        Ltk.Button(panel, 120f, 196f, 370f, 66f, "인터넷 방 만들기", Ltk.Gold, Ltk.Ink, () => { Focus(false); Versus.HostOnline(Application.version); edits++; }, 32f);
        Ltk.Button(panel, 510f, 196f, 370f, 66f, "같은 Wi-Fi 방 만들기", Ltk.Card, Ltk.Ink, () => { Focus(false); Enter(Versus.OpenLocal(Application.version)); }, 30f);

        DrawRooms(panel);

        // 코드나 IP로 들어가기(비공개 방도 된다)
        var field = Ltk.Box(panel, 30f, 706f, 390f, 60f, typingName ? Ltk.Card : Ltk.Shade).transform;
        Ltk.Button(field, 4f, 4f, 382f, 52f, address.Length > 0 ? address : "방 코드 또는 IP 입력", Ltk.Card, Ltk.Ink, () =>
        {
            Focus(false);
            if (TouchInput.Active) keyboard = TouchScreenKeyboard.Open(address, TouchScreenKeyboardType.ASCIICapable, false);
        }, 26f);
        Ltk.Button(panel, 432f, 706f, 138f, 60f, "붙여넣기", Ltk.Card, Ltk.Ink, () => { Focus(false); Paste(); edits++; }, 24f);
        for (int i = 0; i < 2; i++)
        {
            bool watch = i == 1;
            Ltk.Button(panel, 582f + i * 196f, 706f, 184f, 60f, watch ? "관전으로 참가" : "대전 참가", Ltk.Card, Ltk.Ink, () =>
            {
                PlayerPrefs.SetString("lt.net.ip", address);
                PlayerPrefs.Save();
                keyboard = null;
                if (IsCode(address)) { Versus.JoinOnline(Application.version, address, watch); edits++; return; }
                Versus.Remember(address, Application.version);
                Enter(NetRoom.Join(Application.version, address, watch, Versus.Port));
            }, 24f);
        }
        Ltk.Text(panel, 30f, 772f, 940f, 28f, $"멀티 전적 {VersusRecord.Line()}   (봇 전적, 업적과 따로 셉니다)", 18f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Button(panel, 350f, 806f, 300f, 60f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
    }

    // 열린 방 목록: 한 줄을 눌러 바로 들어간다.
    private void DrawRooms(Transform panel)
    {
        var rooms = RoomBrowser.Rooms;
        int pages = Mathf.Max(1, (rooms.Count + ROWS - 1) / ROWS);
        page = Mathf.Clamp(page, 0, pages - 1);
        Ltk.Text(panel, 40f, 278f, 500f, 40f, "열린 방 " + rooms.Count + "개", 28f, Ltk.Ink);
        Ltk.Button(panel, 800f, 274f, 160f, 46f, "새로고침", Ltk.Card, Ltk.Ink, () => { RoomBrowser.Refresh(); edits++; }, 24f);
        Ltk.Box(panel, 30f, 326f, 940f, 320f, Ltk.Shade);
        if (rooms.Count == 0)
            Ltk.Text(panel, 50f, 450f, 900f, 40f, RoomBrowser.Searching ? "방을 찾는 중입니다" : "열린 방이 없습니다. 방을 만들어 보세요", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        if (RoomBrowser.Words.Length > 0)
            Ltk.Text(panel, 50f, rooms.Count == 0 ? 500f : 650f, rooms.Count == 0 ? 900f : 560f, 30f, RoomBrowser.Words, 18f, Ltk.Red, TextAlignmentOptions.Center);
        for (int i = 0; i < ROWS && page * ROWS + i < rooms.Count; i++)
        {
            var ad = rooms[page * ROWS + i];
            var row = Ltk.Box(panel, 36f, 332f + i * 78f, 928f, 72f, Ltk.Card).transform;
            LobbyIcons.Draw(row, 8f, 6f, 60f, "list" + ad.Key, true, ad.icon);
            Ltk.Text(row, 82f, 4f, 460f, 34f, (ad.name.Length > 0 ? ad.name : "이름 없음") + "의 방", 24f, Ltk.Ink);
            string where = (ad.team ? "2대2" : "1대1") + (ad.Internet ? " · 인터넷" : " · 같은 Wi-Fi") +
                           (ad.playing ? " · 경기 중" : " · 빈자리 " + ad.open) + " · 관전 " + ad.watch;
            Ltk.Text(row, 82f, 38f, 460f, 30f, where, 18f, Ltk.Ink);
            if (!ad.playing && ad.open > 0)
                Ltk.Button(row, 560f, 10f, 172f, 52f, "참가", Ltk.Gold, Ltk.Ink, () => JoinListed(ad, false), 24f);
            else Ltk.Text(row, 560f, 20f, 172f, 34f, ad.playing ? "경기 중" : "가득 참", 24f, Ltk.Purple, TextAlignmentOptions.Center);
            if (ad.watch > 0)
                Ltk.Button(row, 744f, 10f, 172f, 52f, "관전", Ltk.Card, Ltk.Ink, () => JoinListed(ad, true), 24f);
        }
        if (pages < 2) return;
        Ltk.Button(panel, 660f, 652f, 90f, 44f, "◀", Ltk.Card, Ltk.Ink, () => { page--; edits++; }, 24f);
        Ltk.Text(panel, 756f, 658f, 100f, 34f, $"{page + 1}/{pages}", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Button(panel, 862f, 652f, 90f, 44f, "▶", Ltk.Card, Ltk.Ink, () => { page++; edits++; }, 24f);
    }

    private static void JoinListed(RoomAd ad, bool watch)
    {
        Focus(false);
        keyboard = null;
        if (ad.Internet) { Versus.JoinOnline(Application.version, ad.code, watch); edits++; return; }
        Versus.Remember(ad.address, Application.version);
        Enter(NetRoom.Join(Application.version, ad.address, watch, ad.port));
    }

    // 대기실: 두 선수의 자리, 관전자 자리, 종족 고르기와 준비
    private void DrawWaiting(Transform panel, NetRoom room)
    {
        bool host = room.Me == NetRoom.Role.Host, watcher = room.Me == NetRoom.Role.Watcher;
        Ltk.Text(panel, 30f, 82f, 940f, 36f, room.Status, 26f, Ltk.Ink, TextAlignmentOptions.Center);
        if (host && Versus.RoomCode.Length > 0)
        {
            string code = Versus.RoomCode;
            Ltk.Text(panel, 30f, 134f, 620f, 36f, "방 코드: " + code, 34f, Ltk.Ink, TextAlignmentOptions.Right);
            Ltk.Button(panel, 670f, 126f, 180f, 52f, "코드 복사", Ltk.Gold, Ltk.Ink, () => GUIUtility.systemCopyBuffer = code, 24f);
        }
        else if (host)
        {
            string ip = NetRoom.LocalAddress();
            Ltk.Text(panel, 30f, 134f, 620f, 36f, "내 IP: " + ip, 28f, Ltk.Ink, TextAlignmentOptions.Right);
            Ltk.Button(panel, 670f, 126f, 180f, 52f, "IP 복사", Ltk.Card, Ltk.Ink, () => GUIUtility.systemCopyBuffer = ip, 24f);
        }

        if (room.TeamGame || room.HostWatching) DrawSeats(panel, room);
        else for (int seat = 0; seat < 2; seat++)
        {
            bool mine = !watcher && seat == room.Seat;
            bool taken = seat == 0 || room.HasGuest;
            var card = Ltk.Box(panel, 40f + SideOf(room, seat) * 470f, 212f, 450f, 150f, mine ? Ltk.Gold : Ltk.Card).transform;
            LobbyIcons.Draw(card, 12f, 40f, 90f, "seat" + seat, taken, room.IconOf(seat));
            string side = Sides.Color(SideOf(room, seat)) + " 팀 · ";
            Ltk.Text(card, 10f, 8f, 430f, 30f, side + (seat == 0 ? "방장" : "참가") + (mine ? " (나)" : ""), 24f, Ltk.Ink, TextAlignmentOptions.Center);
            string race, state;
            if (room.Revealed) { race = Modes.RaceName(seat == 0 ? room.HostRace : room.GuestRace); state = "준비 완료"; }
            else if (!taken) { race = "빈 자리"; state = "들어오기를 기다립니다"; }
            else if (mine) { race = Picked(room.MyRace); state = room.MyReady ? "준비 완료" : "준비 전"; }
            else if (watcher) { race = "?"; state = "시작할 때 공개됩니다"; }
            else { race = room.RivalPicked ? "종족 선택함" : "고르는 중"; state = room.RivalReady ? "준비 완료" : "준비 전"; }
            Ltk.Text(card, 110f, 52f, 330f, 44f, race, 30f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(card, 110f, 106f, 330f, 30f, state, 22f, Ltk.Ink, TextAlignmentOptions.Center);
        }

        // 위에서부터 자리, 관전석, 방 설정, 종족, 준비, 닫기. 줄마다 높이를 나눠 겹치지 않게 한다.
        Ltk.Text(panel, 60f, 422f, 260f, 34f, $"관전석 {room.Watchers}/{NetRoom.MAX_WATCHERS}" + (watcher ? " (나 포함)" : room.HostWatching ? " + 방장" : ""), 22f, Ltk.Ink, TextAlignmentOptions.Right);
        for (int i = 0; i < NetRoom.MAX_WATCHERS; i++)
        {
            bool there = i < room.WatcherIcons.Count;
            LobbyIcons.Draw(panel, 350f + i * 84f, 408f, 62f, "watch" + i, there, there ? room.WatcherIcons[i] : "");
        }
        string delay = room.DelayWatchers ? "관전 30초 지연: 켬" : "관전 30초 지연: 끔";
        string mode = room.TeamGame ? "2대2" : "1대1";
        if (host)
        {
            Ltk.Button(panel, 55f, 478f, 290f, 50f, delay, room.DelayWatchers ? Ltk.Card : Ltk.Shade, Ltk.Ink, () => { Versus.Room?.SetWatchDelay(!Versus.Room.DelayWatchers); edits++; }, 24f);
            Ltk.Button(panel, 355f, 478f, 290f, 50f, "방식: " + mode, room.TeamGame ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { Versus.Room?.SetTeam(!Versus.Room.TeamGame); edits++; }, 24f);
            bool taken = room.HostWatching && room.Layout[0] >= '2'; // 내 자리에 다른 사람이 앉았다
            Ltk.Button(panel, 655f, 478f, 290f, 50f, !room.HostWatching ? "관전석으로" : taken ? "선수 자리 참" : "선수 자리로", taken ? Ltk.Shade : Ltk.Card, Ltk.Ink,
                       () => { Versus.Room?.SetHostWatching(!Versus.Room.HostWatching); edits++; }, 24f);
        }
        else Ltk.Text(panel, 30f, 486f, 940f, 34f, $"방식: {mode}   |   {delay}" + (room.HostWatching ? "   |   방장 관전 중(지연 없음)" : ""), 22f, Ltk.Ink, TextAlignmentOptions.Center);

        if (room.Revealed)
            Ltk.Text(panel, 30f, 600f, 940f, 60f, room.CountLeft > 0 ? $"{Mathf.CeilToInt((float)room.CountLeft)}초 뒤 시작합니다" : "시작합니다", 44f, Ltk.Ink, TextAlignmentOptions.Center);
        else if (watcher)
            Ltk.Text(panel, 30f, 600f, 940f, 34f, "두 편이 준비하면 경기가 시작됩니다", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        else if (host && room.HostWatching)
        {
            Ltk.Text(panel, 30f, 544f, 940f, 34f, "방장 화면은 30초 지연 없이 바로 보입니다", 22f, Ltk.Purple, TextAlignmentOptions.Center);
            Ltk.Text(panel, 30f, 600f, 940f, 34f, "사람 자리가 모두 준비되면 시작합니다. BOT끼리도 됩니다", 22f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Button(panel, 300f, 676f, 400f, 68f, room.MyReady ? "시작 취소" : "경기 시작", room.MyReady ? Ltk.Shade : Ltk.Gold, Ltk.Ink, () => { Versus.Room?.SetReady(!Versus.Room.MyReady); edits++; }, 34f);
        }
        else
        {
            bool captain = room.Captain(room.Seat);
            Ltk.Text(panel, 30f, 544f, 940f, 34f, captain ? "종족은 모두 준비할 때까지 상대에게 보이지 않습니다" : "종족과 업그레이드는 편이 함께 씁니다. 종족은 대표가 고릅니다", 22f, Ltk.Purple, TextAlignmentOptions.Center);
            for (int i = 0; captain && i <= NetRoom.RANDOM_RACE; i++)
            {
                int race = i;
                Ltk.Button(panel, 44f + i * 232f, 584f, 216f, 68f, Picked(i), room.MyRace == i ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { Versus.Room?.PickRace(race); edits++; }, 30f);
            }
            if (room.MyRace >= 0 || !captain)
                Ltk.Button(panel, 300f, 676f, 400f, 68f, room.MyReady ? "준비 취소" : "준비", room.MyReady ? Ltk.Shade : Ltk.Gold, Ltk.Ink, () => { Versus.Room?.SetReady(!Versus.Room.MyReady); edits++; }, 34f);
            else
                Ltk.Text(panel, 30f, 692f, 940f, 34f, "종족을 고르면 준비할 수 있습니다", 22f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        Ltk.Button(panel, 350f, 788f, 300f, 60f, host ? "방 닫기" : "나가기", Ltk.Card, Ltk.Ink, () => { Versus.Leave(); edits++; }, 26f);
    }

    private static string Picked(int race) => race < 0 ? "종족을 고르세요" : race == NetRoom.RANDOM_RACE ? "무작위" : Modes.RaceName(race);

    // 2대2 대기실: 왼쪽이 내 편(관전은 방장 편), 위아래는 전장에서 맡을 갈래. 방장은 빈 자리를 사람이나 BOT에게 주고, 들어온 사람은 빈 자리로 옮긴다.
    private void DrawSeats(Transform panel, NetRoom room)
    {
        bool host = room.Me == NetRoom.Role.Host, watcher = room.Me == NetRoom.Role.Watcher;
        for (int i = 0; i < (room.TeamGame ? NetRoom.SEATS : 2); i++)
        {
            int seat = i;
            char state = room.Layout[seat];
            bool mine = !watcher && seat == room.Seat, captain = room.Captain(seat), person = state >= '2';
            var card = Ltk.Box(panel, 40f + SideOf(room, seat) * 470f, (room.TeamGame ? room.SeatTop(seat) ? 186f : 296f : 236f), 450f, 104f, mine ? Ltk.Gold : person ? Ltk.Card : Ltk.Shade).transform;
            LobbyIcons.Draw(card, 10f, 14f, 76f, "seat" + seat, person, room.IconOf(seat), state == '0' ? "BOT" : "");
            // 경기에서는 내 편이 파랑으로 보인다. 관전자는 방장 편이 파랑이다.
            string title = Sides.Color(SideOf(room, seat)) + " 팀" + (room.TeamGame ? room.SeatTop(seat) ? " 위" : " 아래" : "") + (seat == 0 && !room.HostWatching ? " · 방장" : "") + (mine ? " (나)" : "");
            Ltk.Text(card, 100f, 6f, 200f, 28f, title, 22f, Ltk.Ink);
            string body = state == '0' ? "BOT" : state == '1' ? "빈 자리" : !captain ? "팀원" :
                          room.Revealed ? Modes.RaceName(seat % 2 == 0 ? room.HostRace : room.GuestRace) :
                          mine ? Picked(room.MyRace) : state >= '3' ? "종족 선택함" : "고르는 중";
            Ltk.Text(card, 100f, 36f, 200f, 34f, body, 26f, Ltk.Ink);
            Ltk.Text(card, 100f, 72f, 200f, 26f, state == '1' ? "들어오기를 기다립니다" : person ? state == '4' ? "준비 완료" : "준비 전" : host ? NetBots.Summary(seat) : "BOT이 지휘합니다", 19f, Ltk.Ink);
            if (room.Revealed || seat == 0 && !room.HostWatching) continue;
            if (host && state == '0')
                Ltk.Button(card, 312f, 10f, 126f, 38f, "BOT 설정", Ltk.Gold, Ltk.Ink, () => ArenaUI.OpenNetSeat(seat), 19f);
            if (host && !person)
                Ltk.Button(card, 312f, state == '0' ? 56f : 26f, 126f, state == '0' ? 38f : 52f, state == '1' ? "BOT으로" : "사람 받기", Ltk.Card, Ltk.Ink, () => { Versus.Room?.SetSeatOpen(seat, Versus.Room.Layout[seat] == '0'); edits++; }, 20f);
            else if (!host && !watcher && state == '1' && !room.MyReady)
                Ltk.Button(card, 312f, 26f, 126f, 52f, "여기로", Ltk.Gold, Ltk.Ink, () => { Versus.Room?.Move(seat); edits++; }, 22f);
        }
    }

    // 이 화면에서 그 자리의 편 색. 내 편이 파랑(0)이고, 관전자는 방장 편이 파랑이다.
    private static int SideOf(NetRoom room, int seat) => seat % 2 == (room.Me == NetRoom.Role.Watcher || room.Seat < 0 ? 0 : room.Seat % 2) ? 0 : 1;

    // 방장 화면: BOT 설정이 바뀌면 다시 그린다.
    private static string BotKey(NetRoom room)
    {
        if (room.Me != NetRoom.Role.Host || !room.TeamGame && !room.HostWatching) return "";
        NetBots.Load();
        return NetBots.Summary(0) + NetBots.Summary(1) + NetBots.Summary(2) + NetBots.Summary(3);
    }

    private static void StartMode()
    {
        string race = Modes.MyRace == 0 ? "Humanic" : Modes.MyRace == 1 ? "Demonic" : "Angelic";
        var cards = FindFirstObjectByType<RaceSelectionUI>();
        if (cards != null) cards.OnClickRace(race);
        else GameManager.I.SelectRaceAndStart(race);
    }

    private void DrawChallenges()
    {
        var panel = Column(260f, 110f, 1400f, 850f);
        Ltk.Text(panel, 20f, 20f, 1360f, 50f, $"도전 과제  {Challenge.Cleared}/{Challenge.All.Length}", 40f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 20f, 76f, 1360f, 30f, $"고른 뒤 종족 카드를 누르면 시작합니다. 난이도는 시작 화면 위쪽에서 고릅니다.", 20f, Ltk.Purple, TextAlignmentOptions.Center);
        for (int i = 0; i < Challenge.All.Length; i++)
        {
            int index = i;
            var row = Ltk.Button(panel, 30f + (i / 5) * 675f, 118f + (i % 5) * 128f, 665f, 120f, "", Challenge.Best(i) > 0 ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                                 () => { Go(Screens.Solo); Challenge.Select(index); }).transform;
            float left = ModeStage.Art(row, 10f, 26f, 68f, 68f, "Icons/Challenge_" + i) ? 90f : 18f;
            Ltk.Text(row, left, 8f, 430f - left, 36f, Challenge.All[i].name, 28f, Ltk.Ink);
            Ltk.Text(row, left, 48f, 650f - left, 32f, "시련: " + Challenge.All[i].trial, 22f, Ltk.Ink);
            Ltk.Text(row, left, 82f, 650f - left, 32f, "BOT: " + Challenge.All[i].boon, 22f, Ltk.Purple);
            Ltk.Text(row, 455f, 10f, 190f, 32f, Challenge.BestLabel(i), 22f, Ltk.Ink, TextAlignmentOptions.Right);
        }
        Ltk.Button(panel, 550f, 766f, 300f, 64f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
    }

    private void DrawCourses()
    {
        var panel = Column(460f, 150f, 1000f, 740f);
        Ltk.Text(panel, 20f, 20f, 960f, 50f, $"튜토리얼  {Practice.DoneCount}/{Practice.All.Length}", 40f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(panel, 20f, 76f, 960f, 30f, "장을 고른 뒤 종족 카드를 누르면 그 종족의 군주가 알려 줍니다.", 20f, Ltk.Purple, TextAlignmentOptions.Center);
        for (int i = 0; i < Practice.All.Length; i++)
        {
            int index = i;
            bool open = i == 0 || Practice.Done(i - 1) || Practice.Done(i); // 장은 순서대로 열린다
            var row = Ltk.Button(panel, 30f, 120f + i * 88f, 940f, 80f, "", Practice.Done(i) ? Ltk.Gold : open ? Ltk.Card : Ltk.Shade, Ltk.Ink,
                                 () => { if (!open) return; Go(Screens.Solo); Practice.Current = index; }).transform;
            Ltk.Text(row, 20f, 22f, 260f, 36f, Practice.All[i].name, 28f, Ltk.Ink);
            Ltk.Text(row, 290f, 24f, 430f, 32f, open ? Practice.All[i].about : "앞 장을 마치면 열립니다", 22f, Ltk.Ink);
            Ltk.Text(row, 730f, 24f, 190f, 32f, Practice.Done(i) ? "완료" : "아직", 22f, Ltk.Ink, TextAlignmentOptions.Right);
        }
        Ltk.Button(panel, 350f, 660f, 300f, 64f, "← 뒤로", Ltk.Card, Ltk.Ink, () => Back(), 26f);
    }

    // 왼쪽 위부터 두 칸씩. 마지막 하나는 한 줄을 다 쓴다.
    private static void Mode(Transform panel, int i, string name, Color color, UnityEngine.Events.UnityAction click) =>
        Size(Ltk.Button(panel, 40f + i % 2 * 540f, 120f + i / 2 * 154f, 520f, 134f, name, color, Ltk.Ink, click, 36f), 40f);

    private Transform Column(float x, float y, float w, float h) => Ltk.Box(root, x, y, w, h, Ltk.Paper).transform;

    internal static void SwapSides()
    {
        (Arena.MyRace, Arena.EnemyRace) = (Arena.EnemyRace, Arena.MyRace);
        (Arena.Plan[0], Arena.Plan[1]) = (Arena.Plan[1], Arena.Plan[0]);
        (Arena.Levels[0], Arena.Levels[1]) = (Arena.Levels[1], Arena.Levels[0]);
        (Arena.MateRace[0], Arena.MateRace[1]) = (Arena.MateRace[1], Arena.MateRace[0]);
        (Arena.MatePlan[0], Arena.MatePlan[1]) = (Arena.MatePlan[1], Arena.MatePlan[0]);
        (Arena.MateLevels[0], Arena.MateLevels[1]) = (Arena.MateLevels[1], Arena.MateLevels[0]);
        ArenaUI.Redraw();
        edits++;
    }

    internal static void Randomize()
    {
        Arena.MyRace = Arena.EnemyRace = -1;
        Arena.Plan[0] = Arena.Plan[1] = -1;
        Arena.MateRace[0] = Arena.MateRace[1] = Arena.MatePlan[0] = Arena.MatePlan[1] = -1;
        ArenaUI.Redraw();
        edits++;
    }

    internal static void StartSolo()
    {
        string race = Arena.SoloRace == 0 ? "Humanic" : Arena.SoloRace == 1 ? "Demonic" : Arena.SoloRace == 2 ? "Angelic" : "Random";
        var cards = FindFirstObjectByType<RaceSelectionUI>();
        if (cards != null) cards.OnClickRace(race);
        else GameManager.I.SelectRaceAndStart(race);
    }

    internal static void StartWatch()
    {
        string race = Arena.MyRace == 0 ? "Humanic" : Arena.MyRace == 1 ? "Demonic" : Arena.MyRace == 2 ? "Angelic" : "Random";
        Arena.Enabled = true;
        var cards = FindFirstObjectByType<RaceSelectionUI>();
        if (cards != null) cards.OnClickRace(race);
        else GameManager.I.SelectRaceAndStart(race);
    }
}
