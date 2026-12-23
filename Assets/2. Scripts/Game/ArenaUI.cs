using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 봇 대 봇 화면: 로비 왼쪽의 전략 고르기 판과, 경기 중 위쪽의 대결 현황판.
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
        lobby = Ltk.Area(canvas.transform, 682f, 100f, 556f, 800f);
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
        if (records != null && (Input.GetKeyDown(KeyCode.Escape) || !inLobby)) HideRecords();
        if (stats.Open && (Input.GetKeyDown(KeyCode.Escape) || !inLobby)) stats.Hide();
        bool watching = !inLobby && Arena.Enabled && (Arena.Running || Arena.Played > 0);
        bool setting = inLobby && LobbyUI.Current == LobbyUI.Screens.Watch && !(Arena.HasNext && Arena.Played > 0);
        lobby.gameObject.SetActive(setting);
        if (!setting) shown = shown == "lobby" ? "" : shown;
        score.gameObject.SetActive(watching && !GameSettings.WindowOpen);
        if (inLobby) { if (setting && shown != "lobby") DrawLobby(); return; }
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
        Arena.Plan[0] = Mathf.Clamp(PlayerPrefs.GetInt("lt.arena.plan0", -1), -1, 9);
        Arena.Plan[1] = Mathf.Clamp(PlayerPrefs.GetInt("lt.arena.plan1", -1), -1, 9);
        Arena.Games = Mathf.Max(1, PlayerPrefs.GetInt("lt.arena.games", 1));
        Arena.Speed = Mathf.Clamp(PlayerPrefs.GetFloat("lt.arena.speed", 4f), 1f, 10f);
        for (int t = 0; t < 2; t++) Arena.Levels[t] = (Difficulty.Level)Mathf.Clamp(PlayerPrefs.GetInt("lt.arena.level" + t, 1), 0, 2);
    }

    private static void SaveChoices()
    {
        PlayerPrefs.SetInt("lt.arena", Arena.Enabled ? 1 : 0);
        PlayerPrefs.SetInt("lt.arena.myrace", Arena.MyRace);
        PlayerPrefs.SetInt("lt.arena.race", Arena.EnemyRace);
        PlayerPrefs.SetInt("lt.arena.plan0", Arena.Plan[0]);
        PlayerPrefs.SetInt("lt.arena.plan1", Arena.Plan[1]);
        PlayerPrefs.SetInt("lt.arena.games", Arena.Games);
        PlayerPrefs.SetFloat("lt.arena.speed", Arena.Speed);
        for (int t = 0; t < 2; t++) PlayerPrefs.SetInt("lt.arena.level" + t, (int)Arena.Levels[t]);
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
        Ltk.Button(window, 990f, 20f, 210f, 50f, "새로 기록하기", Ltk.Shade, Ltk.Ink,
                   () => { StrategyRecords.Archive(MatchLog.FilePath); ShowRecords(); });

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
        GameSettings.MenuOpen = false;
    }

    private static Color FinisherColor(string finisher) =>
        finisher == "속결" || finisher == "사냥" ? Ltk.Red : finisher == "성장" ? Ltk.Blue : finisher == "균형" ? Ltk.Green : finisher == "한 방" ? Ltk.Orange : finisher == "조이기" ? Ltk.Green : Ltk.Purple;

    private int lobbyTeam;

    private void DrawLobby()
    {
        SaveChoices(); // 고를 때마다 다시 그리므로 여기서 저장한다
        shown = "lobby";
        Ltk.Clear(lobby);
        var panel = Ltk.Box(lobby, 0f, 0f, 556f, 800f, Ltk.Paper).transform;
        // 세 종족의 이름을 한 칸에 쌓으면 글자가 겹친다. 편을 탭으로 고르고 종족은 열로 나눈다.
        for (int team = 0; team < 2; team++)
        {
            int side = team;
            string picked = Arena.Plan[team] < 0 ? "무작위" : $"{Arena.Plan[team] + 1}번";
            Color color = team == 0 ? Ltk.Blue : Ltk.Red;
            Ltk.Button(panel, 12f + team * 270f, 14f, 262f, 40f, $"{(team == 0 ? "내 편" : "적")} {picked} · {Difficulty.Name(Arena.Levels[team])}",
                       lobbyTeam == team ? color : Ltk.Card, lobbyTeam == team ? Ltk.Cream : Ltk.Ink,
                       () => { lobbyTeam = side; DrawLobby(); }, 22f);
        }
        StrategyBook.Plan[][] books = { StrategyBook.Humanic, StrategyBook.Demonic, StrategyBook.Angelic };
        string[] columns = { "휴머닉", "데모닉", "엔젤릭" };
        for (int r = 0; r < 3; r++) Ltk.Text(panel, 12f + r * 178f, 58f, 176f, 28f, columns[r], 22f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = -1; i < StrategyBook.Humanic.Length; i++)
        {
            int plan = i;
            bool on = Arena.Plan[lobbyTeam] == i;
            var row = Ltk.Button(panel, 12f, 88f + (i + 1) * 49f, 532f, 48f, "", on ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                                 () => { Arena.Plan[lobbyTeam] = plan; DrawLobby(); }).transform;
            if (i < 0) { Ltk.Text(row, 10f, 7f, 512f, 34f, "무작위", 24f, Ltk.Ink, TextAlignmentOptions.Center); continue; }
            for (int r = 0; r < 3; r++)
            {
                var strategy = books[r][i];
                Ltk.Text(row, 4f + r * 178f, 0f, 168f, 25f, strategy.name, 20f, Ltk.Ink, TextAlignmentOptions.Center);
                Ltk.Text(row, 4f + r * 178f, 24f, 168f, 24f, strategy.finisher, 20f, FinisherColor(strategy.finisher), TextAlignmentOptions.Center);
            }
        }

        Ltk.Text(panel, 12f, 635f, 122f, 34f, (lobbyTeam == 0 ? "내 편" : "적") + " 난이도", 20f, Ltk.Ink);
        for (int i = 0; i < 3; i++)
        {
            var level = (Difficulty.Level)i;
            Ltk.Button(panel, 140f + i * 135f, 632f, 129f, 38f, Difficulty.Name(level), Arena.Levels[lobbyTeam] == level ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { Arena.Levels[lobbyTeam] = level; DrawLobby(); }, 20f);
        }
        // 고른 편 탭의 종족을 정한다.
        bool mine = lobbyTeam == 0;
        Ltk.Text(panel, 12f, 678f, 76f, 34f, mine ? "내 종족" : "적 종족", 20f, Ltk.Ink);
        string[] races = { "무작위", "휴머닉", "데모닉", "엔젤릭" };
        for (int i = 0; i < 4; i++)
        {
            int value = i - 1;
            Ltk.Button(panel, 94f + i * 113f, 675f, 107f, 36f, races[i], (mine ? Arena.MyRace : Arena.EnemyRace) == value ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { if (mine) Arena.MyRace = value; else Arena.EnemyRace = value; DrawLobby(); }, 19f);
        }
        Ltk.Text(panel, 16f, 717f, 70f, 34f, "판 수", 20f, Ltk.Ink);
        int[] games = { 1, 5, 10, 30 };
        for (int i = 0; i < games.Length; i++)
        {
            int value = games[i];
            Ltk.Button(panel, 90f + i * 114f, 714f, 108f, 36f, value + "판", Arena.Games == value ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { Arena.Games = value; DrawLobby(); }, 19f);
        }
        Ltk.Text(panel, 16f, 756f, 70f, 34f, "배속", 20f, Ltk.Ink);
        for (int i = 0; i < 4; i++)
        {
            float value = 1 << i;
            Ltk.Button(panel, 90f + i * 114f, 753f, 108f, 36f, value + "배", Mathf.Approximately(Arena.Speed, value) ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { Arena.Speed = value; DrawLobby(); }, 19f);
        }
    }

    private void DrawScore()
    {
        int phase = StrategyBook.PhaseAt(SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f);
        string key = $"{StrategyDirector.PlayerPlanName}|{StrategyDirector.EnemyPlanName}|{phase}|{Arena.MyWins}|{Arena.EnemyWins}|{Arena.Played}|{Arena.Games}";
        if (shown == key) return;
        shown = key;
        Ltk.Clear(score);
        Side(0f, "내 편", StrategyDirector.PlayerPlanName, Ltk.Blue, phase);
        Side(490f, "적", StrategyDirector.EnemyPlanName, Ltk.Red, phase);
        var middle = Ltk.Box(score, 336f, 0f, 148f, 44f, Ltk.Paper).transform;
        Ltk.Text(middle, 4f, 6f, 70f, 32f, $"{Arena.MyWins} : {Arena.EnemyWins}", 26f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Text(middle, 76f, 8f, 68f, 28f, $"{Arena.Played}/{Arena.Games}판", 18f, Ltk.Purple, TextAlignmentOptions.Center);
    }

    // 전장을 가리지 않도록 한 줄로 보여준다.
    private void Side(float x, string who, string plan, Color color, int phase)
    {
        string[] names = { "초반", "중반", "후반" };
        var card = Ltk.Box(score, x, 0f, 330f, 44f, color).transform;
        Ltk.Text(card, 10f, 9f, 50f, 28f, who, 18f, Ltk.Cream);
        Ltk.Text(card, 64f, 6f, 190f, 32f, plan, 24f, Ltk.Cream);
        var step = Ltk.Box(card, 258f, 8f, 64f, 28f, Ltk.Gold);
        Ltk.Text(step.transform, 2f, 2f, 60f, 24f, names[Mathf.Clamp(phase, 0, 2)], 16f, Ltk.Ink, TextAlignmentOptions.Center);
    }
}
