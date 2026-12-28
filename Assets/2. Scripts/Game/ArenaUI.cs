using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 봇 대 봇 화면: 로비의 자리 설정 판(전략은 고르지 않고 항상 무작위)과, 경기 중 위쪽의 대결 현황판.
public class ArenaUI : MonoBehaviour
{
    private Canvas canvas;
    private RectTransform lobby, score;
    private string shown = "";
    private float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[ArenaUI]", typeof(ArenaUI));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Start()
    {
        canvas = Ltk.Canvas(transform, "LtkArena", 400);
        stats = gameObject.AddComponent<StatsUI>();
        LoadChoices();
        // VS 화면의 오른쪽 설정 창. 1920x1080 배치의 오른쪽에 둔다.
        lobby = Ltk.Area(canvas.transform, 0f, 0f, 440f, 880f);
        lobby.anchorMin = lobby.anchorMax = lobby.pivot = new Vector2(0.5f, 0.5f);
        lobby.anchoredPosition = new Vector2(720f, 0f);
        instance = this;
        score = Ltk.Area(canvas.transform, 0f, 0f, 820f, 44f);
        score.anchorMin = score.anchorMax = score.pivot = new Vector2(0.5f, 1f);
        score.anchoredPosition = new Vector2(0f, -64f);
    }

    private static ArenaUI instance;
    public static void OpenRecords() { if (instance != null && instance.canvas != null) instance.ShowRecords(); }
    public static void OpenArchive() { if (instance != null && instance.canvas != null) instance.stats.Show(instance.canvas); }

