using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// 봇 대 봇 관전: 지도 전체를 자유롭게 보고, 두 편의 자원, 병력, 분대, 연구, 생산을 모두 본다.
// F3 자동 카메라, F5 전체 보기, F6 싸움 따라가기, F7 정보창 숨기기. 휠로 확대, WASD나 오른쪽 끌기로 이동.
public class Spectator : MonoBehaviour
{
    public static bool Active { get; private set; }
    // 봇 대 봇 경기 중에는 어느 편에도 명령할 수 없다. 정보 창으로 보기만 한다.
    public static bool Locked => (Arena.Enabled || Versus.Watching || TeamOut.Watching) && GameManager.I != null && GameManager.I.isGameStarted;

    // 두 편을 부르는 말
    public static string SideName(int team) => Sides.Team(team);

    private const float FULL_SIZE = 38f, MIN_SIZE = 6f, MAP_X = 26f, MAP_Y = 46f;
    private enum View { Free, Whole, Follow, MyMain, EnemyMain, Auto, Unit } // MyMain, EnemyMain: 한 편의 본대 따라보기

    // 자동 카메라: 켜고 끄는 것은 F3이나 화면 단추. 손으로 화면을 움직이면 잠시 손에 넘어온다.
    private const string AUTO_KEY = "lt.autocam";
    private static bool AutoWanted
    {
        get => PlayerPrefs.GetInt(AUTO_KEY, 0) == 1;
        set => PlayerPrefs.SetInt(AUTO_KEY, value ? 1 : 0);
    }
    private readonly DirectorCamera director = new DirectorCamera();
    private DirectorCamera.Shot shot;
    private float think;
    private TextMeshProUGUI autoLabel;
    private readonly CameraGlide glide = new CameraGlide();
    private bool direct;    // 손으로 움직이는 중에는 바로 따라간다
    private bool borrowed;  // 자동 카메라를 잠깐 손에 넘겨받은 상태
    private float touched;  // 마지막으로 손댄 시각
    private const float RETURN = 8f; // 손을 놓고 이만큼 지나면 다시 자동으로
    private int sightSet = -99;            // 자동 카메라가 정해 둔 시야
    private float sightShot = -200f, sightRest;
    private readonly int[] squadPick = { -1, -1 }, homePick = { -1, -1 }; // C·V, Z·X를 거듭 누른 차례
    private UnitController tracked; // 눌러서 따라보는 유닛
    private string trackedSide;
    private int pace;               // 자동 카메라의 장면 전환 빠르기
    private TextMeshProUGUI paceLabel;
    private static readonly string[] PACES = { "전환: 보통", "전환: 느긋", "전환: 빠름" };
    private static readonly float[] PACE_TIME = { 0.75f, 1.15f, 0.45f }, PACE_SHOT = { 5f, 8f, 3.5f }, PACE_QUIET = { 9f, 13f, 6f };

    private Camera view;
    private VerticalScrollCamera scroller;
    private View mode = View.Whole;
    private float size = FULL_SIZE, homeSize, timer;
    private Vector3 focus, lastMouse, homePosition;
    private Canvas canvas;
    private TextMeshProUGUI hint;
    private readonly LineRenderer[] arrows = new LineRenderer[2 * BotSquads.COUNT];
    private bool panels = true; // F7로 숨긴 것은 다음 판에도(Awake에서 읽는다)

    // 최근 10초(게임 시간) 동안 번 양으로 초당 채굴량을 낸다.
    private const float WINDOW = 10f;
    private readonly System.Collections.Generic.Queue<Vector3>[] earned =
        { new System.Collections.Generic.Queue<Vector3>(), new System.Collections.Generic.Queue<Vector3>() }; // 시각, 철, 기름

    private Vector2 Income(int team, int iron, int oil)
    {
        var log = earned[team];
        log.Enqueue(new Vector3(Time.time, iron, oil));
        while (log.Count > 1 && Time.time - log.Peek().x > WINDOW) log.Dequeue();
        var first = log.Peek();
        float span = Time.time - first.x;
        return span < 1f ? Vector2.zero : new Vector2((iron - first.y) / span, (oil - first.z) / span);
    }
    private readonly int[] lost = new int[2];

    // PlayerPrefs는 필드 초기값에서 읽으면 Unity가 예외를 내고, 뒤의 필드가 모두 빈 채로 남는다.
    private void Awake()
    {
        panels = PlayerPrefs.GetInt("lt.watch.panels", 1) == 1;
        for (int t = 0; t < 2; t++) seatView[t] = Mathf.Clamp(PlayerPrefs.GetInt(SEAT_KEY[t], ALL), ALL, SECOND);
        SetPace(PlayerPrefs.GetInt("lt.watch.pace", 0));
    }

    private void SetPace(int value)
    {
        pace = Mathf.Clamp(value, 0, PACES.Length - 1);
        director.MinShot = PACE_SHOT[pace];
        director.QuietShot = PACE_QUIET[pace];
        if (paceLabel != null) paceLabel.text = PACES[pace];
    }

    private void NextPace()
    {
        SetPace((pace + 1) % PACES.Length);
        PlayerPrefs.SetInt("lt.watch.pace", pace);
    }

    private Vector3? fallen;   // 마지막으로 부서진 거점: 경기가 끝나면 그곳을 비춘다
    private bool finale;
    private Vector3 fling;     // 끌다가 놓으면 잠시 더 미끄러진다
    private TextMeshProUGUI caption;
    private GameObject captionBox;
    private GameObject forecastBox;
    private TextMeshProUGUI forecastLabel;
    private readonly GameObject[] forecastButtons = new GameObject[2];

