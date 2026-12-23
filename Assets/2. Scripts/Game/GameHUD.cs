using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 씬을 고치지 않고 실행 중에 만들어지는 지휘 패널, 전황 표시, 알림, 결과 화면.
public class GameHUD : MonoBehaviour
{
    private const float HEIGHT = 1080f;
    private const float PANEL_WIDTH = 290f;

    private PlayerBot bot;
    private bool panelOpen = true;
    private bool helpOpen = false;
    private bool debugOpen = false;
    private float scale = 1f;
    private float playTime = 0f;
    private float slowTimer = 0f;

    private int produced, lost, killed;
    private float myPower, enemyPower, myBaseHp, myBaseMax, enemyBaseHp, enemyBaseMax;
    private int myOutposts, enemyOutposts;

    private struct Alert { public string text; public float time; public float y; public bool hasPlace; }
    private readonly List<Alert> alerts = new List<Alert>();
    private float baseAlertCooldown = 0f;
    private bool enemyWasAttacking = false;

    // IMGUI는 Layout과 그 뒤 이벤트의 컨트롤 개수가 같아야 하므로, 화면 구성은 Layout 때 한 번만 정한다.
    private ProductionMode shownMode;
    private bool shownMixEmpty;
    private bool shownHasBot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        MatchSettings.Load();
        var go = new GameObject("GameHUD");
        DontDestroyOnLoad(go);
        go.AddComponent<GameHUD>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        UnitController.OnSpawned += HandleSpawned;
        UnitController.OnDied += HandleDied;
        UIManager.OnToast += HandleToast;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnitController.OnSpawned -= HandleSpawned;
        UnitController.OnDied -= HandleDied;
        UIManager.OnToast -= HandleToast;
    }

    private void Start() => HideDebugOverlay();

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        produced = lost = killed = 0;
        playTime = 0f;
        bot = null;
        alerts.Clear();
        enemyWasAttacking = false;
        HideDebugOverlay();
    }

    private void HideDebugOverlay()
    {
        debugOpen = false;
        foreach (var v in FindObjectsByType<BotStateVisualizer>(FindObjectsSortMode.None)) v.showDebugInfo = false;
    }

    private void HandleSpawned(UnitController u) { if (u.CompareTag("Player")) produced++; }
    private void HandleDied(UnitController u) { if (u.CompareTag("Player")) lost++; else if (u.CompareTag("Enemy")) killed++; }
    private void HandleToast(string message) => AddAlert(message);

    private void AddAlert(string text, float? y = null)
    {
        alerts.Add(new Alert { text = text, time = Time.unscaledTime, y = y ?? 0f, hasPlace = y.HasValue });
        if (alerts.Count > 6) alerts.RemoveAt(0);
    }

    private static bool Playing => GameManager.I != null && GameManager.I.isGameStarted && !GameManager.I.IsGameOver;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) panelOpen = !panelOpen;
        if (Input.GetKeyDown(KeyCode.F2)) helpOpen = !helpOpen;
        if (Input.GetKeyDown(KeyCode.F1))
        {
            debugOpen = !debugOpen;
            foreach (var v in FindObjectsByType<BotStateVisualizer>(FindObjectsSortMode.None)) v.showDebugInfo = debugOpen;
        }

        if (!Playing) return;
        if (bot == null) bot = FindFirstObjectByType<PlayerBot>();
        _ = TimeManager.I; // 배속(Tab, 1~3)과 일시정지(Space)를 켠다.
        playTime += Time.deltaTime;

        if (Input.GetKeyDown(KeyCode.F)) OrderAttack();
        if (Input.GetKeyDown(KeyCode.C)) OrderAdvance();
        if (Input.GetKeyDown(KeyCode.V)) OrderRetreat();
        if (Input.GetKeyDown(KeyCode.G)) OrderSiege();

        slowTimer += Time.unscaledDeltaTime;
        if (slowTimer >= 0.5f)
        {
            slowTimer = 0f;
            RefreshSituation();
        }
    }

    private void RefreshSituation()
    {
        myPower = enemyPower = 0f;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.unitType == UnitType.Worker || u.unitType == UnitType.Slave ||
                u.unitType == UnitType.BaseArcher || u.unitType == UnitType.BaseCorpse) continue;
            float power = u.currentHP * 0.1f + u.attackDamage;
            if (u.CompareTag("Player")) myPower += power; else enemyPower += power;
        }

        myOutposts = enemyOutposts = 0;
        myBaseHp = enemyBaseHp = 0f;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            bool mine = b.CompareTag("Player");
            if (b.isOutpost) { if (mine) myOutposts++; else enemyOutposts++; }
            else if (mine) { myBaseHp = b.currentHP; myBaseMax = b.maxHP; }
            else { enemyBaseHp = b.currentHP; enemyBaseMax = b.maxHP; }
        }

        baseAlertCooldown -= 0.5f;
        if (baseAlertCooldown <= 0f)
        {
            BaseController threatened = BotHelpers.FindThreatenedBase("Player");
            if (threatened != null)
            {
                AddAlert($"⚠ {threatened.baseName} 이(가) 공격받고 있습니다 (눌러서 이동)", threatened.transform.position.y);
                baseAlertCooldown = 15f;
            }
        }

        bool attacking = EnemyCommandManager.I != null && EnemyCommandManager.I.currentState == TacticalState.Attack;
        if (attacking && !enemyWasAttacking) AddAlert("⚠ 적이 총공격을 시작했습니다");
        enemyWasAttacking = attacking;
    }

    // ───────── 명령 ─────────
    private void TakeCommand()
    {
        if (MatchSettings.autoTactics)
        {
            MatchSettings.autoTactics = false;
            MatchSettings.Save();
            AddAlert("직접 지휘로 바꿨습니다");
        }
    }

    private void OrderAttack()
    {
        if (bot == null) return;
        TakeCommand();
        bot.tactics.OrderAllOutAttack();
        AddAlert("전군 총공격!");
    }

    private void OrderAdvance()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        TacticalCommandManager.I.SetState(TacticalState.Defend);
        TacticalCommandManager.I.OrderAdvance();
    }

    private void OrderRetreat()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        TacticalCommandManager.I.SetState(TacticalState.Defend);
        TacticalCommandManager.I.OrderRetreat();
    }

    private void OrderSiege()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        TacticalCommandManager.I.ToggleSiegeMode();
    }

    // ───────── 화면 ─────────
    private void OnGUI()
    {
        if (GameManager.I == null) return;
        scale = Screen.height / HEIGHT;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.skin.button.fontSize = 17;
        GUI.skin.label.fontSize = 17;
        GUI.skin.box.fontSize = 18;
        float width = Screen.width / scale;
        if (Event.current.type == EventType.Layout)
        {
            shownMode = MatchSettings.production;
            shownMixEmpty = System.Array.TrueForAll(MatchSettings.mixWeights, w => w == 0);
            shownHasBot = bot != null;
        }

        if (GameManager.I.IsGameOver) { DrawResult(width); return; }
        if (!GameManager.I.isGameStarted) { DrawSetup(width); return; }

        DrawSituation(width);
        DrawCommandPanel(width);
        DrawAlerts();
        if (helpOpen) DrawHelp(width);
    }

    private void DrawSetup(float width)
    {
        GUILayout.BeginArea(new Rect(width - PANEL_WIDTH - 10, 10, PANEL_WIDTH, 330), GUI.skin.box);
        GUILayout.Label("경기 설정");
        DrawSettings();
        GUILayout.Label("종족 버튼을 누르면 시작합니다.");
        GUILayout.EndArea();
    }

    private void DrawSettings()
    {
        GUI.changed = false;
        GUILayout.Label("난이도 (적 수입)");
        MatchSettings.difficulty = (Difficulty)GUILayout.Toolbar((int)MatchSettings.difficulty, new[] { "쉬움", "보통", "어려움" });
        GUILayout.Label("유닛 생산");
        var mode = (ProductionMode)GUILayout.Toolbar((int)MatchSettings.production, new[] { "전략 자동", "내 비율", "직접" });
        if (mode != MatchSettings.production)
        {
            MatchSettings.production = mode;
            if (bot != null && bot.production != null) bot.production.ClearQueue();
        }
        MatchSettings.autoTactics = GUILayout.Toggle(MatchSettings.autoTactics, " 전술 자동 (공격과 후퇴)");
        MatchSettings.autoWorkers = GUILayout.Toggle(MatchSettings.autoWorkers, " 일꾼 자동 관리");
        if (GUI.changed) MatchSettings.Save();
    }

    private void DrawCommandPanel(float width)
    {
        float x = width - PANEL_WIDTH - 10;
        if (!panelOpen)
        {
            if (GUI.Button(new Rect(width - 130, 120, 120, 34), "지휘 (H)")) panelOpen = true;
            return;
        }

        GUILayout.BeginArea(new Rect(x, 120, PANEL_WIDTH, 740));
        GUILayout.BeginVertical(GUI.skin.box);

        if (GUILayout.Button("총공격 (F)", GUILayout.Height(38))) OrderAttack();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("전진 (C)")) OrderAdvance();
        if (GUILayout.Button("후퇴 (V)")) OrderRetreat();
        if (GUILayout.Button("농성 (G)")) OrderSiege();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(Time.timeScale == 0 ? "재개" : "정지")) TimeManager.I.TogglePause();
        if (GUILayout.Button("x1")) TimeManager.I.SetSpeed(0);
        if (GUILayout.Button("x2")) TimeManager.I.SetSpeed(1);
        if (GUILayout.Button("x4")) TimeManager.I.SetSpeed(2);
        GUILayout.EndHorizontal();

        DrawSettings();
        if (shownMode == ProductionMode.Strategy && shownHasBot) DrawStrategies();
        if (shownMode == ProductionMode.CustomMix) DrawMix();

        if (GUILayout.Button("도움말 (F2)")) helpOpen = !helpOpen;
        GUILayout.EndVertical();
        GUILayout.EndArea();
    }

    private void DrawStrategies()
    {
        GUILayout.Label("전략");
        if (GUILayout.Toggle(MatchSettings.strategyIndex < 0, " 자동 전환") && MatchSettings.strategyIndex >= 0) bot.ChooseStrategy(-1);
        var pool = bot.CurrentPool;
        for (int i = 0; i < pool.Count; i++)
        {
            string mark = bot.Strategy == pool[i] ? "▶ " : "";
            if (GUILayout.Button(mark + pool[i].name)) bot.ChooseStrategy(i);
        }
    }

    private void DrawMix()
    {
        if (SpawnManager.I == null) return;
        GUI.changed = false;
        GUILayout.Label("병종 비율 (0 = 안 뽑음)");
        if (shownMixEmpty)
            GUILayout.Label("+ 를 눌러야 생산을 시작합니다.");
        var list = GameManager.I.playerRace == UnitRace.Demonic ? SpawnManager.I.demonicUnits : SpawnManager.I.humanicUnits;
        foreach (var data in list)
        {
            if (data == null || data.type == UnitType.Worker || data.type == UnitType.Slave) continue;
            int i = (int)data.type;
            GUILayout.BeginHorizontal();
            GUILayout.Label(data.unitName, GUILayout.Width(170));
            if (GUILayout.Button("-", GUILayout.Width(30))) MatchSettings.mixWeights[i] = Mathf.Max(0, MatchSettings.mixWeights[i] - 1);
            GUILayout.Label(MatchSettings.mixWeights[i].ToString(), GUILayout.Width(24));
            if (GUILayout.Button("+", GUILayout.Width(30))) MatchSettings.mixWeights[i] = Mathf.Min(5, MatchSettings.mixWeights[i] + 1);
            GUILayout.EndHorizontal();
        }
        if (GUI.changed) MatchSettings.Save();
    }

    private void DrawSituation(float width)
    {
        float w = 620f, x = (width - w) * 0.5f;
        GUI.Box(new Rect(x, 6, w, 76), "");
        int m = (int)(playTime / 60f), s = (int)(playTime % 60f);
        GUI.Label(new Rect(x + 12, 10, w, 26), $"{m:00}:{s:00}   아군 본진 {Percent(myBaseHp, myBaseMax)}%  확장 {myOutposts}   |   적 본진 {Percent(enemyBaseHp, enemyBaseMax)}%  확장 {enemyOutposts}");

        float total = myPower + enemyPower;
        float share = total > 0 ? myPower / total : 0.5f;
        Color old = GUI.color;
        GUI.color = new Color(0.3f, 0.6f, 1f);
        GUI.DrawTexture(new Rect(x + 12, 44, (w - 24) * share, 12), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.35f, 0.3f);
        GUI.DrawTexture(new Rect(x + 12 + (w - 24) * share, 44, (w - 24) * (1f - share), 12), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(x + 12, 56, w, 24), $"병력 {(int)myPower} : {(int)enemyPower}");
    }

    private static int Percent(float value, float max) => max > 0 ? Mathf.CeilToInt(100f * Mathf.Clamp01(value / max)) : 0;

    private void DrawAlerts()
    {
        float y = 90f;
        foreach (var alert in alerts)
        {
            if (Time.unscaledTime - alert.time > 8f) continue;
            var rect = new Rect((Screen.width / scale - 460f) * 0.5f, y, 460f, 30f);
            if (GUI.Button(rect, alert.text) && alert.hasPlace)
            {
                var cam = FindFirstObjectByType<VerticalScrollCamera>();
                if (cam != null) cam.JumpTo(alert.y);
            }
            y += 33f;
        }
    }

    private void DrawHelp(float width)
    {
        GUI.Box(new Rect((width - 520) * 0.5f, 320, 520, 290),
            "조작 방법\n\nF 총공격   C 전진   V 후퇴   G 농성\n" +
            "Space 일시정지   Tab 배속 순환   1/2/3 배속\n" +
            "W/S 또는 화면 가장자리: 카메라 이동\n" +
            "H 지휘 패널   F1 봇 상태 보기   F2 이 도움말\n\n" +
            "명령 키를 누르면 직접 지휘로 바뀝니다.\n" +
            "패널의 '전술 자동'을 켜면 다시 맡길 수 있습니다.\n" +
            "근접 유닛은 공중 유닛을 공격할 수 없습니다.");
    }

    private void DrawResult(float width)
    {
        bool win = GameManager.I.PlayerWon;
        var rect = new Rect((width - 420) * 0.5f, 300, 420, 340);
        GUILayout.BeginArea(rect, GUI.skin.box);
        GUILayout.Label(win ? "승리: 적 본진을 파괴했습니다" : "패배: 아군 본진이 파괴되었습니다");
        GUILayout.Space(10);
        GUILayout.Label($"경기 시간  {(int)(playTime / 60f):00}:{(int)(playTime % 60f):00}");
        GUILayout.Label($"생산한 유닛  {produced}");
        GUILayout.Label($"처치한 적  {killed}");
        GUILayout.Label($"잃은 유닛  {lost}");
        GUILayout.Space(10);
        DrawSettings();
        if (GUILayout.Button("다시 시작 (R)", GUILayout.Height(40))) GameManager.I.RestartGame();
        GUILayout.EndArea();
    }
}