    public static void Redraw() { if (instance != null) instance.shown = ""; }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || canvas == null || Ltk.Font == null) return;
        timer -= Time.unscaledDeltaTime;
        bool inLobby = !game.isGameStarted;
        if (net >= 0 && (Versus.Room == null || Versus.Room.Revealed)) HideRecords(); // 시작하면 닫는다
        if (records != null && (Input.GetKeyDown(KeyCode.Escape) && net < 0 || !inLobby)) HideRecords();
        if (stats.Open && (Input.GetKeyDown(KeyCode.Escape) || !inLobby)) stats.Hide();
        bool watching = !inLobby && Arena.Enabled && (Arena.Running || Arena.Played > 0);
        bool solo = LobbyUI.Current == LobbyUI.Screens.Solo;
        bool setting = inLobby && (solo || LobbyUI.Current == LobbyUI.Screens.Watch) && !(Arena.HasNext && Arena.Played > 0);
        lobby.gameObject.SetActive(setting);
        string page = $"lobby|{solo}|{Challenge.Current}|{Practice.Current}";
        if (!setting) shown = shown.StartsWith("lobby") ? "" : shown;
        // 결과 창 위의 단추와 겹치므로 결과가 펼쳐진 동안은 감춘다.
        score.gameObject.SetActive(watching && !GameSettings.WindowOpen && !GameHUD.ResultOpen);
        if (inLobby) { if (setting && shown != page) { DrawLobby(); shown = page; } return; }
        if (watching && timer <= 0f) { timer = 0.5f; DrawScore(); }
    }

    private static bool loaded;

    // 로비에서 고른 봇 대 봇 설정은 게임을 껐다 켜도 남는다.
    private static void LoadChoices()
    {
        if (loaded) return;
        loaded = true;
        Arena.Enabled = PlayerPrefs.GetInt("lt.arena", 0) == 1;
        Arena.MyRace = Mathf.Clamp(PlayerPrefs.GetInt("lt.arena.myrace", -1), -1, 2);
        Arena.EnemyRace = Mathf.Clamp(PlayerPrefs.GetInt("lt.arena.race", -1), -1, 2);
        Arena.SoloRace = Mathf.Clamp(PlayerPrefs.GetInt("lt.solo.race", -1), -1, 2);
        Arena.Games = Mathf.Max(1, PlayerPrefs.GetInt("lt.arena.games", 1));
        Arena.Speed = Mathf.Clamp(PlayerPrefs.GetFloat("lt.arena.speed", 4f), 1f, 10f);
        for (int t = 0; t < 2; t++)
        {
            Arena.Levels[t] = (Difficulty.Level)Mathf.Clamp(PlayerPrefs.GetInt("lt.arena.level" + t, 1), 0, 2);
            Arena.MateRace[t] = Mathf.Clamp(PlayerPrefs.GetInt("lt.mate.race" + t, -1), -1, 2);
            Arena.MateLevels[t] = (Difficulty.Level)Mathf.Clamp(PlayerPrefs.GetInt("lt.mate.level" + t, 1), 0, 2);
        }
    }

    private static void SaveChoices()
    {
        PlayerPrefs.SetInt("lt.arena", Arena.Enabled ? 1 : 0);
        PlayerPrefs.SetInt("lt.arena.myrace", Arena.MyRace);
        PlayerPrefs.SetInt("lt.arena.race", Arena.EnemyRace);
        PlayerPrefs.SetInt("lt.solo.race", Arena.SoloRace);
        PlayerPrefs.SetInt("lt.arena.games", Arena.Games);
        PlayerPrefs.SetFloat("lt.arena.speed", Arena.Speed);
        for (int t = 0; t < 2; t++)
        {
            PlayerPrefs.SetInt("lt.arena.level" + t, (int)Arena.Levels[t]);
            PlayerPrefs.SetInt("lt.mate.race" + t, Arena.MateRace[t]);
            PlayerPrefs.SetInt("lt.mate.level" + t, (int)Arena.MateLevels[t]);
        }
        PlayerPrefs.Save();
    }

    private RectTransform records;
    private StatsUI stats;

    // 지금까지의 경기 기록으로 만든 전략별 승률표
    private void ShowRecords()
    {
        HideRecords();
        GameSettings.MenuOpen = true;
        var dim = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color(0.08f, 0.07f, 0.1f, 0.75f), false);
        records = (RectTransform)dim.transform;
        records.anchorMin = Vector2.zero; records.anchorMax = Vector2.one;
        records.pivot = new Vector2(0.5f, 0.5f);
        records.anchoredPosition = records.sizeDelta = Vector2.zero;

        var window = (RectTransform)Ltk.Box(records, 0f, 0f, 1400f, 800f, Ltk.Paper).transform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        Ltk.Text(window, 30f, 18f, 600f, 50f, "전략 전적표", 36f, Ltk.Ink);
        Ltk.Button(window, 1220f, 20f, 150f, 50f, "닫기", Ltk.Card, Ltk.Ink, HideRecords);

        var table = StrategyRecords.Read(MatchLog.FilePath);
        var races = new[] { StrategyBook.Humanic, StrategyBook.Demonic, StrategyBook.Angelic };
        string[] names = { "휴머닉", "데모닉", "엔젤릭" };
        Color[] colors = { Ltk.Blue, Ltk.Red, Ltk.Orange };
        for (int r = 0; r < 3; r++)
        {
            float x = 30f + r * 453f;
            var head = Ltk.Box(window, x, 88f, 440f, 46f, colors[r]);
            Ltk.Text(head.transform, 8f, 6f, 424f, 34f, names[r], 24f, Ltk.Cream, TextAlignmentOptions.Center);
            for (int i = 0; i < races[r].Length; i++)
            {
                var plan = races[r][i];
                table.TryGetValue(plan.name, out var record);
                var card = Ltk.Box(window, x, 140f + i * 61f, 440f, 58f, Ltk.Card).transform;
                Ltk.Text(card, 14f, 2f, 270f, 30f, plan.name, 24f, Ltk.Ink);
                Ltk.Text(card, 276f, 2f, 150f, 30f, record.Games > 0 ? $"{record.wins}승 {record.losses}패" : "기록 없음", 20f, Ltk.Purple, TextAlignmentOptions.Right);
                Ltk.Box(card, 14f, 36f, 330f, 16f, Ltk.Shade);
                if (record.wins > 0) Ltk.Box(card, 14f, 36f, Mathf.Max(30f, 330f * record.Rate), 16f, record.Rate >= 0.5f ? Ltk.Green : Ltk.Red);
                Ltk.Text(card, 352f, 30f, 74f, 26f, record.Games > 0 ? $"{Mathf.RoundToInt(record.Rate * 100f)}%" : "-", 20f, Ltk.Ink, TextAlignmentOptions.Right);
            }
        }
        Ltk.Text(window, 30f, 762f, 1340f, 28f, "이 컴퓨터에서 끝까지 치른 경기만 셉니다. 봇 대 봇으로 여러 판 돌리면 금방 쌓입니다.", 20f, Ltk.Ink, TextAlignmentOptions.Center);
    }

    private void HideRecords()
    {
        if (records == null) return;
        Destroy(records.gameObject);
        records = null;
        net = -1;
        GameSettings.MenuOpen = false;
    }

    private static Color FinisherColor(string finisher) =>
        finisher == "속결" || finisher == "사냥" ? Ltk.Red : finisher == "성장" ? Ltk.Blue : finisher == "균형" ? Ltk.Green : finisher == "한 방" ? Ltk.Orange : finisher == "조이기" ? Ltk.Green : Ltk.Purple;

    // 자리: 0 = 내 편 본진, 1 = 내 편 팀원, 2 = 적 본진, 3 = 적 팀원. 팀원 자리는 2대2에만 있다.
    private int seat;
    private bool direct; // 직접 플레이 화면의 2대2 설정 창(내 자리는 사람이라 빼고 보여 준다)
    private int net = -1; // 온라인 대기실에서 설정 중인 BOT 자리(1~3). 아니면 -1

    private static string SeatName(int s) => !LaneMap.Team ? Sides.Color(s / 2) : Sides.Color(s / 2) + (LaneMap.Top(s < 2 ? "Player" : "Enemy", s % 2 == 1) ? " 위" : " 아래");
    // 2대2에서 i번째 칸에 놓을 자리: 편마다 위쪽 자리가 먼저다.
    private static int Ordered(int i) => !LaneMap.Team ? i : i / 2 * 2 + (LaneMap.Top(i < 2 ? "Player" : "Enemy", false) == (i % 2 == 0) ? 0 : 1);
    private Difficulty.Level LevelOf(int s) => net >= 0 ? NetBots.Level[net] : s % 2 == 1 ? Arena.MateLevels[s / 2] : direct ? Difficulty.Current : Arena.Levels[s / 2];
    private int RaceOf(int s) => net >= 0 ? NetBots.Race[net] : s % 2 == 1 ? Arena.MateRace[s / 2] : s == 0 ? Arena.MyRace : direct ? Arena.DirectEnemy : Arena.EnemyRace;

    private void SetLevel(Difficulty.Level value)
    {
        if (net >= 0) NetBots.Level[net] = value;
        else if (seat % 2 == 1) Arena.MateLevels[seat / 2] = value;
        else if (direct) { Difficulty.Current = value; PlayerPrefs.SetInt("lt.difficulty", (int)value); }
        else Arena.Levels[seat / 2] = value;
    }

    private void SetRace(int value)
    {
        if (net >= 0) NetBots.Race[net] = value;
        else if (seat % 2 == 1) Arena.MateRace[seat / 2] = value;
        else if (seat == 0) Arena.MyRace = value;
        else if (direct) { Arena.DirectEnemy = value; PlayerPrefs.SetInt("lt.enemy", value); }
        else Arena.EnemyRace = value;
    }

    // 온라인 대기실: 방장이 BOT 자리 하나의 종족·난이도를 고른다.
    public static void OpenNetSeat(int botSeat)
    {
        if (instance == null || instance.canvas == null) return;
        instance.HideRecords();
        NetBots.Load();
        instance.net = botSeat;
        instance.direct = true;
        instance.DrawSeats();
    }

    // Esc로 닫는다. 닫은 것이 있으면 참(대기실이 함께 닫히지 않게).
    public static bool CloseNetSeat()
    {
        if (instance == null || instance.net < 0) return false;
        instance.HideRecords();
        return true;
    }

    private void DrawSeats()
    {
        if (records != null) Destroy(records.gameObject);
        GameSettings.MenuOpen = true;
        var dim = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color(0.08f, 0.07f, 0.1f, 0.75f), false);
        records = (RectTransform)dim.transform;
        records.anchorMin = Vector2.zero; records.anchorMax = Vector2.one;
        records.pivot = new Vector2(0.5f, 0.5f);
        records.anchoredPosition = records.sizeDelta = Vector2.zero;
        var window = (RectTransform)Ltk.Box(records, 0f, 0f, 556f, 300f, Ltk.Paper).transform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        DrawChoices(window);
        Ltk.Button(window, 178f, 226f, 200f, 52f, "확인", Ltk.Gold, Ltk.Ink, HideRecords, 26f);
    }

    private void DrawLobby()
    {
        SaveChoices(); // 고를 때마다 다시 그리므로 여기서 저장한다
        direct = LobbyUI.Current == LobbyUI.Screens.Solo;
        if (direct) { DrawSolo(); return; }
        Ltk.Clear(lobby);
        if (!LaneMap.Team && seat % 2 == 1) seat--;
        var panel = Ltk.Box(lobby, 0f, 0f, 440f, 880f, Ltk.Paper).transform;
        Ltk.Text(panel, 10f, 12f, 420f, 44f, "BOT 대 BOT", 32f, Ltk.Ink, TextAlignmentOptions.Center);
        if (LaneMap.Team)
        {
            // 2대2는 자리 넷을 탭으로 골라 하나씩 정한다.
            for (int i = 0; i < 4; i++)
            {
                int s = Ordered(i);
                Ltk.Button(panel, 10f + i % 2 * 213f, 62f + i / 2 * 66f, 207f, 58f, $"{SeatName(s)} · {Difficulty.Name(LevelOf(s))}",
                           seat == s ? (s < 2 ? Ltk.Blue : Ltk.Red) : Ltk.Card, seat == s ? Ltk.Cream : Ltk.Ink,
                           () => { seat = s; DrawLobby(); }, 20f);
            }
            SideChoice(panel, seat, 200f);
        }
        else
        {
            SideChoice(panel, 0, 60f);
            SideChoice(panel, 2, 206f);
        }
        Ltk.Text(panel, 14f, 352f, 412f, 30f, "판 수", 24f, Ltk.Ink);
        int[] games = { 1, 5, 10, 30 };
        for (int i = 0; i < games.Length; i++)
        {
            int value = games[i];
            Ltk.Button(panel, 10f + i * 106f, 386f, 100f, 48f, value + "판", Arena.Games == value ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { Arena.Games = value; DrawLobby(); }, 22f);
        }
        Ltk.Text(panel, 14f, 440f, 412f, 30f, "배속", 24f, Ltk.Ink);
        for (int i = 0; i < 4; i++)
        {
            float value = 1 << i;
            Ltk.Button(panel, 10f + i * 106f, 474f, 100f, 48f, value + "배", Mathf.Approximately(Arena.Speed, value) ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { Arena.Speed = value; DrawLobby(); }, 22f);
        }
        Ltk.Button(panel, 10f, 538f, 420f, 52f, LaneMap.Team ? "맵: 2대2" : "맵: 1대1", LaneMap.Team ? Ltk.Gold : Ltk.Card, Ltk.Ink, LobbyUI.ToggleMap, 24f);
        Ltk.Button(panel, 10f, 598f, 207f, 52f, "편 바꾸기", Ltk.Card, Ltk.Ink, LobbyUI.SwapSides, 22f);
        Ltk.Button(panel, 223f, 598f, 207f, 52f, "종족 무작위", Ltk.Card, Ltk.Ink, LobbyUI.Randomize, 22f);
        Ltk.Button(panel, 10f, 670f, 420f, 92f, "관전 시작", Ltk.Gold, Ltk.Ink, LobbyUI.StartWatch, 36f);
        Ltk.Button(panel, 10f, 772f, 420f, 56f, "← 뒤로", Ltk.Card, Ltk.Ink, () => LobbyUI.Back(), 26f);
        Ltk.Text(panel, 10f, 838f, 420f, 32f, "BOT의 전략은 항상 무작위입니다", 20f, Ltk.Purple, TextAlignmentOptions.Center);
    }

    // 플레이어 대 BOT: 내 종족과 BOT의 종족·난이도. 2대2는 BOT 세 자리를 탭으로 고른다.
    private void DrawSolo()
    {
        Ltk.Clear(lobby);
        bool special = Practice.Active || Challenge.Active;
        var panel = Ltk.Box(lobby, 0f, 0f, 440f, 880f, Ltk.Paper).transform;
        string title = Practice.Active ? "튜토리얼 · " + Practice.Name : Challenge.Active ? "도전 · " + Challenge.Name : "플레이어 대 BOT";
        Ltk.Text(panel, 10f, 12f, 420f, 44f, title, 32f, Ltk.Ink, TextAlignmentOptions.Center);
        if (special) Ltk.Text(panel, 14f, 56f, 412f, 66f, Practice.Active ? Practice.All[Practice.Current].about : Challenge.All[Challenge.Current].Both, 20f, Ltk.Ink, TextAlignmentOptions.Center);

        Ltk.Text(panel, 14f, 126f, 412f, 30f, LaneMap.Team ? $"내 종족 ({LaneMap.Name(LaneMap.MainLane("Player"))} 왕성)" : "내 종족", 24f, Ltk.Blue);
        RaceRow(panel, 160f, Arena.SoloRace, value => { Arena.SoloRace = value; DrawLobby(); });

        float y = 222f;
        if (LaneMap.Team)
        {
            if (seat < 1) seat = 1;
            for (int i = 1; i < 4; i++)
            {
                int s = i == 1 ? 1 : Ordered(i);
                string who = SeatName(s) + " BOT";
                Ltk.Button(panel, 10f + (i - 1) * 142f, y, 136f, 54f, who, seat == s ? (s < 2 ? Ltk.Blue : Ltk.Red) : Ltk.Card, seat == s ? Ltk.Cream : Ltk.Ink,
                           () => { seat = s; DrawLobby(); }, 22f);
            }
            y += 62f;
        }
        else seat = 2; // 상대 BOT
        Ltk.Text(panel, 14f, y, 412f, 30f, LaneMap.Team ? SeatName(seat) + (seat == 1 ? " BOT (팀원)" : " BOT") : Sides.Color(1) + " BOT", 24f, seat < 2 ? Ltk.Blue : Ltk.Red);
        if (Challenge.EnemyRace >= 0) Ltk.Text(panel, 14f, y + 34f, 412f, 48f, $"상대 {Challenge.StageName} ({Challenge.Stage + 1}/3)", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        else RaceRow(panel, y + 34f, RaceOf(seat), value => { SetRace(value); DrawLobby(); });
        if (Practice.Active) Ltk.Text(panel, 14f, y + 88f, 412f, 48f, "적은 먼저 공격하지 않습니다", 22f, Ltk.Purple, TextAlignmentOptions.Center);
        else if (Challenge.EasyEnemy) Ltk.Text(panel, 14f, y + 88f, 412f, 48f, "난이도는 쉬움으로 고정입니다", 22f, Ltk.Purple, TextAlignmentOptions.Center);
        else for (int i = 0; i < 3; i++)
        {
            var level = (Difficulty.Level)i;
            Ltk.Button(panel, 10f + i * 142f, y + 88f, 136f, 48f, Difficulty.Name(level), LevelOf(seat) == level ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { SetLevel(level); DrawLobby(); }, 22f);
        }

        if (!special)
            Ltk.Button(panel, 10f, 450f, 420f, 56f, LaneMap.Team ? "맵: 2대2" : "맵: 1대1", LaneMap.Team ? Ltk.Gold : Ltk.Card, Ltk.Ink, LobbyUI.ToggleMap, 24f);
        if (LaneMap.Team) Ltk.Text(panel, 14f, 516f, 412f, 140f, "위·아래 왕성 중 내 자리는 판마다 무작위이고 아군 BOT과 자원은 따로입니다. 업그레이드는 함께 씁니다. 왕성 둘이 모두 무너지면 집니다.", 20f, Ltk.Ink);
        Ltk.Button(panel, 10f, 670f, 420f, 92f, "게임 시작", Ltk.Gold, Ltk.Ink, LobbyUI.StartSolo, 36f);
        Ltk.Button(panel, 10f, 772f, 420f, 56f, "← 뒤로", Ltk.Card, Ltk.Ink, () => LobbyUI.Back(), 26f);
        if (!Practice.Active) Ltk.Text(panel, 10f, 838f, 420f, 32f, "BOT의 전략은 항상 무작위입니다", 20f, Ltk.Purple, TextAlignmentOptions.Center);
    }

    private static void RaceRow(Transform panel, float y, int chosen, System.Action<int> pick)
    {
        string[] races = { "무작위", "휴머닉", "데모닉", "엔젤릭" };
        for (int i = 0; i < 4; i++)
        {
            int value = i - 1;
            Ltk.Button(panel, 10f + i * 106f, y, 100f, 48f, races[i], chosen == value ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => pick(value), 22f);
        }
    }

    // 한 자리의 종족 네 칸과 난이도 세 칸
    private void SideChoice(Transform panel, int s, float y)
    {
        Ltk.Text(panel, 14f, y, 412f, 30f, SeatName(s), 24f, s < 2 ? Ltk.Blue : Ltk.Red);
        string[] races = { "무작위", "휴머닉", "데모닉", "엔젤릭" };
        for (int i = 0; i < 4; i++)
        {
            int value = i - 1;
            Ltk.Button(panel, 10f + i * 106f, y + 34f, 100f, 48f, races[i], RaceOf(s) == value ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { seat = s; SetRace(value); Redrawn(); }, 22f);
        }
        for (int i = 0; i < 3; i++)
        {
            var level = (Difficulty.Level)i;
            Ltk.Button(panel, 10f + i * 142f, y + 88f, 136f, 48f, Difficulty.Name(level), LevelOf(s) == level ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { seat = s; SetLevel(level); Redrawn(); }, 22f);
        }
    }

    private void Redrawn()
    {
        if (net >= 0) { NetBots.Save(); DrawSeats(); }
        else DrawLobby();
    }

    private void DrawChoices(Transform panel)
    {
        if (net < 0 && !LaneMap.Team && seat % 2 == 1) seat--;
        // 세 종족의 이름을 한 칸에 쌓으면 글자가 겹친다. 자리를 탭으로 고르고 종족은 열로 나눈다.
        int first = direct ? 1 : 0, step = LaneMap.Team ? 1 : 2, count = direct ? 3 : LaneMap.Team ? 4 : 2;
        float width = 532f / count;
        if (net >= 0)
        {
            count = 0;
            var room = Versus.Room; // 2대2는 대기실처럼 위·아래로 부른다
            string who = Sides.Color(net % 2) + " 팀" + (room != null && room.TeamGame ? room.SeatTop(net) ? " 위" : " 아래" : "") + " BOT";
            Ltk.Text(panel, 12f, 16f, 532f, 36f, who, 26f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        for (int i = 0; i < count; i++)
        {
            int s = !LaneMap.Team ? first + i * step : !direct ? Ordered(i) : i == 0 ? 1 : Ordered(i + 1);
            string label = direct ? LaneMap.Team ? SeatName(s) + " BOT" : Sides.Color(1) + " BOT" : SeatName(s);
            Ltk.Button(panel, 12f + i * width, 14f, width - 6f, 40f, $"{label} {Difficulty.Name(LevelOf(s))}",
                       seat == s ? (s < 2 ? Ltk.Blue : Ltk.Red) : Ltk.Card, seat == s ? Ltk.Cream : Ltk.Ink,
                       () => { seat = s; Redrawn(); }, 20f);
        }
        Ltk.Text(panel, 12f, 72f, 122f, 34f, "난이도", 20f, Ltk.Ink);
        for (int i = 0; i < 3; i++)
        {
            var level = (Difficulty.Level)i;
            Ltk.Button(panel, 140f + i * 135f, 70f, 129f, 38f, Difficulty.Name(level), LevelOf(seat) == level ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { SetLevel(level); Redrawn(); }, 20f);
        }
        Ltk.Text(panel, 12f, 122f, 76f, 34f, "종족", 20f, Ltk.Ink);
        string[] races = { net >= 0 && Seats.IsMate(net) ? "편 종족" : "무작위", "휴머닉", "데모닉", "엔젤릭" };
        for (int i = 0; i < 4; i++)
        {
            int value = i - 1;
            Ltk.Button(panel, 94f + i * 113f, 120f, 107f, 36f, races[i], RaceOf(seat) == value ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { SetRace(value); Redrawn(); }, 19f);
        }
        Ltk.Text(panel, 12f, 170f, 532f, 34f, "BOT의 전략은 항상 무작위입니다", 20f, Ltk.Purple, TextAlignmentOptions.Center);
    }

    private void DrawScore()
    {
        int phase = StrategyBook.PhaseAt(SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f);
        bool team = LaneMap.Team && TeamMate.Of("Player") != null;
        string mine = StrategyDirector.PlayerPlanName, theirs = StrategyDirector.EnemyPlanName, mineMate = "", theirsMate = "";
        if (team)
        {
            mineMate = TeamMate.PlanOf("Player", true, "");
            theirsMate = TeamMate.PlanOf("Enemy", true, "");
            mine = TeamMate.PlanOf("Player", false, mine);
            theirs = TeamMate.PlanOf("Enemy", false, theirs);
        }
        string key = $"{mine}|{theirs}|{mineMate}|{theirsMate}|{phase}|{Arena.MyWins}|{Arena.EnemyWins}|{Arena.Played}|{Arena.Games}";
        if (shown == key) return;
        shown = key;
        Ltk.Clear(score);
        // 2대2는 편마다 두 자리의 전략을 한 줄에 나란히 적는다(양옆 정보판 사이에 들어가는 폭).
        float card = team ? 528f : 330f, wide = card * 2f + 160f;
        score.sizeDelta = new Vector2(wide, 44f);
        Side(0f, card, Sides.Team(0), mine, mineMate, Ltk.Blue, phase);
        Side(card + 160f, card, Sides.Team(1), theirs, theirsMate, Ltk.Red, phase);
        var middle = Ltk.Box(score, card + 6f, 0f, 148f, 44f, Ltk.Paper).transform;
        Ltk.Text(middle, 4f, 6f, 70f, 32f, $"{Arena.MyWins} : {Arena.EnemyWins}", 26f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(middle, 76f, 8f, 68f, 28f, $"{Arena.Played}/{Arena.Games}판", 18f, Ltk.Purple, TextAlignmentOptions.Center);
    }

    // 전장을 가리지 않도록 한 줄로 보여준다.
    private void Side(float x, float width, string who, string plan, string mate, Color color, int phase)
    {
        string[] names = { "초반", "중반", "후반" };
        var card = Ltk.Box(score, x, 0f, width, 44f, color).transform;
        Ltk.Text(card, 10f, 9f, 50f, 28f, who, 18f, Ltk.Cream);
        if (mate.Length == 0) Ltk.Text(card, 64f, 6f, 190f, 32f, plan, 24f, Ltk.Cream);
        else
        {
            Ltk.Text(card, 62f, 6f, 194f, 32f, "1 " + plan, 20f, Ltk.Cream);
            Ltk.Text(card, 260f, 6f, 194f, 32f, "2 " + mate, 20f, Ltk.Cream);
        }
        var step = Ltk.Box(card, width - 72f, 8f, 64f, 28f, Ltk.Gold);
        Ltk.Text(step.transform, 2f, 2f, 60f, 24f, names[Mathf.Clamp(phase, 0, 2)], 16f, Ltk.Ink, TextAlignmentOptions.Center);
    }
}