    // 승자 예상: 관전 첫 1분 동안 자동 카메라 설명 위에 두 단추를 띄운다.
    private void BuildForecast()
    {
        var box = Ltk.Box(canvas.transform, 0f, 0f, 520f, 52f, new Color(0.12f, 0.11f, 0.16f, 0.86f));
        var rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 140f);
        forecastBox = box.gameObject;
        forecastLabel = Ltk.Text(box.transform, 12f, 10f, 496f, 32f, "", 20f, Ltk.Cream, TextAlignmentOptions.Center);
        for (int i = 0; i < 2; i++)
        {
            int team = i;
            var button = Ltk.Button(box.transform, 272f + i * 122f, 6f, 116f, 40f, Sides.Team(i), i == 0 ? Ltk.Blue : Ltk.Red, Ltk.Cream,
                                    () => Forecast.Choose(team, SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f), 20f);
            forecastButtons[i] = button.gameObject;
        }
        forecastBox.SetActive(false);
    }

    private void ShowForecast()
    {
        if (forecastBox == null) return;
        float seconds = SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
        bool open = Forecast.CanPick(seconds);
        bool picked = Forecast.Pick >= 0 && seconds <= Forecast.WINDOW + Forecast.LINGER;
        bool on = Arena.Enabled && !GameManager.I.IsGameOver && (open || picked);
        forecastBox.SetActive(on);
        if (!on) return;
        foreach (var button in forecastButtons) button.SetActive(open);
        forecastLabel.rectTransform.sizeDelta = new Vector2(open ? 254f : 496f, 32f);
        forecastLabel.text = open ? $"누가 이길까요? {Mathf.CeilToInt(Forecast.WINDOW - seconds)}초"
            : $"내 예상: {Sides.Team(Forecast.Pick == 0 ? 0 : 1)} 승리   (지금까지 {Forecast.Hits}/{Forecast.Tries} 적중)";
    }

    private string fallenWhose = "거점 함락";

    // 보고 있는 싸움에 양쪽 병력이 얼마나 있는지
    private static string Fight(Vector2 at)
    {
        int mine = 0, theirs = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.IsStaticUnit || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWorker(u.unitType)) continue;
            if (((Vector2)u.transform.position - at).sqrMagnitude > 81f) continue;
            if (u.CompareTag("Enemy")) theirs++; else mine++;
        }
        return $"교전 중  {mine} : {theirs}";
    }

    // 자동 카메라가 지금 무엇을 보여 주는지
    private void ShowCaption()
    {
        if (captionBox == null) return;
        bool flip = Time.unscaledTime < flippedUntil;
        bool on = mode == View.Auto || flip;
        captionBox.SetActive(on);
        if (!on) return;
        string words = flip ? flipped
            : shot.kind == DirectorCamera.Kind.Battle ? Fight(shot.at)
            : shot.kind == DirectorCamera.Kind.Siege ? "거점 공격"
            : shot.kind == DirectorCamera.Kind.Event ? (shot.score >= 100f ? fallenWhose : "감시탑 점령")
            : shot.kind == DirectorCamera.Kind.Build ? "거점 건설"
            : shot.kind == DirectorCamera.Kind.Clash ? "두 병력이 다가섭니다"
            : shot.kind == DirectorCamera.Kind.March ? SideName(shot.side == 0 ? 0 : 1) + " 병력"
            : "전체 전황";
        if (caption.text == words) return;
        // 글이 바뀌면 살짝 사라졌다가 떠오르고, 상자는 글 길이에 맞춘다.
        bool recount = shot.kind == DirectorCamera.Kind.Battle && !flip && caption.text != null && caption.text.StartsWith("교전 중");
        caption.text = words;
        float wide = Mathf.Clamp(caption.GetPreferredValues(words, 1000f, 40f).x + 36f, 220f, 620f);
        ((RectTransform)captionBox.transform).sizeDelta = new Vector2(wide, 34f);
        caption.rectTransform.sizeDelta = new Vector2(wide, 28f);
        if (!recount) captionFade.alpha = 0.1f; // 병력 수만 바뀐 것은 깜빡이지 않는다
    }

    private CanvasGroup captionFade;

    // 관전 도우미가 알릴 말
    public static void Announce(string words)
    {
        if (instance == null || !Active) return;
        instance.flipped = words;
        instance.flippedUntil = Time.unscaledTime + 3.5f;
        instance.ShowCaption();
    }

    private float stretched = 1f, stretchedShot = -100f;

    // 자동 카메라가 멀리 있는 장면으로 넘어갈 때는 그만큼 천천히 난다. 넘어간 순간의 거리로 정한다.
    private float Stretch()
    {
        if (director.Since != stretchedShot)
        {
            stretchedShot = director.Since;
            float far = (shot.at - glide.At).magnitude;
            stretched = 1f + 0.5f * Mathf.InverseLerp(18f, 55f, far);
            if (far > 30f) Signals.Raise(Signals.Kind.Swoosh, shot.at);
        }
        return stretched;
    }

    // 경기가 끝나는 순간 한 번, 마지막에 무너진 곳으로 천천히 다가간다.
    private void Finale()
    {
        if (!GameManager.I.IsGameOver) { finale = false; return; }
        if (finale || fallen == null) return;
        finale = true;
        borrowed = direct = false;
        mode = View.Free;
        focus = fallen.Value;
        size = 13f;
    }

    private void OnEnable() { UnitController.OnDied += Count; Signals.Raised += OnSignal; }
    private void OnDisable() { UnitController.OnDied -= Count; Signals.Raised -= OnSignal; }
    private void OnSignal(Signals.Kind kind, Vector3 at, Vector3? from)
    {
        if (kind != Signals.Kind.BaseDown || !Active) return;
        director.Notice(at, Time.unscaledTime);
        fallen = at;
        fallenWhose = SideName(Signals.Mine ? 0 : 1) + " 거점 함락";
    }
    // 중간에 들어온 관전자는 호스트가 센 것을 본다.
    private int Lost(int team) => Versus.Watching ? MatchStats.Sides[team].lostArmy + MatchStats.Sides[team].lostWorkers : lost[team];
    private void Count(UnitController u)
    {
        if (u == null || u.IsStaticUnit || u.isDecoy || UnitKinds.IsDrone(u.unitType)) return;
        int team = u.CompareTag("Enemy") ? 1 : 0;
        lost[team]++;
        if (u.mate) lostMate[team]++;
    }

    // 2대2 관전: 편마다 합계, 1번(본진), 2번(팀원) 가운데 골라 본다.
    private const int ALL = 0, FIRST = 1, SECOND = 2;
    private static readonly string[] SEAT_KEY = { "lt.watch.seat0", "lt.watch.seat1" };
    private readonly int[] seatView = new int[2], lostMate = new int[2];
    private readonly Button[] seatTabs = new Button[6];
    private readonly int[] groupOf = new int[BotSquads.COUNT * 2]; // 분대 칸에 무엇이 있는가: -1 분대, 0 1번 병력, 1 2번 병력

    private static bool TeamView => LaneMap.Team && !Versus.Watching;
    private int Seat(int team) => TeamView ? seatView[team] : ALL;
    private static bool Fits(int seat, UnitController u) => seat == ALL || u.mate == (seat == SECOND);
    private static bool Fits(int seat, BaseController b) => seat == ALL || TeamMate.Owns(b) == (seat == SECOND);
    private static string RaceWord(UnitRace race) => race == UnitRace.Demonic ? "데모닉" : race == UnitRace.Angelic ? "엔젤릭" : "휴머닉";

    private void ChooseSeat(int team, int seat)
    {
        seatView[team] = seat;
        PlayerPrefs.SetInt(SEAT_KEY[team], seat);
        earned[team].Clear();
        homePick[team] = -1;
        PaintTabs(team);
        timer = 0f;
    }

    private void PaintTabs(int team)
    {
        for (int i = 0; i < 3; i++)
        {
            var tab = seatTabs[team * 3 + i];
            if (tab == null) continue;
            bool on = seatView[team] == i;
            tab.image.color = on ? (team == 0 ? Ltk.Blue : Ltk.Red) : Ltk.Card;
            tab.GetComponentInChildren<TextMeshProUGUI>().color = on ? Ltk.Cream : Ltk.Ink;
        }
    }

    // 지금 고른 자리의 자원
    private static Vector2Int Funds(int team, int seat)
    {
        var mate = TeamView ? TeamMate.Of(team == 0 ? "Player" : "Enemy") : null;
        int iron = 0, oil = 0;
        if (seat != SECOND)
        {
            iron = team == 0 ? ResourceManager.I.currentIron : EnemyResourceManager.I != null ? EnemyResourceManager.I.currentIron : 0;
            oil = team == 0 ? ResourceManager.I.currentOil : EnemyResourceManager.I != null ? EnemyResourceManager.I.currentOil : 0;
        }
        if (seat != FIRST && mate != null) { iron += mate.iron; oil += mate.oil; }
        return new Vector2Int(iron, oil);
    }
    private readonly Dictionary<UnitType, string> names = new Dictionary<UnitType, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Active = false;
        var go = new GameObject("[Spectator]", typeof(Spectator));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Update()
    {
        var game = GameManager.I;
        bool watching = game != null && game.isGameStarted && (Arena.Enabled && (Arena.Running || Arena.Played > 0) || Versus.Watching && Versus.Received || TeamOut.Watching);
        if (watching != Active) Switch(watching);
        if (!Active || view == null) return;

        if (canvas != null) canvas.enabled = (panels || TouchInput.Active) && !GameHUD.Clean && !GameSettings.MenuOpen && !GameSettings.WindowOpen && !game.IsGameOver;
        if (GameSettings.MenuOpen) return;

        Steer();
        timer -= Time.unscaledDeltaTime;
        if (timer <= 0f && Ltk.Font != null) { timer = 0.5f; Draw(); }
        DrawArrows();
        ShowTip();
        ReadGraph();
        if (captionFade != null) captionFade.alpha = Mathf.MoveTowards(captionFade.alpha, 1f, Time.unscaledDeltaTime * 4f);
    }

    // 전투력 그래프: 오른쪽 아래에 작게, G로 크게.
    private PowerGraph smallGraph, bigGraph, outputGraph;
    private RawImage outputImage;
    private TextMeshProUGUI outputTitle, outputScale;
    private RectTransform cursorLine2;
    private GameObject smallBox, bigBox;
    private RawImage smallImage, bigImage;
    private TextMeshProUGUI smallTitle, bigTitle, bigScale, bigTime;
    private bool bigOpen;

    private RawImage Picture(Transform parent, float x, float y, float width, float height)
    {
        var area = Ltk.Area(parent, x, y, width, height, "Graph");
        var image = area.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        return image;
    }

    private int leader;          // 1: 내 편, -1: 적, 0: 비슷함
    private float flippedUntil;
    private string flipped;
    private RectTransform cursorLine;
    private GameObject cursorBox;
    private TextMeshProUGUI cursorText;

    // 뚜렷하게 앞서던 편이 뒤바뀌면 한 번 알린다(작은 병력끼리의 엎치락뒤치락은 빼고).
    private void WatchLead(float mine, float theirs)
    {
        if (mine + theirs < 800f) return;
        int now = mine > theirs * 1.25f ? 1 : theirs > mine * 1.25f ? -1 : 0;
        if (now == 0) return;
        if (leader != 0 && now != leader)
        {
            flipped = $"전세 역전: {SideName(now > 0 ? 0 : 1)} 우세";
            flippedUntil = Time.unscaledTime + 4f;
            Signals.Raise(Signals.Kind.Upgrade, Vector3.zero);
        }
        leader = now;
    }

    // 큰 그래프 위에 마우스를 올리면 그때의 전투력을 읽어 준다.
    private void ReadGraph()
    {
        if (cursorBox == null) return;
        bool on = bigOpen && canvas.enabled &&
                  RectTransformUtility.ScreenPointToLocalPointInRectangle(bigImage.rectTransform, Input.mousePosition, null, out var at) &&
                  at.x >= 0f && at.x <= 960f && at.y <= 0f && at.y >= -BOTH_HEIGHT;
        cursorBox.SetActive(on);
        if (!on) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(bigImage.rectTransform, Input.mousePosition, null, out var point);
        var left = MatchStats.Sides[0];
        var right = MatchStats.Sides[1];
        int count = Mathf.Min(left.power.Count, right.power.Count) + 1; // 맨 끝은 지금 값
        int i = Mathf.Clamp(Mathf.RoundToInt(point.x / 960f * (count - 1)), 0, count - 1);
        bool now = i >= count - 1;
        float a = now ? left.powerNow : left.power[i], b = now ? right.powerNow : right.power[i];
        float c = now || i >= left.output.Count ? left.outputNow : left.output[i];
        float d = now || i >= right.output.Count ? right.outputNow : right.output[i];
        float x = count > 1 ? 960f * i / (count - 1) : 0f;
        cursorLine.anchoredPosition = new Vector2(20f + x - 1f, -POWER_TOP);
        cursorLine2.anchoredPosition = new Vector2(20f + x - 1f, -OUTPUT_TOP);
        cursorText.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(20f + x + 8f, 20f, 520f), -(POWER_TOP + 6f));
        string when = now ? "지금" : $"{i * 5 / 60}:{i * 5 % 60:00}";
        string blue = ColorUtility.ToHtmlStringRGB(PowerGraph.Mine), red = ColorUtility.ToHtmlStringRGB(PowerGraph.Theirs);
        cursorText.text = $"<b>{when}</b>  전투력 <color=#{blue}>{a:0}</color> : <color=#{red}>{b:0}</color>   생산력 <color=#{blue}>{c:0}</color> : <color=#{red}>{d:0}</color>";
    }

    private const float POWER_TOP = 74f, POWER_HIGH = 250f, OUTPUT_TOP = 392f, OUTPUT_HIGH = 200f;
    private const float BOTH_HEIGHT = OUTPUT_TOP + OUTPUT_HIGH - POWER_TOP;

    private void BuildGraph()
    {
        var box = Ltk.Box(canvas.transform, 0f, 0f, 330f, 164f, new Color(0.12f, 0.12f, 0.19f, 0.96f));
        var rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-10f, 8f);
        smallBox = box.gameObject;
        smallTitle = Ltk.Text(box.transform, 8f, 4f, 314f, 26f, "", 18f, Ltk.Cream);
        smallImage = Picture(box.transform, 8f, 30f, 314f, 128f);
        Clickable(box, true); // 작은 그래프를 누르면 크게
        smallGraph = new PowerGraph(314, 128);

        var large = Ltk.Box(canvas.transform, 0f, 0f, 1000f, 636f, new Color(0.12f, 0.12f, 0.19f, 0.97f));
        Clickable(large, false);
        var middle = (RectTransform)large.transform;
        middle.anchorMin = middle.anchorMax = middle.pivot = new Vector2(0.5f, 0.5f);
        middle.anchoredPosition = new Vector2(0f, 20f);
        bigBox = large.gameObject;
        bigTitle = Ltk.Text(large.transform, 20f, 12f, 960f, 32f, "", 24f, Ltk.Cream);
        bigScale = Ltk.Text(large.transform, 20f, 46f, 700f, 26f, "", 18f, Ltk.Cream);
        bigImage = Picture(large.transform, 20f, POWER_TOP, 960f, POWER_HIGH);
        outputTitle = Ltk.Text(large.transform, 20f, 332f, 960f, 30f, "", 22f, Ltk.Cream);
        outputScale = Ltk.Text(large.transform, 20f, 362f, 960f, 26f, "", 18f, Ltk.Cream);
        outputImage = Picture(large.transform, 20f, OUTPUT_TOP, 960f, OUTPUT_HIGH);
        bigGraph = new PowerGraph(960, (int)POWER_HIGH);
        outputGraph = new PowerGraph(960, (int)OUTPUT_HIGH, true);
        bigTime = Ltk.Text(large.transform, 20f, 600f, 960f, 28f, "", 18f, Ltk.Cream);
        var layer = Ltk.Area(large.transform, 0f, 0f, 1000f, 636f, "Cursor");
        cursorBox = layer.gameObject;
        var line = Ltk.Box(layer, 20f, POWER_TOP, 2f, POWER_HIGH, new Color(1f, 1f, 1f, 0.7f), false);
        line.raycastTarget = false;
        cursorLine = line.rectTransform;
        var line2 = Ltk.Box(layer, 20f, OUTPUT_TOP, 2f, OUTPUT_HIGH, new Color(1f, 1f, 1f, 0.7f), false);
        line2.raycastTarget = false;
        cursorLine2 = line2.rectTransform;
        cursorText = Ltk.Text(layer, 30f, 80f, 460f, 28f, "", 20f, Ltk.Cream);
        cursorBox.SetActive(false);
        bigBox.SetActive(false);
    }

    private void DrawGraph()
    {
        if (smallBox == null) return;
        var mine = MatchStats.Sides[0];
        var theirs = MatchStats.Sides[1];
        string blue = ColorUtility.ToHtmlStringRGB(PowerGraph.Mine), red = ColorUtility.ToHtmlStringRGB(PowerGraph.Theirs);
        WatchLead(mine.powerNow, theirs.powerNow);
        float sum = mine.powerNow + theirs.powerNow;
        int share = sum > 0f ? Mathf.RoundToInt(100f * mine.powerNow / sum) : 50;
        smallTitle.text = $"<b>전투력</b>  <color=#{blue}>{mine.powerNow:0}</color> : <color=#{red}>{theirs.powerNow:0}</color> {(TouchInput.Active ? "  (눌러 크게)" : "   (G 크게)")}";
        smallBox.SetActive(!bigOpen && panels);
        bigBox.SetActive(bigOpen);
        if (!bigOpen) { smallGraph.Refresh(); smallImage.texture = smallGraph.Picture; return; }
        bigGraph.Refresh();
        bigImage.texture = bigGraph.Picture;
        outputGraph.Refresh();
        outputImage.texture = outputGraph.Picture;
        bigTitle.text = $"<b>전투력 흐름</b>    <color=#{blue}>● {SideName(0)} {mine.powerNow:0}</color>    <color=#{red}>● {SideName(1)} {theirs.powerNow:0}</color>    우세 {share} : {100 - share}";
        bigScale.text = $"세로 맨 위 {bigGraph.Top:0}   최고 <color=#{blue}>{mine.peakPower:0}</color> / <color=#{red}>{theirs.peakPower:0}</color>   점선: 거점을 잃은 때";
        float total = mine.outputNow + theirs.outputNow;
        int part = total > 0f ? Mathf.RoundToInt(100f * mine.outputNow / total) : 50;
        outputTitle.text = $"<b>생산력 흐름</b>    <color=#{blue}>● {SideName(0)} {mine.outputNow:0}</color>    <color=#{red}>● {SideName(1)} {theirs.outputNow:0}</color>    우세 {part} : {100 - part}";
        outputScale.text = $"분당 캐낸 자원   세로 맨 위 {outputGraph.Top:0}   최고 <color=#{blue}>{mine.peakOutput:0}</color> / <color=#{red}>{theirs.peakOutput:0}</color>";
        int seconds = mine.power.Count * 5;
        bigTime.text = $"0분  →  지금 {seconds / 60}:{seconds % 60:00}      아래 띠: 위로 솟으면 {SideName(0)}, 아래로 뻗으면 {SideName(1)} 앞섬      {(TouchInput.Active ? "" : "G 또는 ")}누르기: 닫기";
    }

    private void Clickable(Image shape, bool open)
    {
        shape.raycastTarget = true;
        var button = shape.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => { bigOpen = open; DrawGraph(); });
    }

    // 개발한 기술: 정보판 아래에 아이콘으로 늘어놓고, 올려놓으면 이름과 설명이 뜬다. 연구 중인 것은 흐리게, 남은 초를 적는다.
    private const int TECH_MAX = 35, TECH_ROW = 7;
    private const float TECH_STEP = 44f, TECH_TOP = 642f;
    private readonly RectTransform[] techBox = new RectTransform[2];
    private readonly TextMeshProUGUI[] techHead = new TextMeshProUGUI[2];
    private readonly Image[] techSlot = new Image[TECH_MAX * 2];
    private readonly TextMeshProUGUI[] techTime = new TextMeshProUGUI[TECH_MAX * 2];
    private readonly UpgradeData[] techShown = new UpgradeData[TECH_MAX * 2];
    private GameObject tip;
    private TextMeshProUGUI tipText;

    private void BuildTech(int team)
    {
        var box = Ltk.Box(canvas.transform, 0f, 0f, 330f, 90f, new Color(0.96f, 0.93f, 0.85f, 0.92f));
        techBox[team] = (RectTransform)box.transform;
        techBox[team].anchorMin = techBox[team].anchorMax = techBox[team].pivot = new Vector2(team, 1f);
        techBox[team].anchoredPosition = new Vector2(team == 0 ? 10f : -10f, -TECH_TOP);
        techHead[team] = Ltk.Text(box.transform, 12f, 6f, 306f, 28f, "", 20f, Ltk.Ink);
        for (int i = 0; i < TECH_MAX; i++)
        {
            int k = team * TECH_MAX + i;
            var slot = Ltk.Box(box.transform, 12f + i % TECH_ROW * TECH_STEP, 38f + i / TECH_ROW * TECH_STEP, 40f, 40f, Color.white, false);
            slot.preserveAspect = true;
            slot.raycastTarget = false;
            techSlot[k] = slot;
            techTime[k] = Ltk.Text(slot.transform, 0f, 8f, 40f, 24f, "", 18f, Ltk.Ink, TextAlignmentOptions.Center);
        }
    }

    private void DrawTech(int team)
    {
        string tag = team == 0 ? "Player" : "Enemy";
        var manager = UpgradeManager.I;
        if (manager == null || manager.allUpgrades == null) return;
        var done = manager.allUpgrades.Where(u => u != null && manager.IsUnlocked(u, tag)).ToList();
        var busy = manager.allUpgrades.Where(u => u != null && manager.IsResearching(u, tag)).ToList();
        var all = done.Concat(busy).ToList();
        for (int i = 0; i < TECH_MAX; i++)
        {
            int k = team * TECH_MAX + i;
            var u = i < all.Count ? all[i] : null;
            techShown[k] = u;
            techSlot[k].gameObject.SetActive(u != null);
            if (u == null) continue;
            bool researching = i >= done.Count;
            techSlot[k].sprite = u.icon != null ? u.icon : Ltk.Flat;
            techSlot[k].color = researching ? new Color(1f, 1f, 1f, 0.4f) : u.icon != null ? Color.white : (Color)Ltk.Shade;
            techTime[k].text = researching ? $"<b>{Mathf.CeilToInt(manager.ResearchRemaining(u, tag))}</b>" : "";
        }
        techHead[team].text = $"<b>개발한 기술 {done.Count}</b>" + (busy.Count > 0 ? $"   연구 중 {busy.Count}" : "");
        int rows = (Mathf.Min(all.Count, TECH_MAX) + TECH_ROW - 1) / TECH_ROW;
        techBox[team].sizeDelta = new Vector2(330f, 40f + rows * TECH_STEP + (rows > 0 ? 4f : 0f));
    }

    private void ShowTip()
    {
        if (canvas == null || tip == null) return;
        int over = -1;
        if (canvas.enabled)
            for (int k = 0; k < techSlot.Length && over < 0; k++)
                if (techShown[k] != null && RectTransformUtility.RectangleContainsScreenPoint(techSlot[k].rectTransform, Input.mousePosition, null)) over = k;
        string words = null;
        int team = 0;
        float top = TECH_TOP;
        if (over >= 0)
        {
            var u = techShown[over];
            words = $"<b>{u.upgradeName}</b>\n{(u.description ?? "").Replace("\\n", "\n")}";
            team = over / TECH_MAX;
        }
        else if (canvas.enabled && PanelTip(out words, out team)) top = 130f;
        tip.SetActive(words != null);
        if (words == null) return;
        tipText.text = words;
        var rect = (RectTransform)tip.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(team, 1f);
        rect.anchoredPosition = new Vector2(team == 0 ? 346f : -346f, -top);
    }

    private static Spectator instance;

    // 작은 지도나 알림을 눌렀을 때 그곳을 본다.
    public static void Look(float x, float y)
    {
        if (instance == null || !Active) return;
        instance.Borrow();
        instance.direct = false;
        instance.mode = View.Free;
        instance.focus = new Vector3(x, y, 0f);
        instance.size = Mathf.Min(instance.size, 16f);
    }

    private void Switch(bool on)
    {
        if (on)
        {
            view = Camera.main;
            if (view == null || !view.orthographic) return;
            scroller = view.GetComponent<VerticalScrollCamera>();
            if (scroller != null) scroller.enabled = false;
            homeSize = view.orthographicSize;
            homePosition = view.transform.position;
            focus = Vector3.zero;
            size = FULL_SIZE;
            mode = AutoWanted || Replay.Playing ? View.Auto : View.Whole; // 다시 보기는 자동 카메라로 시작한다
            director.Reset();
            think = 0f;
            direct = borrowed = false;
            glide.Sync(view.transform.position, view.orthographicSize); // 지금 화면에서 부드럽게 시작
        }
        else
        {
            if (view != null) { view.orthographicSize = homeSize; view.transform.position = homePosition; }
            if (scroller != null) scroller.enabled = true;
            if (canvas != null) canvas.enabled = false;
            foreach (var line in arrows) if (line != null) line.enabled = false;
        }
        Active = on;
        instance = this;
    }

    private void Steer()
    {
        if (Input.GetKeyDown(KeyCode.F3)) ToggleAuto();
        // 직접 고른 시점은 자동으로 돌아가지 않는다.
        if (Input.GetKeyDown(KeyCode.F5) || Input.GetKeyDown(KeyCode.F6) || Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.Z) ||
            Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.V))
        {
            borrowed = direct = false;
            Save();
        }
        if (Input.GetKeyDown(KeyCode.F5)) mode = mode == View.Whole ? View.Free : View.Whole;
        if (Input.GetKeyDown(KeyCode.F6)) mode = mode == View.Follow ? View.Free : View.Follow;
        if (Input.GetKeyDown(KeyCode.G)) { bigOpen = !bigOpen; DrawGraph(); }
        if (Input.GetKeyDown(KeyCode.F7)) { TogglePanels(); timer = 0f; }
        if (Input.GetKeyDown(KeyCode.Home)) mode = View.Whole; // 직접 할 때처럼 Home은 전체 보기

        // Z, X: 내 본진, 적 본진으로. 거듭 누르면 그 편의 거점을 차례로 본다.
        for (int team = 0; team < 2; team++)
        {
            if (Input.GetKeyDown(team == 0 ? KeyCode.Z : KeyCode.X)) NextBase(team);
        }

        // C, V: 내 편, 적 편의 가장 큰 분대를 따라본다. 거듭 누르면 다음 분대.
        for (int team = 0; team < 2; team++)
        {
            if (Input.GetKeyDown(team == 0 ? KeyCode.C : KeyCode.V)) NextMain(team);
        }

        // 유닛을 누르면 그 유닛을 따라본다.
        if (TouchInput.Clicked && !PanelClick() && (TouchInput.Active ? !Over(smallImage) && !Over(bigImage) && !Over(outputImage) : !OverScreen())) Remember(Pick);
        if (Input.GetKeyDown(KeyCode.Backspace)) Recall();

        float wheel = Input.mouseScrollDelta.y;
        bool pinched = !Mathf.Approximately(TouchInput.Pinch, 1f);
        if (Mathf.Abs(wheel) > 0.01f || pinched)
        {
            // 자동으로 보던 자리와 크기에서 이어서 손으로 움직인다.
            Borrow();
            // 따라보는 중의 휠은 크기만 바꾸고 계속 따라간다.
            if (mode == View.Whole || mode == View.Auto) { focus = view.transform.position; size = view.orthographicSize; mode = View.Free; direct = true; }
            fit = false;
            float after = Mathf.Clamp(size * (pinched ? 1f / TouchInput.Pinch : 1f - wheel * 0.12f), MIN_SIZE, FULL_SIZE);
            if (mode == View.Free && direct) // 직접 할 때처럼 커서가 가리키는 곳이 제자리에 남는다
            {
                Vector3 pointed = view.ScreenToWorldPoint(pinched ? (Vector3)TouchInput.Center : Input.mousePosition);
                pointed.z = focus.z;
                focus += (pointed - new Vector3(focus.x, focus.y, pointed.z)) * (1f - after / size);
            }
            size = after;
        }

        Vector3 move = new Vector3(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"), 0f) * size * 1.4f * Time.unscaledDeltaTime;
        move = view.transform.rotation * move;
        if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) lastMouse = Input.mousePosition;
        if (Input.GetMouseButton(1) || Input.GetMouseButton(2))
        {
            move -= view.transform.rotation * (Input.mousePosition - lastMouse) * (2f * view.orthographicSize / Screen.height);
            lastMouse = Input.mousePosition;
        }
        if (TouchInput.Pan != Vector2.zero) // 손가락 하나로 끌어 옮긴다
            move -= view.transform.rotation * (Vector3)TouchInput.Pan * (2f * view.orthographicSize / Screen.height);
        if (move.sqrMagnitude > 0.0001f)
        {
            Borrow();
            // 따라보거나 날아가던 중이면 지금 보이는 화면에서 이어 받는다.
            if (mode != View.Free || !direct) { focus = view.transform.position; size = view.orthographicSize; }
            mode = View.Free;
            direct = true;
            focus += move;
        }
        bool dragging = Input.GetMouseButton(1) || Input.GetMouseButton(2) || TouchInput.Dragging;
        if (dragging) touched = Time.unscaledTime;
        float step = Time.unscaledDeltaTime;
        if (dragging) fling = step > 0f ? Vector3.Lerp(fling, move / step, 0.5f) : Vector3.zero;
        else if (mode == View.Free && direct && fling.sqrMagnitude > 4f)
        {
            focus += fling * step;
            fling *= Mathf.Exp(-7f * step);
            Borrow();
        }
        else fling = Vector3.zero;
        Finale();

        // 손을 놓고 잠시 지나면 자동 카메라가 다시 맡는다.
        if (borrowed && Time.unscaledTime - touched >= RETURN)
        {
            borrowed = direct = false;
            mode = View.Auto;
            director.Reset();
            think = 0f;
            ShowAuto();
        }
        else if (borrowed) ShowAuto();

        float goalSize = size;
        Vector3 goal = focus;
        if (mode == View.Auto)
        {
            think -= Time.unscaledDeltaTime;
            if (think <= 0f)
            {
                think = 0.4f;
                // 정보창이 양옆을 가리는 만큼 가로를 좁게 본다.
                director.Flying = glide.Flying; // 날아가는 중에는 급한 일이 아니면 또 바꾸지 않는다
                shot = director.Choose(Time.unscaledTime, view.aspect * (panels ? 0.62f : 0.92f));
            }
            goal = focus = shot.at;
            goalSize = shot.size;
            // 움직이는 병력은 가는 쪽을 조금 앞서 비춘다.
            bool moving = shot.kind == DirectorCamera.Kind.Battle || shot.kind == DirectorCamera.Kind.March || shot.kind == DirectorCamera.Kind.Clash;
            goal += (Vector3)Ahead(shot.at, moving, Time.unscaledDeltaTime);
            // 싸움이 이어지는 동안은 아주 천천히 다가간다.
            if (shot.kind == DirectorCamera.Kind.Battle || shot.kind == DirectorCamera.Kind.Siege)
                goalSize *= Mathf.Lerp(1.04f, 0.93f, (Time.unscaledTime - director.Since) / 12f);
        }
        else if (mode == View.Whole) { goal = Vector3.zero; goalSize = FULL_SIZE; }
        else if (mode == View.Follow && Battle(out var battle))
        {
            focus = battle;
            goal = battle + (Vector3)Ahead(battle, true, Time.unscaledDeltaTime);
            goalSize = Mathf.Min(size, 16f);
        }
        else if ((mode == View.MyMain || mode == View.EnemyMain) && MainForce(mode == View.MyMain ? 0 : 1, squadPick[mode == View.MyMain ? 0 : 1], out var force, out float spread))
        {
            focus = force; // 따라가는 병력이 걷는 쪽을 조금 더 보여 준다
            goal = force + (Vector3)Ahead(force, true, Time.unscaledDeltaTime);
            if (fit) goalSize = size = Mathf.Clamp(spread + 7f, 11f, 22f); // 휠로 크기를 정하기 전까지는 분대에 맞춘다
        }
        else if (mode == View.Unit)
        {
            if (tracked != null && !tracked.isDead && tracked.isActiveAndEnabled) goal = focus = tracked.transform.position;
            else if (!HandOver()) mode = View.Free; // 곁에 이을 유닛이 없으면 그 자리에 머문다
        }
        DriveSight();
        focus.x = Mathf.Clamp(focus.x, -MAP_X, MAP_X);
        focus.y = Mathf.Clamp(focus.y, -MAP_Y, MAP_Y);

        var at = view.transform.position;
        if (direct && mode == View.Free)
        {
            float ease = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            view.orthographicSize = Mathf.Lerp(view.orthographicSize, goalSize, ease);
            view.transform.position = Vector3.Lerp(at, new Vector3(goal.x, goal.y, at.z), ease);
            glide.Sync(view.transform.position, view.orthographicSize);
            return;
        }
        bool calm = mode == View.Auto || mode == View.Follow || mode == View.MyMain || mode == View.EnemyMain;
        if (mode == View.Unit) calm = false; // 한 유닛은 흔들림 없이 가운데에 둔다
        // 자동 카메라는 느긋하게, 직접 고른 자리는 빠르게 간다.
        float travel = mode == View.Auto ? PACE_TIME[pace] * Stretch() : finale && mode == View.Free ? 1.6f : calm ? 0.5f : 0.3f;
        glide.Step(goal, goalSize, Time.unscaledDeltaTime, travel, calm);
        view.orthographicSize = glide.Size;
        view.transform.position = new Vector3(glide.At.x, glide.At.y, at.z);
    }

    // 시야는 자동 카메라의 장면을 따른다. 한 편의 행군만 비출 때는 그 편의 시야, 그 밖에는 두 편 합침.
    // F8로 직접 고르면 잠시 그대로 두고, 손으로 화면을 옮기는 동안에도 바꾸지 않는다.
    private void DriveSight()
    {
        if (sightSet == -99) sightSet = FogView.Watching;
        if (FogView.Watching != sightSet) { sightSet = FogView.Watching; sightRest = RETURN; }
        if (sightRest > 0f)
        {
            sightRest -= Time.unscaledDeltaTime;
            sightShot = -200f;
            return;
        }
        if (borrowed) { sightShot = -200f; return; }
        if (mode != View.Auto)
        {
            if (sightShot > -200f) { FogView.Watching = sightSet = FogView.BOTH; sightShot = -200f; }
            return;
        }
        // 장면이 바뀔 때 함께 바꾼다. 비추던 편 앞에 상대가 나타나면 바로 합친 시야로.
        bool cut = director.Since != sightShot;
        if (!cut && sightSet == FogView.BOTH) return;
        sightShot = director.Since;
        int side = shot.kind == DirectorCamera.Kind.March && Alone(shot) ? (shot.side == 0 ? 0 : 1) : FogView.BOTH;
        if (cut || side == FogView.BOTH) FogView.Watching = sightSet = side;
    }

    // 비추는 화면 안에 상대 편 유닛이 없는가
    private static bool Alone(DirectorCamera.Shot march)
    {
        float reach = march.size * 1.4f;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.CompareTag(march.side == 0 ? "Enemy" : "Player") &&
                ((Vector2)u.transform.position - march.at).sqrMagnitude < reach * reach) return false;
        return true;
    }

    // 자동 카메라를 쓰던 중에 손을 대면 잠깐 손에 넘긴다.
    private void Borrow()
    {
        if (mode == View.Auto) borrowed = true;
        touched = Time.unscaledTime;
    }

    private void NextBase(int team)
    {
        var places = BaseController.activeBases.FindAll(b => b != null && b.CompareTag(team == 0 ? "Player" : "Enemy") && Fits(Seat(team), b));
        if (places.Count == 0) return;
        places.Sort((p, q) => p.isOutpost.CompareTo(q.isOutpost)); // 본진이 맨 앞
        homePick[team] = homePick[team] < 0 ? 0 : (homePick[team] + 1) % places.Count;
        homePick[1 - team] = -1;
        borrowed = direct = false;
        mode = View.Free;
        focus = places[homePick[team] % places.Count].transform.position;
        size = 16f;
    }

    private void NextMain(int team)
    {
        var follow = team == 0 ? View.MyMain : View.EnemyMain;
        squadPick[team] = mode == follow ? NextSquad(team, squadPick[team]) : -1; // -1: 가장 큰 분대
        borrowed = direct = false;
        fit = true;
        mode = follow;
        size = Mathf.Min(size, 16f);
    }

    private Vector2 lastShot, drift;
    private const float LEAD = 1.2f, LEAD_MAX = 3f;

    private Vector2 Ahead(Vector2 at, bool moving, float dt)
    {
        Vector2 step = at - lastShot;
        lastShot = at;
        // 장면이 바뀌어 멀리 뛴 것은 움직임이 아니다.
        if (!moving || step.sqrMagnitude > 16f) { drift = Vector2.zero; return Vector2.zero; }
        if (dt > 0f) drift = Vector2.Lerp(drift, step / dt, 1f - Mathf.Exp(-dt / 1.5f));
        return Vector2.ClampMagnitude(drift * LEAD, LEAD_MAX);
    }

    // Backspace: 방금 보던 화면으로 돌아간다.
    private struct Spot { public View mode; public Vector3 focus; public float size; public bool direct; }
    private readonly List<Spot> history = new List<Spot>();
    private const int HISTORY = 12;

    private void Save()
    {
        var now = new Spot { mode = mode, focus = mode == View.Auto && view != null ? view.transform.position : focus, size = mode == View.Auto && view != null ? view.orthographicSize : size, direct = direct };
        history.Add(now);
        if (history.Count > HISTORY) history.RemoveAt(0);
    }

    private void Remember(System.Action move)
    {
        Save();
        var before = history[history.Count - 1];
        move();
        if (before.mode == mode && before.focus == focus) history.RemoveAt(history.Count - 1); // 옮기지 않았다
    }

    private void Recall()
    {
        if (history.Count == 0) return;
        var back = history[history.Count - 1];
        history.RemoveAt(history.Count - 1);
        borrowed = false;
        mode = back.mode == View.Unit && (tracked == null || tracked.isDead) ? View.Free : back.mode;
        focus = back.focus;
        size = back.size;
        direct = back.direct;
        director.Reset();
        think = 0f;
        ShowAuto();
    }

    // 정보판의 그림을 누르면 그곳이나 그 유닛을 보여 준다.
    private readonly int[] workerPick = new int[2];
    private readonly Dictionary<UnitType, int> typePick = new Dictionary<UnitType, int>();
    private readonly UnitType[] rosterType = new UnitType[ROSTER * 2];

    private bool PanelClick()
    {
        if (canvas == null || !canvas.enabled) return false;
        foreach (var tab in seatTabs)
            if (tab != null && Over(tab.image)) return true; // 자리 고르기 단추 뒤의 유닛은 고르지 않는다
        for (int k = 0; k < STATS * 2; k++)
        {
            if (!Over(statIcon[k]) && !Over(stat[k])) continue;
            int team = k / STATS, what = k % STATS;
            if (what == 2) Remember(() => NextBase(team));
            else if (what == 3) Remember(() => Visit(team, u => Fits(Seat(team), u) && UnitKinds.IsWorker(u.unitType), ref workerPick[team]));
            else if (what >= 4 && Seat(team) == SECOND) Remember(() => Visit(team, u => u.mate && !UnitKinds.IsWorker(u.unitType), ref workerPick[team]));
            else if (what >= 4) Remember(() => NextMain(team));
            return true;
        }
        for (int k = 0; k < ROSTER * 2; k++)
        {
            if (rosterTip[k] == null || !Over(roster[k])) continue;
            int team = k / ROSTER, squad = k % ROSTER / MEMBERS;
            var type = rosterType[k];
            typePick.TryGetValue(type, out int pick);
            int owner = groupOf[team * SQUADS + squad];
            Remember(() => Visit(team, u => u.unitType == type && (owner < 0 ? !u.mate && u.botSquad == squad && !u.botTower : u.mate == (owner == 1)), ref pick));
            typePick[type] = pick;
            return true;
        }
        for (int k = 0; k < SQUADS * 2; k++)
        {
            if (!Over(squadHead[k])) continue;
            int team = k / SQUADS, squad = k % SQUADS;
            int owner = groupOf[k];
            if (owner < 0) Remember(() => ShowSquad(team, squad));
            else Remember(() => Visit(team, u => u.mate == (owner == 1) && !UnitKinds.IsWorker(u.unitType), ref workerPick[team]));
            return true;
        }
        return false;
    }

    // 조건에 맞는 병력을 하나씩 돌아가며 따라본다.
    private void Visit(int team, System.Func<UnitController, bool> wanted, ref int pick)
    {
        string tag = team == 0 ? "Player" : "Enemy";
        var found = UnitController.activeUnits.Where(u => u != null && !u.isDead && u.isActiveAndEnabled && !u.IsStaticUnit && u.CompareTag(tag) && wanted(u)).ToList();
        if (found.Count == 0) return;
        var unit = found[pick++ % found.Count];
        borrowed = direct = false;
        Watch(unit);
    }

    private void ToggleAuto()
    {
        bool on = mode != View.Auto;
        if (!on) { focus = view.transform.position; size = view.orthographicSize; }
        mode = on ? View.Auto : View.Free;
        direct = !on; // 끄면 지금 화면에 그대로 선다
        borrowed = false;
        AutoWanted = on;
        director.Reset();
        think = 0f;
        ShowAuto();
    }

    // 따라보는 유닛의 정보창. 다른 것을 가리키고 있으면 그것을 그대로 둔다.
    private bool showingTracked;
    private void ShowTracked()
    {
        var info = UnitInfoPanel.I;
        if (info == null) return;
        bool want = mode == View.Unit && tracked != null && !tracked.isDead && UnitController.Hovered == null;
        if (want) info.ShowDynamicUnitInfo(tracked);
        else if (showingTracked && UnitController.Hovered == null) info.HideInfo();
        showingTracked = want;
    }

    private void ShowAuto()
    {
        if (autoLabel == null) return;
        autoLabel.text = mode == View.Auto ? "자동 카메라 켜짐" + Hotkeys.Key("F3")
            : borrowed ? $"{Mathf.CeilToInt(Mathf.Max(0f, RETURN - (Time.unscaledTime - touched)))}초 뒤 자동" + (TouchInput.Active ? "" : " (F3: 지금)")
            : "자동 카메라 켜기" + Hotkeys.Key("F3");
    }

    // 정보창이나 작은 지도 위를 누른 것은 전장을 누른 것이 아니다.
    private static bool OverScreen() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() ||
        HudBlock.Over(Input.mousePosition) || MiniMap.Blocks(Input.mousePosition);

    private void Pick()
    {
        Vector2 at = view.ScreenToWorldPoint(Input.mousePosition);
        UnitController near = null;
        float best = 1.6f * 1.6f;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.IsStaticUnit) continue;
            float d = ((Vector2)u.transform.position - at).sqrMagnitude;
            if (d < best) { best = d; near = u; }
        }
        if (near == null) return;
        borrowed = direct = false;
        Watch(near);
    }

    private void Watch(UnitController unit)
    {
        tracked = unit;
        trackedSide = unit.tag;
        focus = unit.transform.position;
        mode = View.Unit;
        size = Mathf.Min(size, 12f);
        ShowAuto();
    }

    // 따라보던 유닛이 쓰러지거나 건물에 들어가면, 곁에 있던 같은 편 유닛을 이어서 본다.
    private bool HandOver()
    {
        // 쓰러진 유닛은 바로 사라질 수 있어, 마지막으로 비춘 자리와 기억해 둔 편으로 찾는다.
        Vector3 from = focus;
        string side = trackedSide;
        if (string.IsNullOrEmpty(side)) return false;
        UnitController near = null;
        float best = 8f * 8f;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u == tracked || u.isDead || !u.isActiveAndEnabled || u.IsStaticUnit || !u.CompareTag(side)) continue;
            float d = (u.transform.position - from).sqrMagnitude;
            if (d < best) { best = d; near = u; }
        }
        tracked = near;
        return near != null;
    }

    public static UnitController Following => instance != null && instance.mode == View.Unit ? instance.tracked : null;

    private static int NextSquad(int team, int from)
    {
        // 지금 가장 큰 분대를 보고 있었다면 그 다음 분대로 넘어간다.
        if (from < 0) from = Largest(team);
        for (int step = 1; step <= BotSquads.COUNT; step++)
        {
            int next = (Mathf.Max(0, from) + step) % BotSquads.COUNT;
            if (BotSquads.Get(team, next).size > 0) return next;
        }
        return -1;
    }

    private static int Largest(int team)
    {
        int best = -1, most = 0;
        for (int i = 0; i < BotSquads.COUNT; i++)
            if (BotSquads.Get(team, i).size > most) { most = BotSquads.Get(team, i).size; best = i; }
        return best;
    }

    private bool fit;                                 // 분대 크기에 맞춰 확대·축소한다
    private static readonly List<Vector3> crowd = new List<Vector3>();

    private static bool MainForce(int team, int pick, out Vector3 where, out float spread)
    {
        where = Vector3.zero;
        spread = 0f;
        int best = pick >= 0 && BotSquads.Get(team, pick).size > 0 ? pick : Largest(team);
        if (best < 0) return false;
        string tag = team == 1 ? "Enemy" : "Player";
        crowd.Clear();
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.botSquad == best && u.CompareTag(tag)) crowd.Add(u.transform.position);
        return Densest(crowd, out where, out spread);
    }

    // 가장 많이 모인 곳의 가운데와 퍼진 정도. 뒤처진 몇 기 때문에 화면이 빈 곳을 비추지 않는다.
    private static bool Densest(List<Vector3> points, out Vector3 where, out float spread)
    {
        where = Vector3.zero;
        spread = 0f;
        int most = 0, seed = -1;
        for (int i = 0; i < points.Count; i++)
        {
            int near = 0;
            foreach (var other in points)
                if ((other - points[i]).sqrMagnitude <= 100f) near++;
            if (near > most) { most = near; seed = i; }
        }
        if (seed < 0) return false;
        foreach (var other in points)
            if ((other - points[seed]).sqrMagnitude <= 100f) where += other;
        where /= most;
        foreach (var other in points)
            if ((other - points[seed]).sqrMagnitude <= 100f) spread = Mathf.Max(spread, (other - where).magnitude);
        return true;
    }

    private Vector3 fight;      // F6으로 보고 있는 싸움터
    private float fightTime = -100f;

    // 서로 가장 많이 얽혀 있는 곳. 보던 싸움이 이어지면 훨씬 큰 싸움이 생기기 전까지 그대로 본다.
    private bool Battle(out Vector3 where)
    {
        where = Vector3.zero;
        int best = 0, held = 0;
        Vector3 top = Vector3.zero, stay = Vector3.zero;
        foreach (var a in UnitController.activeUnits)
        {
            if (a == null || a.isDead || !a.CompareTag("Player")) continue;
            int near = 0;
            foreach (var b in UnitController.activeUnits)
                if (b != null && !b.isDead && b.CompareTag("Enemy") && (a.transform.position - b.transform.position).sqrMagnitude < 100f) near++;
            if (near > best) { best = near; top = a.transform.position; }
            if (near > held && Time.unscaledTime - fightTime < 1f && (a.transform.position - fight).sqrMagnitude < 64f) { held = near; stay = a.transform.position; }
        }
        if (best == 0) return false;
        where = held > 0 && best < held * 1.5f + 1f ? stay : top;
        fight = where;
        fightTime = Time.unscaledTime;
        return true;
    }

    private void Build()
    {
        canvas = Ltk.Canvas(transform, "LtkSpectator", 390);
        for (int team = 0; team < 2; team++)
        {
            var box = Ltk.Box(canvas.transform, 0f, 0f, 330f, 508f, new Color(0.96f, 0.93f, 0.85f, 0.92f));
            box.raycastTarget = false;
            var rect = (RectTransform)box.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(team, 1f);
            rect.anchoredPosition = new Vector2(team == 0 ? 10f : -10f, -130f);
            if (TeamView)
            {
                string tag = team == 0 ? "Player" : "Enemy";
                string[] labels = { SideName(team) + " 합계", "1번 " + LaneMap.Name(LaneMap.MainLane(tag)), "2번 " + LaneMap.Name(LaneMap.MateLane(tag)) };
                for (int i = 0; i < 3; i++)
                {
                    int column = team, choice = i;
                    seatTabs[team * 3 + i] = Ltk.Button(rect, 10f + i * 104f, 10f, 102f, 40f, labels[i], Ltk.Card, Ltk.Ink, () => ChooseSeat(column, choice), 19f);
                }
                PaintTabs(team);
            }
            else
            {
                var head = Ltk.Box(rect, 10f, 10f, 310f, 40f, team == 0 ? Ltk.Blue : Ltk.Red);
                Ltk.Text(head.transform, 8f, 4f, 294f, 32f, SideName(team), 24f, Ltk.Cream, TextAlignmentOptions.Center);
            }
            sideBox[team] = box.gameObject;
            BuildPanel(rect, team);
            BuildTech(team);
        }
        var auto = Ltk.Button(canvas.transform, 0f, 0f, 300f, 44f, "자동 카메라 켜기" + Hotkeys.Key("F3"), Ltk.Gold, Ltk.Ink, ToggleAuto, 20f);
        var place = (RectTransform)auto.transform;
        place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0f);
        place.anchoredPosition = new Vector2(0f, 46f);
        autoLabel = auto.GetComponentInChildren<TextMeshProUGUI>();
        var speed = Ltk.Button(canvas.transform, 0f, 0f, 150f, 44f, PACES[pace], Ltk.Paper, Ltk.Ink, NextPace, 18f);
        var side = (RectTransform)speed.transform;
        side.anchorMin = side.anchorMax = side.pivot = new Vector2(0.5f, 0f);
        side.anchoredPosition = new Vector2(235f, 46f);
        paceLabel = speed.GetComponentInChildren<TextMeshProUGUI>();
        hint = Ltk.Text(canvas.transform, 0f, 0f, 1180f, 30f, "관전   Z·X 거점   C·V 분대   유닛 누르기: 따라보기   F5 전체   F6 싸움   F7 정보창   F8 시야   G 전투력·생산력   U 숨기기   Back 이전",
                        20f, Ltk.Cream, TextAlignmentOptions.Center);
        var at = hint.rectTransform;
        at.anchorMin = at.anchorMax = at.pivot = new Vector2(0.5f, 0f);
        at.anchoredPosition = new Vector2(0f, 10f);

        BuildTouchRow();
        gameObject.AddComponent<SpectatorAids>().Build(canvas.transform);

        var label = Ltk.Box(canvas.transform, 0f, 0f, 220f, 34f, new Color(0.12f, 0.11f, 0.16f, 0.78f));
        label.raycastTarget = false;
        var above = (RectTransform)label.transform;
        above.anchorMin = above.anchorMax = above.pivot = new Vector2(0.5f, 0f);
        above.anchoredPosition = new Vector2(0f, 96f);
        captionBox = label.gameObject;
        captionFade = captionBox.AddComponent<CanvasGroup>();
        captionFade.blocksRaycasts = false;
        caption = Ltk.Text(label.transform, 0f, 3f, 220f, 28f, "", 20f, Ltk.Cream, TextAlignmentOptions.Center);
        captionBox.SetActive(false);

        BuildForecast();
        BuildGraph();

        // 설명 상자는 맨 나중에 만들어 다른 것 위에 그린다.
        var note = Ltk.Box(canvas.transform, 0f, 0f, 380f, 130f, new Color(0.98f, 0.96f, 0.9f, 0.98f));
        note.raycastTarget = false;
        tip = note.gameObject;
        tipText = Ltk.Text(note.transform, 14f, 10f, 352f, 110f, "", 20f, Ltk.Ink, TextAlignmentOptions.TopLeft);
        tipText.enableAutoSizing = true;
        tipText.fontSizeMin = 15f;
        tipText.fontSizeMax = 20f;
        tipText.textWrappingMode = TextWrappingModes.Normal;
        tip.SetActive(false);
    }

    // 터치 화면에는 F5~F8이 없으므로 같은 일을 하는 단추를 아래에 둔다.
    private readonly GameObject[] sideBox = new GameObject[2];
    private GameObject touchRow;

    private void BuildTouchRow()
    {
        var row = Ltk.Area(canvas.transform, 0f, 0f, 492f, 42f);
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0f);
        row.anchoredPosition = new Vector2(0f, 2f);
        touchRow = row.gameObject;
        string[] labels = { "전체", "싸움", "정보창", "시야" };
        for (int i = 0; i < labels.Length; i++)
        {
            int what = i;
            Ltk.Button(row, i * 124f, 0f, 120f, 42f, labels[i], Ltk.Paper, Ltk.Ink, () => Tap(what), 20f);
        }
    }

    private void Tap(int what)
    {
        if (what < 2)
        {
            var wanted = what == 0 ? View.Whole : View.Follow;
            borrowed = direct = false;
            Save();
            mode = mode == wanted ? View.Free : wanted;
        }
        else if (what == 2) { TogglePanels(); Draw(); }
        else FogView.NextView();
    }

    private void TogglePanels()
    {
        panels = !panels;
        PlayerPrefs.SetInt("lt.watch.panels", panels ? 1 : 0);
    }

    private void Draw()
    {
        if (canvas == null) Build();
        for (int team = 0; team < 2; team++)
        {
            Describe(team);
            DrawTech(team);
            sideBox[team].SetActive(panels);
            techBox[team].gameObject.SetActive(panels);
        }
        hint.gameObject.SetActive(!TouchInput.Active);
        touchRow.SetActive(TouchInput.Active);
        ShowAuto();
        ShowCaption();
        ShowForecast();
        DrawGraph();
        ShowTracked();
    }

    private string Name(UnitType type)
    {
        if (names.TryGetValue(type, out var known)) return known;
        var spawn = SpawnManager.I;
        var lists = new[] { spawn.humanicUnits, spawn.demonicUnits, spawn.angelicUnits };
        foreach (var list in lists)
            if (list != null)
                foreach (var data in list)
                    if (data != null) names[data.type] = data.unitName;
        return names.TryGetValue(type, out known) ? known : type.ToString();
    }

    // 정보판: 자원·거점·일꾼·병력·분대는 그림 칸, 병력과 생산 대기열은 초상으로 보여 준다.
    private const int STATS = 6, SQUADS = BotSquads.COUNT, MEMBERS = 7, ROSTER = SQUADS * MEMBERS, QUEUE = 6;
    private readonly TextMeshProUGUI[] squadHead = new TextMeshProUGUI[SQUADS * 2], towerLine = new TextMeshProUGUI[2];
    private readonly Image[] squadBack = new Image[SQUADS * 2];
    private readonly string[] squadTip = new string[SQUADS * 2];
    private static readonly string[] STAT_ICON = { "iron", "oil", "base", "worker", "army", "squad" };
    private static readonly string[] STAT_NAME = { "<b>철</b>\n아래 작은 숫자는 초당 채굴량", "<b>기름</b>\n아래 작은 숫자는 초당 채굴량", "<b>거점</b> (괄호는 중앙)\n누르면 거점을 차례로 봅니다", "<b>일꾼</b> (빗금 뒤는 권장)\n누르면 일꾼을 따라봅니다", "<b>병력</b> (괄호는 대공)\n누르면 주력 분대를 따라봅니다", "<b>분대</b>\n누르면 분대를 차례로 따라봅니다" };
    private readonly TextMeshProUGUI[] stat = new TextMeshProUGUI[STATS * 2], raceLine = new TextMeshProUGUI[2], note = new TextMeshProUGUI[2];
    private readonly Image[] statIcon = new Image[STATS * 2], roster = new Image[ROSTER * 2], queue = new Image[QUEUE * 2];
    private readonly TextMeshProUGUI[] rosterCount = new TextMeshProUGUI[ROSTER * 2], queueTime = new TextMeshProUGUI[QUEUE * 2];
    private readonly string[] rosterTip = new string[ROSTER * 2], queueTip = new string[QUEUE * 2];
    private static readonly System.Collections.Generic.Dictionary<string, Sprite> symbols = new();

    private static Sprite Symbol(string key)
    {
        if (symbols.TryGetValue(key, out var found) && found != null) return found;
        var picture = Resources.Load<Texture2D>("LTArt/Symbols/" + key);
        var made = picture == null ? Ltk.Flat : Sprite.Create(picture, new Rect(0f, 0f, picture.width, picture.height), new Vector2(0.5f, 0.5f), 100f);
        symbols[key] = made;
        return made;
    }

    private static Image Picture(Transform parent, float x, float y, float size)
    {
        var image = Ltk.Box(parent, x, y, size, size, Color.white, false);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private void BuildPanel(RectTransform rect, int team)
    {
        raceLine[team] = Line(rect, 14f, 54f, 302f, 28f, 20f);
        for (int i = 0; i < STATS; i++)
        {
            int k = team * STATS + i;
            float x = 10f + i % 3 * 104f, y = 86f + i / 3 * 52f;
            var tile = Ltk.Box(rect, x, y, 100f, 48f, Ltk.Card);
            tile.raycastTarget = false;
            statIcon[k] = Picture(tile.transform, 3f, 8f, 32f);
            statIcon[k].sprite = Symbol(STAT_ICON[i]);
            stat[k] = Line(tile.transform, 37f, 2f, 61f, 44f, 20f);
            stat[k].alignment = TextAlignmentOptions.Center;
        }
        note[team] = Line(rect, 14f, 192f, 302f, 46f, 18f);
        for (int n = 0; n < SQUADS; n++)
        {
            int k = team * SQUADS + n;
            float y = 240f + n * 66f;
            squadBack[k] = Ltk.Box(rect, 8f, y, 314f, 64f, Ltk.Card);
            squadBack[k].raycastTarget = false;
            squadHead[k] = Line(squadBack[k].transform, 8f, 1f, 300f, 22f, 18f);
            for (int m = 0; m < MEMBERS; m++)
            {
                int slot = team * ROSTER + n * MEMBERS + m;
                roster[slot] = Picture(squadBack[k].transform, 5f + m * 44f, 23f, 40f);
                rosterCount[slot] = Ltk.Text(Badge(roster[slot].transform, 12f, 22f, 28f, 19f), 0f, -2f, 28f, 23f, "", 17f, Ltk.Ink, TextAlignmentOptions.Center);
            }
        }
        towerLine[team] = Line(rect, 14f, 440f, 302f, 24f, 18f);
        Ltk.Text(rect, 10f, 472f, 46f, 26f, "생산", 18f, Ltk.Ink);
        for (int i = 0; i < QUEUE; i++)
        {
            int k = team * QUEUE + i;
            queue[k] = Picture(rect, 60f + i * 43f, 466f, 38f);
            queueTime[k] = Ltk.Text(Badge(queue[k].transform, 10f, 21f, 30f, 21f), 0f, -1f, 30f, 23f, "", 18f, Ltk.Ink, TextAlignmentOptions.Center);
        }
    }

    // 정해진 칸을 넘지 않게, 길면 글자를 줄인다.
    private static TextMeshProUGUI Line(Transform parent, float x, float y, float width, float height, float size)
    {
        var text = Ltk.Text(parent, x, y, width, height, "", size, Ltk.Ink, TextAlignmentOptions.TopLeft);
        text.enableAutoSizing = true;
        text.fontSizeMin = 15f;
        text.fontSizeMax = size;
        return text;
    }

    // 초상 위의 숫자는 바탕을 깔아야 읽힌다.
    private static Transform Badge(Transform parent, float x, float y, float width, float height)
    {
        var box = Ltk.Box(parent, x, y, width, height, new Color(1f, 0.97f, 0.89f, 0.94f));
        box.raycastTarget = false;
        return box.transform;
    }

    private UnitData Data(UnitType type)
    {
        var spawn = SpawnManager.I;
        foreach (var list in new[] { spawn.humanicUnits, spawn.demonicUnits, spawn.angelicUnits })
            if (list != null)
                foreach (var data in list)
                    if (data != null && data.type == type) return data;
        return null;
    }

    private void Describe(int team)
    {
        string tag = team == 0 ? "Player" : "Enemy";
        int seat = Seat(team);
        var mate = TeamView ? TeamMate.Of(tag) : null;
        var race = team == 0 ? GameManager.I.playerRace : GameManager.I.enemyRace;
        string plan = Replay.Playing ? Replay.ArenaTape || team == 1 ? Replay.Plan(team) : "" : Versus.Watching ? "" : team == 0 ? StrategyDirector.PlayerPlanName : StrategyDirector.EnemyPlanName;
        if (mate != null && seat == SECOND) { race = mate.Race; plan = mate.PlanName; }
        bool out1 = TeamOut.Main(tag), out2 = TeamOut.Mate(tag);
        if (seat == FIRST && out1 || seat == SECOND && out2) plan = "탈락";
        raceLine[team].text = mate != null && seat == ALL ? $"<b>{RaceWord(race)} + {RaceWord(mate.Race)}</b>"
            : $"<b>{RaceWord(race)}</b>" + (string.IsNullOrEmpty(plan) ? "" : $" · {plan}");
        var funds = Funds(team, seat);

        var units = UnitController.activeUnits.Where(u => u != null && !u.isDead && u.CompareTag(tag) && !u.IsStaticUnit && Fits(seat, u)).ToList();
        var workers = units.Count(u => UnitKinds.IsWorker(u.unitType));
        var army = units.Where(u => !UnitKinds.IsWorker(u.unitType)).ToList();
        int bases = BaseController.activeBases.Count(b => b != null && b.CompareTag(tag) && Fits(seat, b));
        int hidden = BaseController.activeBases.Where(b => b != null && b.CompareTag(tag)).Sum(b => b.garrisonedUnits.Count(u => u != null && !UnitKinds.IsWorker(u.unitType) && Fits(seat, u)));
        var total = MatchStats.Sides[team];
        int gotIron = total.iron, gotOil = total.oil;
        if (mate != null && seat == FIRST) { gotIron -= mate.MinedIron; gotOil -= mate.MinedOil; }
        else if (mate != null && seat == SECOND) { gotIron = mate.MinedIron; gotOil = mate.MinedOil; }
        var strategy = team == 0 ? FindFirstObjectByType<PlayerBot>()?.Strategy : FindFirstObjectByType<EnemyBot>()?.Strategy;
        int recommended = strategy != null ? WorkerCare.Recommended(tag, strategy.idealWorkerCount) : 0;
        if (mate != null && seat == SECOND) recommended = mate.WantedWorkers;
        else if (mate != null && seat == ALL && recommended > 0) recommended += mate.WantedWorkers;
        int rich = BaseController.activeBases.Count(b => b != null && b.isOutpost && b.CompareTag(tag) && Fits(seat, b) && ConstructionManager.IsCenter(b.transform.position));
        var rate = Income(team, gotIron, gotOil);
        int moving = 0;
        if (seat != SECOND)
            for (int i = 0; i < BotSquads.COUNT; i++) if (BotSquads.Get(team, i).size > 0) moving++;
        if (seat != FIRST && mate != null && army.Any(u => u.mate)) moving++;

        // 상대의 같은 자리보다 앞선 수치는 주황색으로
        var rival = team == 0 ? "Enemy" : "Player";
        var rivalFunds = Funds(1 - team, seat);
        int rivalBases = BaseController.activeBases.Count(b => b != null && b.CompareTag(rival) && Fits(seat, b));
        int rivalWorkers = UnitController.activeUnits.Count(u => u != null && !u.isDead && !u.IsStaticUnit && u.CompareTag(rival) && Fits(seat, u) && UnitKinds.IsWorker(u.unitType));
        int rivalArmy = UnitController.activeUnits.Count(u => u != null && !u.isDead && !u.IsStaticUnit && u.CompareTag(rival) && Fits(seat, u) && !UnitKinds.IsWorker(u.unitType));
        string Lead(int mine, int theirs) => mine > theirs ? $"<color=#C45A00><b>{mine}</b></color>" : $"<b>{mine}</b>";
        int s = team * STATS;
        stat[s].text = $"{Lead(funds.x, rivalFunds.x)}\n<size=80%>+{rate.x:0}/초</size>";
        stat[s + 1].text = $"{Lead(funds.y, rivalFunds.y)}\n<size=80%>+{rate.y:0}/초</size>";
        stat[s + 2].text = Lead(bases, rivalBases) + (rich > 0 ? $" ({rich})" : "");
        stat[s + 3].text = Lead(workers, rivalWorkers) + (recommended > 0 ? $"/{recommended}" : "");
        stat[s + 4].text = $"{Lead(army.Count, rivalArmy)} ({army.Count(u => u.HitsAir)})";
        stat[s + 5].text = $"<b>{moving}</b>";

        int used = SpawnManager.I.UsedPopulation(tag), cap = SpawnManager.I.PopulationCap(tag);
        if (mate != null && seat == SECOND) { used = mate.Used; cap = mate.Cap; }
        else if (mate != null && seat == ALL) { used += mate.Used; cap += mate.Cap; }
        int gone = seat == FIRST ? lost[team] - lostMate[team] : seat == SECOND ? lostMate[team] : Lost(team);
        note[team].text = $"인구 {used}/{cap}   " + (seat == ALL ? $"처치 {Lost(1 - team)}   " : "") + $"손실 {gone}\n" +
                          $"누적 {gotIron}/{gotOil}" + (hidden > 0 ? $"   숨음 {hidden}" : "") + (Watchtower.Owner[0] == team ? "   감시탑 보유" : "");

        for (int i = 0; i < SQUADS; i++)
        {
            int head = team * SQUADS + i;
            groupOf[head] = -1;
            squadBack[head].gameObject.SetActive(true);
            if (mate == null || seat == FIRST)
            {
                var squad = BotSquads.Get(team, i);
                string task = squad.task == BotSquads.Task.Attack ? "공격" : squad.task == BotSquads.Task.Defend ? "구원" :
                              squad.task == BotSquads.Task.Retreat ? "후퇴" : squad.task == BotSquads.Task.Watch ? "감시탑" : "대기";
                string where = squad.target != null ? BaseNames.For(squad.target, team == 0 ? "Player" : "Enemy") : "";
                DrawGroup(team, i, army.Where(u => u.botSquad == i && !u.botTower && !u.mate).ToList(), SquadName(team, i), $"{task} {where}");
                if (ShownSquad(team) == i) squadBack[head].color = Ltk.Gold; // 따라보는 분대
                continue;
            }
            // 합계는 자리별 병력을 한 칸씩, 2번은 그 병력 한 칸만 보여 준다.
            int owner = seat == SECOND ? (i == 0 ? 1 : -1) : i < 2 ? i : -1;
            if (owner < 0)
            {
                squadBack[head].gameObject.SetActive(false);
                squadTip[head] = null;
                for (int m = 0; m < MEMBERS; m++) rosterTip[team * ROSTER + i * MEMBERS + m] = null;
                continue;
            }
            groupOf[head] = owner;
            DrawGroup(team, i, army.Where(u => u.mate == (owner == 1)).ToList(),
                      $"{owner + 1}번 {TeamMate.PlanOf(tag, owner == 1, team == 0 ? StrategyDirector.PlayerPlanName : StrategyDirector.EnemyPlanName)}",
                      owner == 1 ? (mate.Attacking ? "공격" : "집결") : "");
        }
        var guards = army.Where(u => u.botTower).ToList();
        if (Versus.Watching && !(Replay.Playing && Replay.ArenaTape)) towerLine[team].text = NetMirror.Rest(team).Length > 0 ? "<b>그 밖</b>  " + NetMirror.Rest(team) : "";
        else towerLine[team].text = guards.Count == 0 ? "" : "<b>감시탑 분견대</b>  " + string.Join(", ", guards.GroupBy(u => u.unitType).Select(g => $"{Name(g.Key)} {g.Count()}"));

        // 생산: 1번은 대기열, 2번은 만들고 있는 하나. 합계는 끝 칸에 2번 것을 붙인다.
        var orders = SpawnManager.I.Orders(tag);
        var making = mate != null && seat != FIRST ? mate.Making : null;
        int mine = seat == SECOND ? 0 : Mathf.Min(orders.Count, making != null ? QUEUE - 1 : QUEUE);
        for (int i = 0; i < QUEUE; i++)
        {
            int k = team * QUEUE + i;
            bool theirs = making != null && i == mine;
            bool show = i < mine || theirs;
            queue[k].gameObject.SetActive(show);
            queueTip[k] = null;
            if (!show) continue;
            var data = theirs ? making : orders[i].data;
            float remaining = theirs ? mate.Left : orders[i].remaining;
            bool running = theirs || i == 0;
            var face = data.icon;
            queue[k].sprite = face != null ? face : Ltk.Flat;
            queue[k].color = face == null ? (Color)Ltk.Shade : new Color(1f, 1f, 1f, running ? 1f : 0.55f);
            queueTime[k].transform.parent.gameObject.SetActive(running);
            queueTime[k].text = running ? $"<b>{Mathf.CeilToInt(remaining)}</b>" : "";
            queueTip[k] = $"<b>{Name(data.type)}</b>{(mate != null && seat == ALL ? theirs ? " (2번)" : " (1번)" : "")}\n" + (running ? $"{Mathf.CeilToInt(remaining)}초 뒤 나옵니다" : "대기 중");
        }
    }

    private static string SquadName(int team, int index) => Versus.Watching && !(Replay.Playing && Replay.ArenaTape) ? NetMirror.SquadName(team, index) : BotSquads.Names[index];

    // 분대 한 칸: 할 일과 구성원. 구성원은 종류별 초상과 수로 보여 준다.
    private void DrawGroup(int team, int index, List<UnitController> members, string title, string doing)
    {
        int head = team * SQUADS + index;
        float strength = 0f;
        foreach (var u in members)
            if (ArmyPower.Counts(u)) strength += ArmyPower.Of(u, 0f);
        squadHead[head].text = members.Count > 0 ? $"<b>{title}</b> {members.Count}({strength:0})" + (doing.Length > 0 ? $": {doing}" : "") : $"<b>{title}</b> 없음";
        squadBack[head].color = Ltk.Card;

        var groups = members.GroupBy(u => u.unitType).OrderByDescending(g => g.Count()).ToList();
        squadTip[head] = members.Count == 0 ? null : $"<b>{title}</b> {members.Count}기 · 남은 체력 {Mathf.RoundToInt(100f * members.Sum(u => u.currentHP) / Mathf.Max(1f, members.Sum(u => u.maxHP)))}%\n" +
                         string.Join(", ", groups.Select(g => $"{Name(g.Key)} {g.Count()}")) + "\n누르면 따라봅니다";
        for (int m = 0; m < MEMBERS; m++)
        {
            int k = team * ROSTER + index * MEMBERS + m;
            bool rest = m == MEMBERS - 1 && groups.Count > MEMBERS;
            bool show = m < groups.Count;
            roster[k].gameObject.SetActive(show);
            rosterTip[k] = null;
            if (!show) continue;
            var data = Data(groups[m].Key);
            Sprite face = groups[m].First().LinkedData?.icon;
            if (face == null) face = data != null ? data.icon : null;
            rosterType[k] = groups[m].Key;
            roster[k].sprite = rest || face == null ? Ltk.Flat : face;
            roster[k].color = rest || face == null ? (Color)Ltk.Shade : Color.white;
            int count = rest ? groups.Skip(m).Sum(g => g.Count()) : groups[m].Count();
            rosterCount[k].text = rest ? $"+{count}" : $"<b>{count}</b>";
            rosterTip[k] = rest ? "<b>그 밖의 구성원</b>\n" + string.Join(", ", groups.Skip(m).Select(g => $"{Name(g.Key)} {g.Count()}"))
                                : $"<b>{Name(groups[m].Key)}</b> ({title})\n{count}기 · 누르면 따라봅니다";
        }
    }

    // 지금 따라보는 분대의 번호. 분대를 보고 있지 않으면 -1
    private int ShownSquad(int team)
    {
        if (mode != (team == 0 ? View.MyMain : View.EnemyMain)) return -1;
        int pick = squadPick[team];
        return pick >= 0 && BotSquads.Get(team, pick).size > 0 ? pick : Largest(team);
    }

    // 따라보는 분대의 구성원인가. 전장에 고리를 그릴 때 쓴다.
    public static bool InShownSquad(UnitController u)
    {
        if (instance == null || !Active || u.botSquad < 0 || u.botTower) return false;
        return instance.ShownSquad(u.CompareTag("Enemy") ? 1 : 0) == u.botSquad;
    }

    private void ShowSquad(int team, int index)
    {
        if (BotSquads.Get(team, index).size <= 0) return;
        borrowed = direct = false;
        squadPick[team] = index;
        fit = true;
        mode = team == 0 ? View.MyMain : View.EnemyMain;
        size = Mathf.Min(size, 16f);
        timer = 0f; // 고른 칸의 색을 바로 바꾼다
    }

    // 그림 칸에 마우스를 올리면 무엇인지 알려 준다.
    private bool PanelTip(out string words, out int team)
    {
        words = null; team = 0;
        if (!panels) return false;
        for (int k = 0; k < STATS * 2; k++)
            if (Over(statIcon[k]) || Over(stat[k])) { words = STAT_NAME[k % STATS]; team = k / STATS; return true; }
        for (int k = 0; k < ROSTER * 2; k++)
            if (rosterTip[k] != null && Over(roster[k])) { words = rosterTip[k]; team = k / ROSTER; return true; }
        for (int k = 0; k < QUEUE * 2; k++)
            if (queueTip[k] != null && Over(queue[k])) { words = queueTip[k]; team = k / QUEUE; return true; }
        for (int k = 0; k < SQUADS * 2; k++)
            if (squadTip[k] != null && Over(squadHead[k])) { words = squadTip[k]; team = k / SQUADS; return true; }
        return false;
    }

    private static bool Over(Graphic shape) => shape != null && shape.gameObject.activeInHierarchy &&
        RectTransformUtility.RectangleContainsScreenPoint(shape.rectTransform, Input.mousePosition, null);

    // 분대가 어디로 가는지 화살표(선)로 보여 준다.
    private void DrawArrows()
    {
        for (int i = 0; i < arrows.Length; i++)
        {
            int team = i / BotSquads.COUNT, index = i % BotSquads.COUNT;
            var squad = BotSquads.Get(team, index);
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.botSquad == index && u.CompareTag(team == 1 ? "Enemy" : "Player")) { sum += u.transform.position; n++; }
            bool show = panels && n > 0 && squad.target != null && squad.task != BotSquads.Task.Hold && squad.task != BotSquads.Task.Watch;
            if (arrows[i] == null)
            {
                if (!show) continue;
                var line = new GameObject("SquadArrow", typeof(LineRenderer)).GetComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.material = new Material(Shader.Find("Sprites/Default"));
                line.sortingOrder = 50;
                line.positionCount = 2;
                Color color = team == 0 ? Ltk.Blue : Ltk.Red;
                color.a = 0.6f;
                line.startColor = line.endColor = color;
                arrows[i] = line;
            }
            arrows[i].enabled = show;
            if (!show) continue;
            arrows[i].startWidth = 0.8f;
            arrows[i].endWidth = 0.1f;
            arrows[i].SetPosition(0, sum / n);
            arrows[i].SetPosition(1, squad.target.transform.position);
        }
    }
}
