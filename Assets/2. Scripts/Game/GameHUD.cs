using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// 씬을 고치지 않고 실행 중에 만들어지는 전황 표시, 시간 조절, 알림, 결과 화면.
public class GameHUD : MonoBehaviour
{

    private PlayerBot bot;
    private bool helpOpen = false;
    private bool touchTold;
    private static float Bar => TouchInput.Active ? 52f : 38f; // 손가락으로 누를 단추는 높게
    private bool debugOpen = false;
    private float scale = 1f;
    private float playTime = 0f;
    private float slowTimer = 0f;

    private float myPower, enemyPower, myBaseHp, myBaseMax, enemyBaseHp, enemyBaseMax;
    private int myOutposts, enemyOutposts;

    private struct Alert { public string text; public float time; public float y, x; public bool hasPlace; }
    private readonly List<Alert> alerts = new List<Alert>();
    private float baseAlertCooldown = 0f;
    private float? lastAlertY;
    private float lastAlertX;
    public static bool Clean; // U 키: 조작 창을 모두 숨기고 지도만 본다
    private int decayStage;
    private float idleCooldown, fullCooldown, oilCooldown;
    private bool baseWarned, leaveArmed, surrenderArmed;
    private float giveUpUntil = -1f;
    private int myArmy, enemyArmy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("GameHUD");
        DontDestroyOnLoad(go);
        go.AddComponent<GameHUD>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        UIManager.OnToast += HandleToast;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UIManager.OnToast -= HandleToast;
    }

    private void Start()
    {
        Arena.DirectEnemy = Mathf.Clamp(PlayerPrefs.GetInt("lt.enemy", -1), -1, 2);
        HideDebugOverlay();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        career = null;
        playTime = 0f;
        bot = null;
        alerts.Clear();
        history.Clear();
        greeted = false;
        resultView = 0;
        resultZoom = 0;
        resultFolded = false;
        lastAlertY = null;
        works.Clear();
        repairWarnAt = 0f;
        Clean = false;
        stocked.Clear();
        workHp.Clear();
        waiting.Clear();
        workNames.Clear();
        places.Clear();
        decayStage = 0;
        baseWarned = leaveArmed = surrenderArmed = false;
        giveUpUntil = -1f;
        found.Clear();
        watched.Clear();
        announced = false;
        FirstGuide.NewGame();
        HideDebugOverlay();
        Scouting.Reset();
        Todo.Reset();
        System.Array.Clear(marks, 0, marks.Length);
        sawFlyer = false;
        workerWarnAt = 0f;
        notebook = false;
    }

    private void HideDebugOverlay()
    {
        debugOpen = false;
        foreach (var v in FindObjectsByType<BotStateVisualizer>(FindObjectsSortMode.None)) v.showDebugInfo = false;
    }

    private void HandleToast(string message) => AddAlert(message);

    private readonly List<Alert> history = new List<Alert>(); // 일시정지 화면에 보여 줄 지난 알림

    private UpgradeManager researchSource;

    private void WatchResearch()
    {
        if (researchSource != null || UpgradeManager.I == null) return;
        researchSource = UpgradeManager.I;
        researchSource.OnResearched += (data, team) =>
        {
            if (team == "Player" && !Spectator.Active) AddAlert($"연구 완료: {data.upgradeName}" + Effect(data.description));
        };
    }

    // 알림 한 줄에 들어갈 만큼만 효과를 덧붙인다.
    private static string Effect(string description)
    {
        if (string.IsNullOrEmpty(description)) return "";
        string line = description.Replace("\\n", "\n").Split('\n')[0].Trim();
        return line.Length == 0 || line.Length > 34 ? "" : " · " + line;
    }

    // 7 판이 시작되면 상대를 알려 준다. 8 M 키를 누르면 소리 상태를 알려 준다.
    private bool greeted, muted;

    private void Notices()
    {
        WatchResearch();
        if (!greeted && GameManager.I != null && GameManager.I.isGameStarted)
        {
            greeted = true;
            muted = GameSettings.Muted;
            if (Replay.Playing) AddAlert(TouchInput.Active ? "경기 다시 보기: 위의 단추로 정지, 배속, 30초 이동" : "경기 다시 보기: Space 정지, 1~4 배속, [ ] 30초 이동");
            else if (Versus.Active) AddAlert(Versus.Onlooker ? $"{Sides.Team(0)} 대 {Sides.Team(1)}" : $"상대: {Sides.Team(1)} · 멀티 대전");
            else if (!Arena.Enabled) AddAlert($"상대: {Sides.Team(1)} · 난이도 {Difficulty.Name(Difficulty.Of(1))}");
        }
        if (greeted && muted != GameSettings.Muted)
        {
            muted = GameSettings.Muted;
            AddAlert(muted ? "소리를 껐습니다 (M: 다시 켜기)" : "소리를 켰습니다");
        }
    }

    private void AddAlert(string text, float? y = null, float x = 0f)
    {
        text = text.CorrectJosa(); // "을(를)" 같은 표기를 앞 글자에 맞춘다
        // 같은 알림이 아직 떠 있으면 쌓지 않고 새 것으로 바꾼다.
        alerts.RemoveAll(old => Time.unscaledTime - old.time <= 8f && old.text.EndsWith("] " + text));
        text = $"[{(int)(playTime / 60f):00}:{(int)(playTime % 60f):00}] " + text;
        if (text.Contains("[!]")) Signals.Raise(Signals.Kind.Alert, Vector3.zero);
        var added = new Alert { text = text, time = Time.unscaledTime, y = y ?? 0f, x = x, hasPlace = y.HasValue };
        alerts.Add(added);
        history.Add(added);
        if (history.Count > 4) history.RemoveAt(0); // 아래 조작 창을 덮지 않게 네 줄까지
        if (alerts.Count > 6) alerts.RemoveAt(0);
        if (y.HasValue)
        {
            lastAlertY = y; lastAlertX = x;
            places.Add(new Vector2(x, y.Value));
            if (places.Count > 5) places.RemoveAt(0);
            back = 0;
        }
    }

    private static bool Playing => GameManager.I != null && GameManager.I.isGameStarted && !GameManager.I.IsGameOver;

    private void Update()
    {
        if (GameManager.I != null && GameManager.I.IsGameOver && Input.GetKeyDown(KeyCode.L)) { BackToLobby(); return; }
        if (GameManager.I != null && GameManager.I.IsGameOver && !resultFolded && Input.GetKeyDown(KeyCode.V)) resultView = (resultView + 1) % 3;
        if (GameManager.I != null && GameManager.I.IsGameOver && !resultFolded && Input.GetKeyDown(KeyCode.C)) copyAsked = true;
        if (GameManager.I != null && GameManager.I.IsGameOver && !Versus.Active && !Lab.Active && Input.GetKeyDown(KeyCode.Return)) { GameManager.I.RestartGame(); return; }
        if (Input.GetKeyDown(KeyCode.F2)) helpOpen = !helpOpen;
        if (Input.GetKeyDown(KeyCode.U) && Playing && !GameSettings.MenuOpen) Clean = !Clean; // 관전 중에도 된다
        if (Input.GetKeyDown(KeyCode.F1))
        {
            debugOpen = !debugOpen;
            foreach (var v in FindObjectsByType<BotStateVisualizer>(FindObjectsSortMode.None)) v.showDebugInfo = debugOpen;
        }

        if (Input.GetKeyDown(KeyCode.Escape) && (Pings.Armed || Pings.Choosing.HasValue)) Pings.Cancel();
        else if (Input.GetKeyDown(KeyCode.Escape) && RoadWorks.Placing) RoadWorks.CancelPlacing();
        else if (Input.GetKeyDown(KeyCode.Escape) && Spectator.CloseGraphs()) { }
        else if ((Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) && ConstructionManager.Picking && ConstructionManager.I != null)
            ConstructionManager.I.SetPicking(false);
        else if (Input.GetKeyDown(KeyCode.Escape) && SpawnManager.I != null && SpawnManager.I.PlacingDefense)
            SpawnManager.I.CancelDefensePlacement();
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (ArenaUI.CloseNetSeat()) { }
            else if (GameSettings.MenuOpen) MenuUI.CloseMenu();
            else if (!CloseWindows() && !(GameManager.I != null && !GameManager.I.isGameStarted && LobbyUI.Back())) MenuUI.ToggleSettings();
        }
        if (GameSettings.MenuOpen) return;

        if (!Playing) return;
        if (TouchInput.Active && !touchTold)
        {
            touchTold = true;
            AddAlert("끌기: 지도 이동 · 두 손가락: 확대 · 길게 누르기: 취소, 집결지, 분대 해산");
        }
        Notices();
        if (bot == null) bot = FindFirstObjectByType<PlayerBot>();
        _ = TimeManager.I; // 배속(Tab, 1~3)과 일시정지(Space)를 켠다.
        playTime = Versus.Puppet && SpawnManager.I != null ? SpawnManager.I.MatchSeconds : playTime + Time.deltaTime;

        if (!Spectator.Locked) // 관전 중에는 명령 단축키를 받지 않는다
        {
            if (Hotkeys.Down(Hotkeys.Act.Hold))
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) HoldEverywhere();
                else OrderHold();
            }
            if (Hotkeys.Down(Hotkeys.Act.Advance)) OrderAdvance();
            if (Hotkeys.Down(Hotkeys.Act.Retreat)) OrderRetreat();
            if (Hotkeys.Down(Hotkeys.Act.Lane)) OrderLane();
            if (Input.GetKeyDown(KeyCode.B)) LookAtHome();
            if (Hotkeys.Down(Hotkeys.Act.Castle) && SpawnManager.I != null) { RoadWorks.CancelPlacing(); SpawnManager.I.BeginDefensePlacement(); }
            if (Hotkeys.Down(Hotkeys.Act.Work)) RoadWorks.BeginPlacing();
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Hotkeys.Down(Hotkeys.Act.Tower)) OrderTower(shift);
            if (Hotkeys.Down(Hotkeys.Act.Stance))
            {
                SquadPanel.NextStance();
                AddAlert($"교전 방식: {UnitController.StanceName(UnitController.PlayerStance)}");
            }
            if (Input.GetKeyDown(KeyCode.Backspace)) { if (shift) CancelAllOrders(); else CancelLastOrder(); }
            if (Input.GetKeyDown(KeyCode.H)) LookAtEnemyHome();
            if (Input.GetKeyDown(KeyCode.X)) LookAt(0f);
            int card = ProductionKeys.Pressed();
            if (card >= 0) ProduceByKey(card, shift);
            if (!ProductionKeys.Held)
            {
                if (Input.GetKeyDown(KeyCode.Alpha9) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
                {
                    int next = 1 - ArmySquads.Lane(0);
                    for (int i = 0; i < ArmySquads.COUNT; i++)
                        if (ArmySquads.Lane(i) != next) ArmySquads.SwitchLane(i);
                    AddAlert($"모든 분대: {LaneMap.Name(next)} 갈래");
                }
                else
                // 9: 모든 분대 전진, 0: 모든 분대 후퇴
                if (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Alpha0))
                {
                    bool back = Input.GetKeyDown(KeyCode.Alpha0);
                    TakeCommand();
                    for (int i = 0; i < ArmySquads.COUNT; i++) ArmySquads.SetOrder(i, back ? ArmySquads.Order.Retreat : ArmySquads.Order.Advance);
                    AddAlert(back ? "모든 분대 후퇴" : "모든 분대 전진");
                }
                // 5~8: 분대 1~4 전진, Shift와 함께 누르면 후퇴, Ctrl과 함께 누르면 갈래 바꾸기
                for (int i = 0; i < ArmySquads.COUNT && i < 4; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha5 + i))
                    {
                        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                        {
                            int turned = 1 - ArmySquads.Lane(i);
                            ArmySquads.SwitchLane(i);
                            AddAlert($"분대 {i + 1}: {LaneMap.Name(turned)} 갈래");
                        }
                        else if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) LookAtSquad(i);
                        else OrderSquad(i, shift);
                    }
            }
        }
        if (Input.GetKeyDown(KeyCode.K)) ChangeMiniMap(); // 관전 중에도 바꿀 수 있다
        if (Input.GetKeyDown(KeyCode.O) && !Spectator.Active) notebook = !notebook; // 정찰 수첩
        if (Input.GetKeyDown(KeyCode.N) && places.Count > 0)
        {
            var spot = places[places.Count - 1 - back % places.Count];
            LookAt(spot.y, spot.x);
            back++; // 거듭 누르면 그 전 알림 자리
        }
        if (Input.GetKeyDown(KeyCode.Comma)) NextWork();
        Bookmarks();
        if (Input.GetKeyDown(KeyCode.Period)) LookAtIdleWorker();

        slowTimer += Time.unscaledDeltaTime;
        if (slowTimer >= 0.5f)
        {
            slowTimer = 0f;
            RefreshSituation();
        }
    }

    private void RefreshSituation()
    {
        // 우열 막대는 전투력 그래프와 같은 계산을 쓴다. 안개 속이면 상대는 본 병력만 센다.
        myPower = ArmyPower.Team("Player", FogView.Active);
        enemyPower = ArmyPower.Team("Enemy", FogView.Active);
        myArmy = enemyArmy = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || UnitKinds.IsWorker(u.unitType) ||
                UnitKinds.IsFixed(u.unitType) || UnitKinds.IsDrone(u.unitType)) continue;
            // 안개: 상대는 본 병력만 센다.
            if (FogView.Active && u.CompareTag("Enemy") && !FogOfWar.Remembers(0, u)) continue;
            if (u.CompareTag("Player")) myArmy++; else enemyArmy++;
        }
        // 거점 안에 있는 병력도 센다.
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || (FogView.Active && b.CompareTag("Enemy"))) continue;
            foreach (var u in b.garrisonedUnits)
            {
                if (u == null || u.isDead || UnitKinds.IsWorker(u.unitType)) continue;
                if (b.CompareTag("Player")) myArmy++; else enemyArmy++;
            }
        }

        myOutposts = enemyOutposts = 0;
        myBaseHp = 0f;
        if (!FogView.Active) enemyBaseHp = 0f; // 안개 속이면 마지막으로 본 값을 남긴다.
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            bool mine = b.CompareTag("Player");
            if (b.isOutpost) { if (mine) myOutposts++; else if (!FogView.Active || FogOfWar.Knows(0, b)) enemyOutposts++; }
            else if (mine) { myBaseHp = b.currentHP; myBaseMax = b.maxHP; }
            else if (!FogView.Active || FogOfWar.Sees(0, b.transform.position)) { enemyBaseHp = b.currentHP; enemyBaseMax = b.maxHP; }
        }

        if (!Spectator.Active)
        {
            Scouting.Look(playTime);
            var flyer = sawFlyer ? null : Scouting.Seen.Find(e => e.flying);
            if (flyer != null && FogView.Active)
            {
                sawFlyer = true;
                AddAlert($"정찰: {Sides.Team(1)} 비행 병력({flyer.name}) 발견 (O: 수첩)", flyer.at.y, flyer.at.x);
            }
            ReportWorkers();
        }
        Todo.Check();

        WarnDecay();
        WarnEconomy();
        ReportScouting();
        ReportBases();
        ReportWorks();
        ReportRepairers();
        ReportDepletion();
        ReportPopulation();
        ReportMatchup();

        baseAlertCooldown -= 0.5f;
        if (baseAlertCooldown <= 0f)
        {
            BaseController threatened = BotHelpers.FindThreatenedBase("Player");
            if (threatened != null)
            {
                Signals.Raise(Signals.Kind.Siege, threatened.transform.position);
                AddAlert($"[!] {LaneWord(threatened.transform.position.x)}{BaseNames.Of(threatened)}이(가) 공격받고 있습니다 (눌러서 이동)", threatened.transform.position.y, threatened.transform.position.x);
                baseAlertCooldown = 15f;
            }
        }

    }

    private readonly List<Vector2> places = new List<Vector2>();
    private int back, workTurn, idleTurn;

    // , 키: 내 길목 건물을 돌아가며 비춘다. 공사 중인 것이 먼저다.
    private void NextWork()
    {
        var mine = RoadWorks.Segments.FindAll(s => s.Occupied && s.work.CompareTag("Player"));
        if (mine.Count == 0) { AddAlert($"{Sides.Name(0)} 길목 건물이 없습니다"); return; }
        mine.Sort((p, q) => q.work.UnderConstruction.CompareTo(p.work.UnderConstruction));
        var seg = mine[workTurn++ % mine.Count];
        LookAt(seg.at.y, seg.at.x);
    }

    // . 키: 쉬는 일꾼을 돌아가며 비춘다.
    private void LookAtIdleWorker()
    {
        var idle = new List<UnitController>();
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag("Player") || !UnitKinds.IsWorker(u.unitType)) continue;
            var worker = u.GetComponent<WorkerAbility>();
            if (worker != null && worker.currentState == WorkerState.Idle) idle.Add(u);
        }
        if (idle.Count == 0) { AddAlert("쉬는 일꾼이 없습니다"); return; }
        var at = idle[idleTurn++ % idle.Count].transform.position;
        LookAt(at.y, at.x);
    }

    private readonly Vector2?[] marks = new Vector2?[4];

    // Shift+F5~F8: 지금 화면 자리를 저장, F5~F8: 그 자리로. 관전의 F5~F8은 따로 쓴다.
    private void Bookmarks()
    {
        if (Spectator.Active || Camera.main == null) return;
        for (int i = 0; i < marks.Length; i++)
        {
            if (!Input.GetKeyDown(KeyCode.F5 + i)) continue;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                var eye = Camera.main.transform.position;
                marks[i] = new Vector2(eye.x, eye.y);
                AddAlert($"화면 자리 F{5 + i} 저장");
            }
            else if (marks[i].HasValue) LookAt(marks[i].Value.y, marks[i].Value.x);
            else AddAlert($"Shift+F{5 + i}로 화면 자리를 먼저 저장하세요");
        }
    }

    private void LookAtSquad(int index)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var u in UnitController.activeUnits)
            if (ArmySquads.IsArmy(u) && u.squadSlot == index) { sum += u.transform.position; n++; }
        if (n > 0) LookAt(sum.y / n, sum.x / n);
    }

    private void OrderSquad(int index, bool retreat)
    {
        TakeCommand();
        ArmySquads.SetOrder(index, retreat ? ArmySquads.Order.Retreat : ArmySquads.Order.Advance);
        AddAlert($"분대 {index + 1} {(retreat ? "후퇴" : "전진")}");
        if (!retreat) FirstGuide.Advanced = true;
    }

    private void CancelAllOrders()
    {
        if (SpawnManager.I == null) return;
        for (int i = SpawnManager.I.Orders("Player").Count - 1; i >= 0; i--) SpawnManager.I.CancelOrder("Player", i);
    }

    private void LookAtEnemyHome()
    {
        CycleBases("Enemy", ref enemyTurn);
    }

    private int homeTurn, enemyTurn;
    private float cycledAt;

    // 첫 번째는 본진, 3초 안에 거듭 누르면 거점을 차례로 비춘다. 적 거점은 정찰로 아는 것만.
    private void CycleBases(string tag, ref int turn)
    {
        if (Time.unscaledTime - cycledAt > 3f) turn = 0;
        cycledAt = Time.unscaledTime;
        var list = BaseController.activeBases.FindAll(b => b != null && b.CompareTag(tag) &&
                    (!b.isOutpost || tag == "Player" || !FogView.Active || FogOfWar.Knows(0, b)));
        if (list.Count == 0) return;
        list.Sort((p, q) => p.isOutpost.CompareTo(q.isOutpost));
        var at = list[turn++ % list.Count].transform.position;
        LookAt(at.y, at.x);
    }

    private class Watched { public string name; public bool mine, built; public float y; public Vector3 at; public int castles; }
    private readonly Dictionary<BaseController, Watched> watched = new Dictionary<BaseController, Watched>();
    private readonly List<BaseController> gone = new List<BaseController>();
    private float populationCooldown;
    private bool announced;

    // 내 거점의 완공, 그리고 내가 아는 거점이 부서진 것을 알려 준다.
    private void ReportBases()
    {
        gone.Clear();
        foreach (var pair in watched)
            if (pair.Key == null || !pair.Key.gameObject.activeInHierarchy || !BaseController.activeBases.Contains(pair.Key)) gone.Add(pair.Key);
        foreach (var b in gone)
        {
            var seen = watched[b];
            watched.Remove(b);
            if (Spectator.Active)
            {
                if (seen.mine || !FogView.Active || FogOfWar.Sees(0, seen.at))
                    AddAlert($"{seen.name}이(가) 부서졌습니다", seen.y, seen.at.x);
            }
            else if (seen.mine) AddAlert($"[!] {seen.name}을(를) 잃었습니다{(seen.castles > 0 ? $" (수비병 {seen.castles}명 함께 잃음)" : "")}", seen.y, seen.at.x);
            else if (!FogView.Active || FogOfWar.Sees(0, seen.at)) AddAlert($"{seen.name}을(를) 부쉈습니다", seen.y, seen.at.x);
        }
        // 수리가 끝난 내 건물은 한 번 알려 준다.
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            if (b.currentHP >= b.maxHP && Time.time - b.workerRepairAt < 1f) { AddAlert($"{BaseNames.Of(b)} 수리 완료", b.transform.position.y, b.transform.position.x); b.workerRepairAt = -10f; }
        }
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isOutpost) continue;
            bool mine = b.CompareTag("Player");
            if (!mine && FogView.Active && !FogOfWar.Knows(0, b)) continue;
            if (!watched.TryGetValue(b, out var w))
                watched[b] = w = new Watched { name = BaseNames.Of(b), mine = mine, built = b.isConstructed, y = b.transform.position.y, at = b.transform.position };
            if (mine && !w.built && b.isConstructed) AddAlert(ConstructionManager.IsCenter(w.at) ? $"{w.name} 확보: 이곳 자원은 2배입니다" : $"{w.name} 완공", w.y, w.at.x);
            if (mine && !w.built && b.isConstructed) Signals.Raise(Signals.Kind.Done, Vector3.zero);
            w.built = b.isConstructed;
            w.castles = SpawnManager.CastleCount(b);
        }
    }

    private bool sawFlyer;
    private float workerWarnAt;

    // 일하던 일꾼이 맞으면 알려 준다(수리 일꾼은 따로 알린다).
    private void ReportWorkers()
    {
        if (playTime < workerWarnAt) return;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag("Player") || !UnitKinds.IsWorker(u.unitType) || !u.RecentlyHit) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w != null && w.RepairHome != null) continue;
            var at = u.transform.position;
            AddAlert($"[!] {LaneWord(at.x)}일꾼이 공격받고 있습니다", at.y, at.x);
            workerWarnAt = playTime + 20f;
            return;
        }
    }

    private static string LaneWord(float x) => LaneMap.LaneOf(x) < 0 ? "" : LaneMap.Name(LaneMap.LaneOf(x)) + " 갈래 ";

    private float repairWarnAt;

    // 수리 명령을 받고 나간 일꾼이 맞으면 알려 준다. 중지는 일꾼 창의 수리 단추.
    private void ReportRepairers()
    {
        if (playTime < repairWarnAt) return;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag("Player") || !UnitKinds.IsWorker(u.unitType) || !u.RecentlyHit) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (w == null || w.RepairHome == null) continue;
            AddAlert("[!] 수리 중인 일꾼이 공격받고 있습니다", u.transform.position.y, u.transform.position.x);
            repairWarnAt = playTime + 15f;
            return;
        }
    }

    private readonly Dictionary<RoadWorks.Segment, bool> works = new Dictionary<RoadWorks.Segment, bool>(); // 값: 완성됨

    private readonly Dictionary<RoadWorks.Segment, (float hp, float quiet)> workHp = new Dictionary<RoadWorks.Segment, (float, float)>();

    private readonly HashSet<RoadWorks.Segment> waiting = new HashSet<RoadWorks.Segment>();

    private readonly Dictionary<RoadWorks.Segment, string> workNames = new Dictionary<RoadWorks.Segment, string>();

    private void ReportWorks()
    {
        foreach (var seg in RoadWorks.Segments)
        {
            bool mine = seg.Occupied && seg.work.CompareTag("Player");
            bool had = works.TryGetValue(seg, out bool done);
            if (mine) workNames[seg] = BaseNames.Of(seg.work, RoadWorks.NameOf(GameManager.I.playerRace));
            workNames.TryGetValue(seg, out string place); // 부서진 뒤에도 같은 이름으로 알린다
            if (!mine)
            {
                if (RoadWorks.Demolished == seg) { RoadWorks.Demolished = null; works.Remove(seg); }
                else if (had) { works.Remove(seg); AddAlert($"[!] {place}을(를) 잃었습니다", seg.at.y, seg.at.x); }
                continue;
            }
            bool now = !seg.work.UnderConstruction;
            float hp = seg.work.currentHP;
            if (now && workHp.TryGetValue(seg, out var last) && hp < last.hp - 0.5f && playTime >= last.quiet)
            {
                AddAlert($"[!] {place}이(가) 공격받고 있습니다", seg.at.y, seg.at.x);
                workHp[seg] = (hp, playTime + 15f);
            }
            else workHp[seg] = (hp, workHp.TryGetValue(seg, out var keep) ? keep.quiet : 0f);
            if (had && !done && now) { AddAlert($"{place} 완성", seg.at.y, seg.at.x); Signals.Raise(Signals.Kind.Done, seg.at); }
            works[seg] = now;
            if (now && hp >= seg.work.maxHP && Time.time - seg.work.mendedAt < 1f) { AddAlert($"{place} 수리 완료", seg.at.y, seg.at.x); seg.work.mendedAt = -10f; }
            bool stalled = !now && !seg.work.HasBuilder;
            if (stalled && waiting.Add(seg)) AddAlert($"[!] {place}을(를) 지을 일꾼이 없습니다", seg.at.y, seg.at.x);
            else if (!stalled) waiting.Remove(seg);
        }
    }

    private readonly Dictionary<BaseController, int> stocked = new Dictionary<BaseController, int>(); // 비트 1 철, 2 기름

    private void ReportDepletion()
    {
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag("Player")) continue;
            int now = (b.GetSurroundingResourceAmount(ResourceType.Iron) > 0 ? 1 : 0) | (b.GetSurroundingResourceAmount(ResourceType.Oil) > 0 ? 2 : 0);
            if (stocked.TryGetValue(b, out int before))
            {
                if ((before & 1) != 0 && (now & 1) == 0) AddAlert($"{BaseNames.Of(b)}의 철이 바닥났습니다", b.transform.position.y, b.transform.position.x);
                if ((before & 2) != 0 && (now & 2) == 0) AddAlert($"{BaseNames.Of(b)}의 기름이 바닥났습니다", b.transform.position.y, b.transform.position.x);
            }
            stocked[b] = now;
        }
    }

    private void ReportPopulation()
    {
        populationCooldown -= 0.5f;
        if (populationCooldown > 0f || SpawnManager.I == null) return;
        if (SpawnManager.I.UsedPopulation("Player") < SpawnManager.I.PopulationCap("Player")) return;
        AddAlert($"인구가 가득 찼습니다 ({SpawnManager.I.UsedPopulation("Player")}/{SpawnManager.I.PopulationCap("Player")}). 거점을 늘리면 상한이 올라갑니다");
        populationCooldown = 60f;
    }

    private void ReportMatchup()
    {
        if (announced) return;
        announced = true;
        var mine = GameManager.I.playerRace;
        var theirs = GameManager.I.enemyRace;
        AddAlert($"{RaceName(mine)} 대 {RaceName(theirs)}{(mine == theirs ? " (미러전)" : "")}");
    }

    private void CancelLastOrder()
    {
        if (SpawnManager.I != null) SpawnManager.I.CancelOrder("Player", SpawnManager.I.Orders("Player").Count - 1);
    }

    private readonly HashSet<BaseController> found = new HashSet<BaseController>();

    // 적의 확장 거점을 처음 보았을 때 알려 준다(이미 본 것만, 미리 알려 주지 않는다).
    private void ReportScouting()
    {
        if (!FogView.Active) return;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.CompareTag("Enemy") && FogOfWar.Knows(0, b) && found.Add(b))
                AddAlert($"정찰: {BaseNames.Of(b)} 발견{(ConstructionManager.IsCenter(b.transform.position) ? " (자원 2배 중앙)" : "")} (N으로 이동)", b.transform.position.y, b.transform.position.x);
    }

    private void WarnDecay()
    {
        if (SpawnManager.I == null) return;
        float time = SpawnManager.I.MatchSeconds;
        if (decayStage == 0 && time >= GameRules.SIEGE_DECAY_START - 60f) { decayStage = 1; AddAlert("1분 뒤부터 양쪽 본진과 거점이 약해집니다"); }
        if (decayStage == 1 && time >= GameRules.SIEGE_DECAY_START) { decayStage = 2; AddAlert("[!] 장기전: 받는 피해가 1분마다 본진 25%, 거점 10% 커집니다"); }
    }

    private void WarnEconomy()
    {
        idleCooldown -= 0.5f;
        fullCooldown -= 0.5f;
        if (idleCooldown <= 0f)
        {
            int idle = 0;
            float? where = null;
            foreach (var w in WorkerAbility.All)
                if (w.CompareTag("Player") && w.currentState == WorkerState.Idle) { idle++; where = w.transform.position.y; }
            if (idle > 0) { AddAlert($"쉬고 있는 일꾼이 {idle}명 있습니다 (눌러서 이동)", where); idleCooldown = 30f; }
        }
        if (!baseWarned && !Protect.Active && myBaseMax > 0f && myBaseHp < myBaseMax * 0.35f)
        {
            baseWarned = true;
            AddAlert($"[!] {Sides.Name(0)} 본진 체력이 35% 아래입니다 (B로 이동)");
        }
        oilCooldown -= 0.5f;
        if (oilCooldown <= 0f && ResourceManager.I != null && ResourceManager.I.maxOil > 0 && ResourceManager.I.currentOil >= ResourceManager.I.maxOil)
        {
            AddAlert("기름 창고가 가득 찼습니다" + StoreHint());
            oilCooldown = 60f;
        }
        if (fullCooldown <= 0f && ResourceManager.I != null && ResourceManager.I.currentIron >= ResourceManager.I.maxIron)
        {
            AddAlert("철재 창고가 가득 찼습니다" + StoreHint());
            fullCooldown = 45f;
        }
    }

    private static string StoreHint()
    {
        var upgrades = UpgradeManager.I;
        if (upgrades != null)
            foreach (var u in upgrades.allUpgrades)
                if (u != null && u.specialAbilityKey != null && u.specialAbilityKey.StartsWith("STORE_") &&
                    upgrades.IsResearchable(u, "Player") && !upgrades.IsResearching(u, "Player"))
                    return " (창고 증축 연구로 늘릴 수 있음)";
        return "";
    }

    private void ProduceByKey(int index, bool five)
    {
        if (SpawnManager.I == null || SpawnManager.I.GetUnitData(index) == null) return;
        for (int i = 0; i < (five ? 5 : 1); i++) SpawnManager.I.SpawnUnit(index);
        FirstGuide.UsedHotkey = true;
    }

    private void ChangeMiniMap()
    {
        MiniMap.Mode = (MiniMap.Mode + 1) % 3;
        AddAlert($"작은 지도: {MiniMap.ModeName(MiniMap.Mode)} (K)");
    }

    // 감시탑 단축키. 그냥 누르면 대기 병력, Shift는 모든 분대, Alt는 화면만 옮긴다.
    private void OrderTower(bool squads)
    {
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) { LookAt(0f); return; }
        if (!squads) { if (TacticalCommandManager.I != null) TacticalCommandManager.I.ToggleTower(); return; }
        if (!RoadPath.CrossOpen("Player")) { AddAlert("중앙 거점을 지어야 감시탑으로 갈 수 있습니다"); return; }
        TakeCommand();
        for (int i = 0; i < ArmySquads.COUNT; i++) ArmySquads.SetOrder(i, ArmySquads.Order.Watch);
        AddAlert("모든 분대 감시탑으로");
    }

    private void LookAt(float y, float x = 0f)
    {
        if (Spectator.Active) { Spectator.Look(x, y); return; } // 관전 카메라는 따로 움직인다
        var cam = FindFirstObjectByType<VerticalScrollCamera>();
        if (cam != null) cam.JumpTo(x, y);
    }

    private void LookAtHome()
    {
        CycleBases("Player", ref homeTurn);
    }

    private bool CloseWindows()
    {
        bool closed = helpOpen || notebook;
        helpOpen = notebook = false;
        var squads = FindFirstObjectByType<SquadPanel>();
        if (squads != null) squads.CancelPick();
        var upgrade = FindFirstObjectByType<UpgradeUI>();
        if (upgrade != null && upgrade.uiPanel != null && upgrade.uiPanel.activeSelf)
        {
            upgrade.CloseUI();
            closed = true;
        }
        return closed;
    }

    private bool notebook;

    // 정찰 수첩(O). 줄을 누르면 마지막으로 본 자리를 비춘다.
    private void DrawNotebook(float width)
    {
        const float W = 760f, ROW = 34f;
        int rows = Mathf.Min(Scouting.Seen.Count, 14);
        var places = BaseController.activeBases.FindAll(b => b != null && b.CompareTag("Enemy") && (!FogView.Active || FogOfWar.Knows(0, b)));
        bool air = Scouting.Seen.Exists(e => e.flying);
        float left = (width - W) * 0.5f, top = 130f;
        // 건물 단추는 이름 길이에 맞추고, 줄이 넘치면 다음 줄로 내린다.
        places.Sort((p, q) => p.isOutpost.CompareTo(q.isOutpost));
        var spots = new List<Rect>(); // 창 왼쪽과 첫 건물 줄을 기준으로 한 자리
        float px = 126f, py = 0f;
        for (int i = 0; i < places.Count && i < 8; i++)
        {
            float w = Mathf.Min(W - 138f, Mathf.Max(100f, GUI.skin.button.CalcSize(new GUIContent(BaseNames.Of(places[i]))).x + 20f));
            if (px + w > W - 12f) { px = 126f; py += 34f; }
            spots.Add(new Rect(px, py, w, 30f));
            px += w + 6f;
        }
        float tall = 96f + Mathf.Max(1, rows) * ROW + (spots.Count > 0 ? py + 34f : 0f) + (air ? 62f : 0f);
        var area = new Rect(left, top, W, tall);
        HudBlock.Add(area);
        GUI.Box(area, "");
        GUI.Box(area, ""); // 뒤의 전장이 비치지 않게 겹쳐 그린다
        GUI.Label(new Rect(left + 16f, top + 8f, 500f, 30f), "정찰 수첩 · 직접 본 적만 적습니다");
        if (HudBlock.Button(new Rect(left + W - 110f, top + 8f, 96f, 34f), "닫기 O")) notebook = false;
        float y = top + 48f;
        GUI.Label(new Rect(left + 16f, y, 220f, 30f), $"{Sides.Color(1)} 병력");
        GUI.Label(new Rect(left + 250f, y, 200f, 30f), "가장 많이 본 수");
        GUI.Label(new Rect(left + 470f, y, 200f, 30f), "마지막으로 본 때");
        y += 34f;
        if (rows == 0) { GUI.Label(new Rect(left + 16f, y, 500f, 30f), $"아직 본 {Sides.Color(1)} 병력이 없습니다"); y += ROW; }
        var line = GuiStyles.From(GUI.skin.button, (s, _) => s.alignment = TextAnchor.MiddleLeft);
        var seen = new List<Scouting.Entry>(Scouting.Seen);
        seen.Sort((p, q) => q.last.CompareTo(p.last)); // 방금 본 것부터
        for (int i = 0; i < rows; i++, y += ROW)
        {
            var e = seen[i];
            if (HudBlock.Button(new Rect(left + 12f, y, W - 24f, ROW - 3f), "", line)) LookAt(e.at.y, e.at.x);
            GUI.Label(new Rect(left + 22f, y + 2f, 220f, 30f), e.flying ? $"{e.name} (비행)" : e.name);
            GUI.Label(new Rect(left + 260f, y + 2f, 200f, 30f), $"{e.most}");
            GUI.Label(new Rect(left + 480f, y + 2f, 240f, 30f), playTime - e.last < 1.5f ? "지금 보임" : Clock(e.last));
        }
        if (places.Count > 0)
        {
            GUI.Label(new Rect(left + 16f, y + 2f, 110f, 30f), $"{Sides.Color(1)} 건물");
            for (int i = 0; i < spots.Count; i++)
                if (HudBlock.Button(new Rect(left + spots[i].x, y + spots[i].y, spots[i].width, spots[i].height), BaseNames.Of(places[i])))
                    LookAt(places[i].transform.position.y, places[i].transform.position.x);
            y += py + 34f;
        }
        if (air)
        {
            var wrap = GuiStyles.From(GUI.skin.label, (s, _) => { s.wordWrap = true; s.fontSize = 18; });
            GUI.Label(new Rect(left + 16f, y, W - 32f, 58f), "비행 적을 공격할 수 있는 내 병사: " + Scouting.AntiAir(GameManager.I.playerRace), wrap);
        }
    }

    // ───────── 명령 ─────────
    private void TakeCommand()
    {
        if (bot != null) bot.autoPlay = false; // 시험용 자동 플레이 중에 명령하면 직접 지휘로 바꾼다.
    }

    // 지금 고른 갈래의 맨 앞 거점에서 버티기를 켜거나 끈다.
    public void OrderHold()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        int lane = TacticalCommandManager.I.currentLane;
        if (LaneHold.Toggle(LaneHold.Front(lane)))
            AddAlert(LaneHold.IsHeld(lane) ? $"{LaneMap.Name(lane)} 갈래 맨 앞 거점 버티기" : $"{LaneMap.Name(lane)} 갈래 맨 앞 거점 버티기 해제");
    }

    private void OrderAdvance()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        TacticalCommandManager.I.SetState(TacticalState.Defend);
        TacticalCommandManager.I.OrderAdvance();
        FirstGuide.Advanced = true;
    }

    private void OrderRetreat()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        TacticalCommandManager.I.SetState(TacticalState.Defend);
        TacticalCommandManager.I.OrderRetreat();
    }

    private void OrderLane()
    {
        if (TacticalCommandManager.I == null) return;
        TakeCommand();
        TacticalCommandManager.I.ToggleLane();
    }

    // ───────── 화면 ─────────
    // 종족을 고르기 전에 적 봇의 난이도를 정한다.
    private void OnGUI()
    {
        if (Pip.Active) return; // 작은 창은 전장만 보인다
        if (NextMatch.Loading) return; // 다음 장·판으로 넘어가는 로딩 그림만 보인다
        if (VersusIntro.Holding) return; // IMGUI는 시작 연출 위에 그려지므로 그동안 감춘다
        if (GameSettings.WindowOpen) return; // 업그레이드 창 위에 IMGUI가 겹치지 않게
        if (GameManager.I == null || GameSettings.MenuOpen) return; // 창이 열려 있으면 그 위에 그리지 않는다
        // UILayout의 캔버스와 같은 비율을 써서 좁은 화면에서도 서로 어긋나지 않게 한다.
        // 카메라 구멍을 비운 안전 영역의 왼쪽 위를 (0, 0)으로 삼는다.
        scale = ScreenFit.HudScale;
        GUI.matrix = ScreenFit.HudMatrix;
        if (UILayout.HudFont != null) GUI.skin.font = UILayout.HudFont;
        GUI.skin.button.fontSize = 20;
        GUI.skin.label.fontSize = 20;
        GUI.skin.box.fontSize = 20;
        GUI.skin.label.wordWrap = false;
        float width = ScreenFit.Safe.width / scale;
        HudBlock.Begin();
        if (Lab.Active) // 실험실은 자기 화면만 그린다.
        {
            if (!GameManager.I.isGameStarted) return;
            if (GameManager.I.IsGameOver) return; // 결과 창은 LabResult가 그린다.
            if (Replay.Playing) DrawReplayBar(width);
            else LabHud.Battle(width);
            return;
        }
        if (GameManager.I.IsGameOver) { DrawResult(width); return; }
        if (!GameManager.I.isGameStarted) return;

        if (GameSettings.WindowOpen) return; // 업그레이드 창을 가리지 않는다

        // 고르는 창은 누름을 먼저 받도록 다른 단추보다 앞에서 그린다.
        if (Versus.Active && !Versus.Onlooker) PingUI.DrawChoices(width);
        if (Versus.Active) PingUI.DrawMarkers(width);

        if (Clean)
        {
            GUI.Box(new Rect(width - 250f, 8f, 240f, 34f), "U: 조작 창 다시 보기", OneLine);
            return;
        }

        DrawSituation(width);
        DrawSpeedBar(width);
        guideHeight = !Spectator.Active && !Versus.Active && !Protect.Active && !helpOpen && !notebook ? FirstGuide.Draw(width, 66f) : 0f;
        DrawAlerts();
        DrawPlacement(width);
        DrawWorkPlacement(width);
        if (!notebook) // 수첩 아래의 단추가 먼저 눌리지 않게
        {
            DrawHoldButtons();
            if (ConstructionManager.Picking) DrawOutpostChoices();
            else DrawBuildHere();
            DrawWorkStatus();
        }
        DrawOffscreenThreat(width);
        DrawWorkTip();
        DrawGarrisonTip(width);
        DrawMiniMap();
        if (notebook && !helpOpen && !Spectator.Active) DrawNotebook(width);
        if (Versus.Active) DrawNotice(width);
        else if (Time.timeScale == 0f && !helpOpen && !notebook && !Practice.Talking) DrawPause(width);
        else leaveArmed = surrenderArmed = false;
        if (helpOpen) DrawHelp(width);
    }

    private readonly System.Collections.Generic.Dictionary<string, int> inside = new System.Collections.Generic.Dictionary<string, int>();

    // 거점·본진에 마우스를 대면 안에서 버티는 병력과 수비병을 보여 준다. 적의 거점은 관전할 때만.
    private void DrawGarrisonTip(float width)
    {
        if (helpOpen || notebook || Time.timeScale == 0f || Camera.main == null || GameSettings.MenuOpen) return;
        Vector3 mouse = Input.mousePosition;
        if (HudBlock.Over(mouse) || UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
        Vector2 point = Camera.main.ScreenToWorldPoint(mouse);
        BaseController over = null;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isConstructed && (b.CompareTag("Player") || Spectator.Active) &&
                Vector2.Distance(point, b.transform.position) <= (b.isOutpost ? 2.5f : 4f)) over = b;
        if (over == null) return;

        inside.Clear();
        float health = 0f;
        int ailing = 0;
        void Count(UnitController u)
        {
            string name = u.LinkedData != null ? u.LinkedData.unitName : u.unitType.ToString();
            inside.TryGetValue(name, out int n);
            inside[name] = n + 1;
            health += u.maxHP > 0f ? u.currentHP / u.maxHP : 0f;
            if (u.HasAilment) ailing++;
        }
        foreach (var u in over.garrisonedUnits)
            if (u != null && !u.isDead) Count(u);
        int sheltered = 0;
        foreach (var pair in inside) sheltered += pair.Value;
        int guards = SpawnManager.CastleCount(over);
        if (sheltered == 0 && guards == 0) return;

        var text = new System.Text.StringBuilder(sheltered > 0 ? $"안에서 버티는 중 {sheltered}명" : "버티는 병력 없음");
        foreach (var pair in inside) text.Append('\n').Append(pair.Key).Append(' ').Append(pair.Value);
        if (sheltered > 0) text.Append($"\n평균 체력 {Mathf.RoundToInt(100f * health / sheltered)}%").Append(ailing > 0 ? $" · 상태 이상 {ailing}명" : "");
        if (guards > 0) text.Append($"\n수비병 {guards}명");

        var style = GuiStyles.From(GUI.skin.box, (s, _) => { s.fontSize = 18; s.alignment = TextAnchor.UpperLeft; s.wordWrap = false; s.padding = new RectOffset(12, 12, 8, 8); });
        var content = new GUIContent(text.ToString());
        Vector2 size = style.CalcSize(content);
        float tall = ScreenFit.Safe.height / scale;
        var finger = ScreenFit.ToHud(mouse);
        float x = finger.x + 24f, y = finger.y + 24f;
        if (x + size.x > width - 8f) x -= size.x + 48f;
        if (y + size.y > tall - 8f) y -= size.y + 48f;
        GUI.Box(new Rect(x, y, size.x, size.y), content, style);
    }

    private readonly List<Vector2> pings = new List<Vector2>();

    private void DrawMiniMap()
    {
        // 건물을 놓는 중이거나 도움말·일시정지 화면에서는 감춘다.
        if (helpOpen || Time.timeScale == 0f && !Practice.Talking || RoadWorks.Placing || (SpawnManager.I != null && SpawnManager.I.PlacingDefense)) return;
        pings.Clear();
        foreach (var a in alerts)
            if (a.hasPlace && Time.unscaledTime - a.time <= 6f) pings.Add(new Vector2(a.x, a.y));
        MiniMap.Draw(pings, (y, x) =>
        {
            // 핑을 찍는 중이면 작은 지도의 그 자리에 찍는다.
            if (Pings.Usable && (Pings.Armed || Event.current.alt)) { if (Event.current.type == EventType.MouseDown) Pings.Open(new Vector2(x, y)); return; }
            LookAt(y, x); FirstGuide.UsedMap = true;
        });
    }

    // 성채 유닛 배치 중: 고를 수 있는 본진·거점 위에 표시를 띄운다.
    private void DrawPlacement(float width)
    {
        var spawn = SpawnManager.I;
        if (spawn == null || !spawn.PlacingDefense || Camera.main == null) return;
        GUI.Box(new Rect((width - 720f) * 0.5f, 230f, 720f, 40f), $"수비병을 둘 본진·거점을 클릭 ({spawn.DefensePriceText}) · {(TouchInput.Active ? "길게 눌러" : "우클릭/Esc")} 취소", OneLine);
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag("Player")) continue;
            Vector3 at = Camera.main.WorldToScreenPoint(b.transform.position);
            var rect = new Rect(ScreenFit.ToHud(at).x - 85f, ScreenFit.ToHud(at).y - 20f, 170f, 40f);
            if (Covers(rect)) continue;
            int count = SpawnManager.CastleCount(b);
            Color old = GUI.color;
            if (rect.Contains(Event.current.mousePosition)) GUI.color = Color.yellow;
            GUI.Box(rect, count > 0 ? $"▼ 여기에 배치 ({count})" : "▼ 여기에 배치");
            GUI.color = old;
        }
    }

    // 길목 건물 배치 중: 지을 수 있는 길목 한가운데에 표시를 띄운다.
    private void DrawWorkPlacement(float width)
    {
        if (!RoadWorks.Placing || Camera.main == null) return;
        string name = RoadWorks.NameOf(GameManager.I.playerRace);
        GUI.Box(new Rect((width - 760f) * 0.5f, 230f, 760f, 40f), $"{name}을 지을 길목을 클릭 (철 {RoadWorks.Price}) · Shift 연속 · {(TouchInput.Active ? "길게 눌러" : "우클릭/Esc")} 취소", OneLine);
        foreach (var seg in RoadWorks.Segments)
        {
            bool mine = seg.Occupied && seg.work.CompareTag("Player");
            if (!mine && !RoadWorks.CanBuild("Player", seg)) continue;
            Vector3 at = Camera.main.WorldToScreenPoint(seg.at);
            var rect = new Rect(ScreenFit.ToHud(at).x - 60f, ScreenFit.ToHud(at).y - 20f, 120f, 40f);
            if (Covers(rect)) continue; // 튜토리얼 말풍선 같은 창 위에는 그리지 않는다
            Color old = GUI.color;
            if (rect.Contains(Event.current.mousePosition)) GUI.color = Color.yellow;
            GUI.Box(rect, mine ? "X 철거" : $"▼ {name}");
            GUI.color = old;
        }
        var data = RoadWorks.DataOf(GameManager.I.playerRace);
        if (data != null) GUI.Box(new Rect((width - 760f) * 0.5f, 274f, 760f, 36f), data.description + "  (내 건물을 누르면 철거, 75 환급)", OneLine);
    }

    // 하나라도 풀려 있으면 모두 버티고, 모두 버티는 중이면 모두 푼다.
    private void HoldEverywhere()
    {
        var mine = BaseController.activeBases.FindAll(b => b != null && b.isConstructed && b.CompareTag("Player"));
        bool on = mine.Exists(b => !LaneHold.IsHeld(b));
        LaneHold.SetAll("Player", on);
        AddAlert(on ? "모든 거점 버티기" : "모든 거점 버티기 해제");
    }

    // 확대해서 보는 동안 화면 밖의 아군 건물이 공격받으면 가장자리에 방향을 알려 준다.
    private void DrawOffscreenThreat(float width)
    {
        if (Spectator.Active || helpOpen || Camera.main == null) return;
        var b = BotHelpers.FindThreatenedBase("Player");
        if (b == null) return;
        Vector3 at = Camera.main.WorldToScreenPoint(b.transform.position);
        if (at.x >= 0f && at.x <= Screen.width && at.y >= 0f && at.y <= Screen.height) return;
        bool left = at.x < Screen.width * 0.5f;
        float y = Mathf.Clamp(ScreenFit.ToHud(at).y, 330f, 620f);
        var rect = new Rect(left ? 210f : width - 330f, y, 320f, 40f); // 왼쪽 끝은 건설 버튼 자리
        for (int i = 0; i < 8 && Covers(rect); i++) rect.y -= 46f;          // 다른 창과 겹치면 위로 비킨다
        Color old = GUI.color;
        GUI.color = new Color(1f, 0.45f, 0.4f);
        string warning = $"{(left ? "◀" : "▶")} {BaseNames.Of(b)} 공격받음";
        if (HudBlock.Button(rect, warning, Fit(GUI.skin.button, warning, rect.width - 20f))) LookAt(b.transform.position.y, b.transform.position.x);
        GUI.color = old;
    }

    // 화면 위 정보창·안내 줄, 또는 아래의 조작 창과 겹치는 자리인가
    private readonly List<RaycastResult> hits = new List<RaycastResult>();

    private bool Covers(Rect rect)
    {
        if (rect.y < 66f + guideHeight + 4f || rect.yMax > ScreenFit.Safe.height / scale - 4f) return true;
        if (MiniMap.Visible && rect.Overlaps(MiniMap.Area)) return true;
        Vector2 low = ScreenFit.ToScreen(rect.x, rect.yMax), high = ScreenFit.ToScreen(rect.xMax, rect.y);
        if (UILayout.OverWindow(Rect.MinMaxRect(low.x, low.y, high.x, high.y))) return true;
        var events = EventSystem.current;
        if (events == null) return false;
        var probe = new PointerEventData(events);
        for (int i = 0; i < 5; i++)
        {
            float x = i == 4 ? rect.center.x : i % 2 == 0 ? rect.x : rect.xMax;
            float y = i == 4 ? rect.center.y : i < 2 ? rect.y : rect.yMax;
            probe.position = ScreenFit.ToScreen(x, y);
            hits.Clear();
            events.RaycastAll(probe, hits);
            // 월드에 놓인 체력바 같은 것은 빼고 화면에 고정된 창만 따진다.
            foreach (var hit in hits)
            {
                var canvas = hit.gameObject != null ? hit.gameObject.GetComponentInParent<Canvas>() : null;
                if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace) return true;
            }
        }
        return false;
    }

    // 거점 단추를 누른 뒤: 지을 수 있는 자리마다 '건설하기' 단추. 화면 밖의 자리는 가장자리에 화살표와 함께 띄운다.
    private void DrawOutpostChoices()
    {
        var build = ConstructionManager.I;
        if (build == null) return;
        if (Spectator.Locked || RoadWorks.Placing || (SpawnManager.I != null && SpawnManager.I.PlacingDefense) ||
            GameManager.I.IsGameOver) { build.SetPicking(false); return; }
        if (helpOpen || Camera.main == null || Time.timeScale == 0f) return;
        var data = build.GetOutpostData(GameManager.I.playerRace);
        if (data == null || ResourceManager.I == null) return;
        var list = build.Choices();
        if (list.Count == 0) { build.SetPicking(false); return; }
        float wide = ScreenFit.Safe.width / scale, tall = ScreenFit.Safe.height / scale, high = TouchInput.Active ? 60f : 48f;
        bool afford = ResourceManager.I.CheckCost(data.ironCost, data.oilCost);
        var used = new List<Rect>();
        foreach (var choice in list)
        {
            Vector2 at = ScreenFit.ToHud(Camera.main.WorldToScreenPoint(choice.at));
            string name = choice.spot == null ? "본진" : data.unitName;
            string label = choice.resume ? $"{name} 공사 이어하기" : afford ? $"{name} 건설하기 · 철 {data.ironCost}" : $"{name}: 철 {data.ironCost} 필요";
            float width = Mathf.Max(240f, GUI.skin.button.CalcSize(new GUIContent(label)).x + 36f);
            if (at.x < 0f) { label = "◀ " + label; width += 30f; }
            else if (at.x > wide) { label += " ▶"; width += 30f; }
            var rect = new Rect(Mathf.Clamp(at.x - width * 0.5f, 8f, wide - width - 8f),
                                Mathf.Clamp(at.y - high * 0.5f, 70f + guideHeight, tall - high - 8f), width, high);
            // 창이나 다른 단추에 가리면 위아래로 비켜서 놓는다. 고르는 중이므로 숨기지는 않는다.
            float y = rect.y;
            for (int i = 1; i <= 12 && (Covers(rect) || used.Exists(u => u.Overlaps(rect))); i++)
                rect.y = y + (i % 2 == 1 ? -1f : 1f) * ((i + 1) / 2) * (high + 6f);
            if (Covers(rect)) rect.y = y;
            used.Add(rect);
            GUI.enabled = choice.resume || afford;
            if (HudBlock.Button(rect, label))
            {
                GUI.enabled = true;
                TakeCommand();
                if (build.Pick(choice)) AddAlert("거점 건설 지시", choice.at.y, choice.at.x);
                return; // 목록이 바뀌었다
            }
            GUI.enabled = true;
        }
    }

    // 내 병력이 먼저 가 있는 빈 거점 자리에는 '여기에 거점 짓기' 버튼이 뜬다.
    private void DrawBuildHere()
    {
        var build = ConstructionManager.I;
        if (Spectator.Locked || helpOpen || Camera.main == null || build == null || RoadWorks.Placing) return;
        if (Time.timeScale == 0f) return; // 일시정지 창·지난 알림·설명 창 위에 겹치지 않게
        if (SpawnManager.I != null && SpawnManager.I.PlacingDefense) return;
        var data = build.GetOutpostData(GameManager.I.playerRace);
        if (data == null || ResourceManager.I == null) return;
        foreach (var spot in build.constructionSpots)
        {
            if (spot == null || spot.isOccupied || !spot.Allows("Player") || TeamMate.Owns(spot) || string.IsNullOrEmpty(spot.owner) && !ArmyAt(spot.transform.position)) continue;
            Vector3 at = Camera.main.WorldToScreenPoint(spot.transform.position);
            if (at.x < 0f || at.x > Screen.width) continue;
            bool afford = ResourceManager.I.CheckCost(data.ironCost, data.oilCost);
            string label = afford ? $"여기에 거점 짓기 · 철 {data.ironCost}" : $"거점 짓기: 철 {data.ironCost} 필요";
            float width = Mathf.Max(240f, GUI.skin.button.CalcSize(new GUIContent(label)).x + 36f); // 글자가 잘리지 않는 폭
            var rect = new Rect(ScreenFit.ToHud(at).x - width * 0.5f, ScreenFit.ToHud(at).y - 22f, width, 44f);
            if (Covers(rect)) continue;
            GUI.enabled = afford;
            if (HudBlock.Button(rect, label))
            {
                TakeCommand();
                if (build.TryBuildAt(spot)) AddAlert("거점 건설 지시", spot.transform.position.y, spot.transform.position.x);
            }
            GUI.enabled = true;
        }
    }

    // 공사 중인 내 길목 건물 위에 일꾼이 어디까지 왔는지(적 목책은 미완성이라는 것을) 적는다. 일꾼이 지어야만 올라간다.
    private void DrawWorkStatus()
    {
        if (Spectator.Active || helpOpen || Camera.main == null) return;
        foreach (var seg in RoadWorks.Segments)
        {
            if (!seg.Occupied || !seg.work.UnderConstruction) continue;
            var work = seg.work;
            // 적의 짓는 중인 목책은 아직 아무도 막지 않으므로, 보이는 곳이면 미완성이라고 적는다.
            bool mine = work.CompareTag("Player");
            if (!mine && (work.unitType != UnitType.Palisade || (FogView.Active && !FogOfWar.Sees(0, seg.at)))) continue;
            Vector3 at = Camera.main.WorldToScreenPoint(seg.at + Camera.main.transform.up * 2.4f);
            if (at.x < 0f || at.x > Screen.width) continue;
            var rect = new Rect(ScreenFit.ToHud(at).x - 100f, ScreenFit.ToHud(at).y - 40f, 200f, 42f);
            if (Covers(rect)) continue;
            string text = !mine ? $"미완성 목책 {work.BuildPercent}%" : work.BeingBuilt ? $"짓는 중 {work.BuildPercent}%" : work.HasBuilder ? "일꾼 오는 중" : "일꾼 기다림";
            GUI.Box(rect, text, OneLine); // 위아래가 잘리지 않게 가운데 한 줄
        }
    }

    private static bool ArmyAt(Vector3 point)
    {
        foreach (var u in UnitController.activeUnits)
            if (ArmySquads.IsArmy(u) && ((Vector2)(u.transform.position - point)).sqrMagnitude <= 49f) return true;
        return false;
    }

    // 아군 본진과 거점마다 위에 버티기 버튼을 둔다.
    private void DrawHoldButtons()
    {
        if (Spectator.Locked || helpOpen || Camera.main == null || RoadWorks.Placing) return;
        if (SpawnManager.I != null && SpawnManager.I.PlacingDefense) return;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag("Player")) continue;
            Vector3 at = Camera.main.WorldToScreenPoint(b.transform.position + Camera.main.transform.up * (b.isOutpost ? 4.2f : 5.8f));
            if (at.x < 0f || at.x > Screen.width) continue;
            bool on = LaneHold.IsHeld(b);
            float tall = TouchInput.Active ? 52f : 36f;
            var rect = new Rect(ScreenFit.ToHud(at).x - 80f, ScreenFit.ToHud(at).y - tall * 0.5f, 160f, tall);
            if (Covers(rect))
            {
                Vector3 below = Camera.main.WorldToScreenPoint(b.transform.position - Camera.main.transform.up * (b.isOutpost ? 4.8f : 6.4f));
                rect.y = ScreenFit.ToHud(below).y - tall * 0.5f;
                if (Covers(rect)) continue;
            }
            Color old = GUI.color;
            int inside = 0;
            foreach (var u in b.garrisonedUnits)
                if (u != null && !UnitKinds.IsWorker(u.unitType)) inside++;
            int near = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.CompareTag("Enemy") && !u.IsStaticUnit && FogOfWar.Sees(0, u.transform.position) &&
                    (u.transform.position - b.transform.position).sqrMagnitude < 144f) near++;
            bool threatened = near > 0;
            if (on) GUI.color = new Color(1f, 0.75f, 0.25f);
            else if (threatened) GUI.color = new Color(1f, 0.45f, 0.4f);
            string label = on ? (inside > 0 ? $"버티기 해제 ({inside})" : "버티기 해제") : threatened ? $"버티기 (적 {near})" : "버티기";
            if (HudBlock.Button(rect, label)) LaneHold.Toggle(b);
            GUI.color = old;
        }
    }

    // 길목 건물에 마우스를 올리면 유닛과 같은 정보창에 보여 준다. 따로 뜨는 상자는 없다.
    private UnitController tipped;

    private void DrawWorkTip()
    {
        if (Camera.main == null || UnitInfoPanel.I == null || Event.current.type != EventType.Repaint) return;
        Vector3 point = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        Vector3 up = Camera.main.transform.up;
        UnitController hovered = null;
        foreach (var seg in RoadWorks.Segments)
        {
            if (!seg.Occupied) continue;
            var w = seg.work;
            Vector3 rel = point - seg.at;
            rel.z = 0f;
            // 목책은 길을 가로지르는 긴 모양, 나머지는 건물 몸통 둘레
            bool over = w.unitType == UnitType.Palisade
                ? Mathf.Abs(Vector3.Dot(rel, seg.along)) < 1.3f && Mathf.Abs(rel.x * -seg.along.y + rel.y * seg.along.x) < 4.2f
                : (rel - up * 0.7f).magnitude < 1.5f;
            if (!over || (!w.CompareTag("Player") && FogView.Active && !FogOfWar.Sees(0, seg.at))) continue;
            hovered = w;
            break;
        }
        if (hovered != null) UnitInfoPanel.I.ShowDynamicUnitInfo(hovered);
        else if (tipped != null) UnitInfoPanel.I.HideInfo();
        tipped = hovered;
    }

    // 멀티 대전: 멈춤, 끊김, 무효를 가운데에 알린다. 전장은 가리지 않게 작게 띄운다.
    private void DrawNotice(float width)
    {
        string words = Versus.Notice;
        if (words == null || helpOpen || notebook) return;
        const float W = 640f;
        float left = (width - W) * 0.5f;
        bool mine = Versus.PausedBy == 0 && !Versus.Onlooker && !Versus.Waiting && !Versus.Redialing;
        bool button = mine || Versus.Voided;
        var area = new Rect(left, 420f, W, button ? 124f : 64f);
        HudBlock.Add(area);
        GUI.Box(area, "");
        GUI.Box(area, "");
        GUI.Label(new Rect(left + 10f, 432f, W - 20f, 40f), words, GuiStyles.From(GUI.skin.label, (s, _) => { s.alignment = TextAnchor.MiddleCenter; s.fontSize = 22; }));
        if (!button) return;
        if (!HudBlock.Button(new Rect(left + W * 0.5f - 130f, 482f, 260f, 50f), Versus.Voided ? "로비로" : TouchInput.Active ? "계속하기" : "계속하기 (Space)")) return;
        if (Versus.Voided) Versus.Quit(); else TimeManager.I.TogglePause();
    }

    // 멀티 대전의 위쪽 단추: 배속 대신 남은 일시정지, 항복, 도움말
    private float surrenderAt = -9f;

    private void DrawVersusBar(float width)
    {
        if (Replay.Playing) { DrawReplayBar(width); return; }
        bool watching = Versus.Onlooker;
        if (HudBlock.Button(new Rect(width - 68f, 10f, 58f, Bar), TouchInput.Active ? "메뉴" : "?"))
        {
            if (TouchInput.Active) MenuUI.ToggleSettings(); else helpOpen = !helpOpen;
        }
        bool armed = Time.unscaledTime - surrenderAt < 3f;
        string give = watching ? armed ? Versus.Refereeing ? "한 번 더: 방 닫기" : "한 번 더: 나가기" : "나가기" : armed ? LaneMap.Team ? "한 번 더: 찬성" : "한 번 더: 항복" : LaneMap.Team ? "항복 투표" : "항복";
        if (HudBlock.Button(new Rect(width - 252f, 10f, 180f, Bar), give))
        {
            if (!armed) surrenderAt = Time.unscaledTime;
            else { surrenderAt = -9f; if (watching) Versus.Quit(); else Versus.Surrender(); }
        }
        if (watching) return;
        if (HudBlock.Button(new Rect(width - 582f, 10f, 92f, Bar), Pings.Armed ? "[핑]" : TouchInput.Active ? "핑" : "핑 Alt"))
        {
            if (Pings.Armed || Pings.Choosing.HasValue) Pings.Cancel(); else Pings.Armed = true;
        }
        if (HudBlock.Button(new Rect(width - 386f, 10f, 130f, Bar), Versus.PausedBy == 0 ? "계속" : $"정지 ({Versus.PausesLeft[0]})")) TimeManager.I.TogglePause();
        if (HudBlock.Button(new Rect(width - 482f, 10f, 92f, Bar), notebook ? "[수첩]" : TouchInput.Active ? "수첩" : "수첩 O")) notebook = !notebook;
    }

    // 다시 보기의 위쪽 단추와 지금 시각
    private void DrawReplayBar(float width)
    {
        if (HudBlock.Button(new Rect(width - 108f, 10f, 98f, Bar), "나가기")) Replay.Stop();
        if (HudBlock.Button(new Rect(width - 178f, 10f, 64f, Bar), "+30초")) Replay.Jump(Replay.JUMP);
        if (HudBlock.Button(new Rect(width - 248f, 10f, 64f, Bar), $"x{Replay.Speeds[Replay.Speed]:0}")) Replay.SetSpeed((Replay.Speed + 1) % Replay.Speeds.Length);
        if (HudBlock.Button(new Rect(width - 328f, 10f, 74f, Bar), Replay.Paused ? "재생" : "정지")) Replay.TogglePause();
        if (HudBlock.Button(new Rect(width - 398f, 10f, 64f, Bar), "-30초")) Replay.Jump(-Replay.JUMP);
        // 백과사전·설정은 같은 줄에 둔다. 따로 아래에 두면 오른쪽 정보창을 덮는다.
        if (HudBlock.Button(new Rect(width - 492f, 10f, 80f, Bar), "설정")) MenuUI.ToggleSettings();
        if (HudBlock.Button(new Rect(width - 616f, 10f, 116f, Bar), "백과사전")) MenuUI.ToggleCodex();
        if (HudBlock.Button(new Rect(width - 398f, 62f, 92f, 36f), Replay.Auto ? "[자동]" : "자동")) Replay.Auto = !Replay.Auto;
        var box = new Rect(width - 300f, 62f, 290f, 36f);
        HudBlock.Add(box);
        GUI.Box(box, "");
        float done = Replay.Length > 0f ? Mathf.Clamp01(Replay.At / Replay.Length) : 0f;
        GUI.color = new Color(1f, 0.85f, 0.3f, 0.55f);
        GUI.DrawTexture(new Rect(box.x + 4f, box.y + 4f, (box.width - 8f) * done, box.height - 8f), Texture2D.whiteTexture);
        // 거점을 잃거나 크게 싸운 때: 파랑은 내 편, 빨강은 적의 일
        foreach (var mark in Replay.Marks)
        {
            GUI.color = mark.team == 0 ? new Color(0.1f, 0.35f, 0.95f) : TeamColors.ColorBlind ? new Color(1f, 0.55f, 0f) : new Color(0.9f, 0.15f, 0.1f);
            float x = box.x + 4f + (box.width - 8f) * Mathf.Clamp01(mark.at / Mathf.Max(1f, Replay.Length));
            GUI.DrawTexture(new Rect(x - 1.5f, box.yMax - 11f, 3f, 7f), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
        // 막대를 누르면 그때로 간다.
        var press = Event.current;
        if (press.type == EventType.MouseDown && press.button == 0 && box.Contains(press.mousePosition))
        {
            Replay.Seek(Mathf.Clamp01((press.mousePosition.x - box.x - 4f) / (box.width - 8f)) * Replay.Length);
            press.Use();
        }
        GUI.Label(new Rect(box.x, box.y + 1f, box.width, 30f), $"다시 보기  {Clock(Replay.At)} / {Clock(Replay.Length)}",
                  GuiStyles.From(GUI.skin.label, (s, _) => s.alignment = TextAnchor.MiddleCenter));
    }

    private static bool AutoPause
    {
        get => PlayerPrefs.GetInt("lt.autopause", 1) == 1;
        set => PlayerPrefs.SetInt("lt.autopause", value ? 1 : 0);
    }

    // 혼자 하는 판에서 다른 창으로 넘어가면 멈춘다.
    private void OnApplicationFocus(bool focused)
    {
        if (focused || Versus.Active || !Playing || Arena.Enabled || Pip.Watching || GameSettings.MenuOpen || Time.timeScale == 0f || TimeManager.I == null || !AutoPause) return;
        TimeManager.I.TogglePause();
    }

    private void DrawPause(float width)
    {
        const float W = 560f, B = 182f;
        float left = (width - W) * 0.5f;
        HudBlock.Add(new Rect(left - 12f, 428f, W + 24f, 238f));
        GUI.Box(new Rect(left - 12f, 428f, W + 24f, 238f), "");
        GUI.Box(new Rect(left, 440f, W, 44f), TouchInput.Active ? "일시정지" : "일시정지 (Space로 계속)", OneLine);
        if (HudBlock.Button(new Rect(left, 492f, B, 50f), "계속하기")) { surrenderArmed = leaveArmed = false; TimeManager.I.TogglePause(); }
        if (HudBlock.Button(new Rect(left + 189f, 492f, B, 50f), "환경설정")) MenuUI.ToggleSettings();
        if (HudBlock.Button(new Rect(left + 378f, 492f, B, 50f), "백과사전")) MenuUI.ToggleCodex();
        // 봇 대 봇 관전에는 항복할 편이 없다.
        if (!Arena.Enabled && HudBlock.Button(new Rect(left, 548f, 277f, 50f), surrenderArmed ? (LaneMap.Team ? "한 번 더: 찬성" : "한 번 더: 항복") : LaneMap.Team ? "항복 투표" : "항복"))
        {
            if (!surrenderArmed) { surrenderArmed = true; leaveArmed = false; }
            else { surrenderArmed = false; SurrenderCare.Ask("Player"); }
        }
        float x = Arena.Enabled ? left + 141f : left + 283f;
        if (HudBlock.Button(new Rect(x, 548f, 277f, 50f), leaveArmed ? "한 번 더: 로비로 나가기" : "로비로"))
        {
            if (!leaveArmed) { leaveArmed = true; surrenderArmed = false; }
            else { leaveArmed = false; TimeManager.I.TogglePause(); BackToLobby(); }
        }
        if (HudBlock.Button(new Rect(left, 604f, 277f, 50f), $"BOT 항복: {(SurrenderCare.Enabled ? "켬" : "끔")}")) SurrenderCare.Enabled = !SurrenderCare.Enabled;
        if (HudBlock.Button(new Rect(left + 283f, 604f, 277f, 50f), $"{(TouchInput.Active ? "앱 나가면" : "창 벗어나면")} 정지: {(AutoPause ? "켬" : "끔")}")) AutoPause = !AutoPause;
        HudBlock.Add(new Rect(left - 12f, 388f, W + 24f, 36f));
        GUI.Box(new Rect(left - 12f, 388f, W + 24f, 36f), $"병력 {myArmy}명 · 확장 거점 {myOutposts}곳 · 연구 {Research("Player")}개 · 분당 채집 {MatchStats.Sides[0].outputNow:0}", OneLine);
        DrawHistory(left, 676f, W);
    }

    // 낮은 한 줄 상자: 상자 그림의 위아래 여백 때문에 글자가 잘리지 않게 여백 없이 가운데에 쓴다.
    private static GUIStyle OneLine => GuiStyles.From(GUI.skin.box, (s, _) => { s.padding = new RectOffset(8, 8, 0, 0); s.alignment = TextAnchor.MiddleCenter; s.wordWrap = false; });

    // 지난 알림. 누르면 그곳을 본다.
    private void DrawHistory(float left, float top, float w)
    {
        if (history.Count == 0) return;
        HudBlock.Add(new Rect(left - 12f, top, w + 24f, 40f + history.Count * 40f));
        GUI.Box(new Rect(left - 12f, top, w + 24f, 40f + history.Count * 40f), "");
        GUI.Label(new Rect(left, top + 6f, w, 30f), "지난 알림 (누르면 그곳 보기)");
        var line = GuiStyles.From(GUI.skin.button, (s, _) => { s.alignment = TextAnchor.MiddleLeft; s.fontSize = 18; s.wordWrap = false; s.clipping = TextClipping.Clip; });
        float y = top + 36f;
        for (int i = history.Count - 1; i >= 0; i--, y += 40f)
            if (HudBlock.Button(new Rect(left, y, w, 36f), history[i].text, line) && history[i].hasPlace) LookAt(history[i].y, history[i].x);
    }

    // 명령 버튼은 아래쪽 전술 창에 있고, 여기에는 시간 조절과 도움말만 둔다.
    private void DrawSpeedBar(float width)
    {
        if (Versus.Active) { DrawVersusBar(width); return; }
        string[] labels = { Time.timeScale == 0 && !Practice.Talking ? "재개" : "정지", "x1", "x2", "x4", "x8", TouchInput.Active ? "메뉴" : "?" };
        if (!Spectator.Active && HudBlock.Button(new Rect(width - 10f - (labels.Length + 1) * Slot - 34f, 10f, 92f, Bar), notebook ? "[수첩]" : TouchInput.Active ? "수첩" : "수첩 O")) notebook = !notebook;
        // 눈에 잘 띄는 항복 단추. 잘못 누르지 않게 두 번 눌러야 한다.
        if ((!Spectator.Active || TeamOut.Watching) && !Arena.Enabled && Playing) // 2대2에서 탈락해 지켜볼 때도 항복할 수 있다
        {
            bool armed = Time.unscaledTime < giveUpUntil;
            if (HudBlock.Button(new Rect(width - 10f - (labels.Length + 1) * Slot - 122f, 10f, 80f, Bar), armed ? (LaneMap.Team ? "찬성?" : "확인?") : LaneMap.Team ? "항복표" : "항복"))
            {
                if (armed) SurrenderCare.Ask("Player");
                giveUpUntil = armed ? -1f : Time.unscaledTime + 4f;
            }
        }
        for (int i = 0; i < labels.Length; i++)
        {
            bool current = i >= 1 && i <= 4 && Mathf.Approximately(Time.timeScale, 1 << (i - 1));
            var rect = new Rect(width - 10f - (labels.Length - i) * Slot, 10f, Slot - 4f, Bar);
            if (!HudBlock.Button(rect, current ? $"[{labels[i]}]" : labels[i])) continue;
            if (i == 0) TimeManager.I.TogglePause();
            else if (i == 5) { if (TouchInput.Active) MenuUI.ToggleSettings(); else helpOpen = !helpOpen; } // 손가락에는 단축키 도움말 대신 메뉴
            else TimeManager.I.SetSpeed(i - 1);
        }
    }

    // 전장(특히 적 본진)을 덜 가리도록 낮게 그린다.
    private static float Slot => TouchInput.Active ? 76f : 62f; // 손가락으로 누를 단추는 넓게
    private static float SurrenderLeft => 10f + 7 * Slot + 122f;

    private void DrawSituation(float width)
    {
        int m = (int)(playTime / 60f), s = (int)(playTime % 60f);
        string words = $"{m:00}:{s:00}  |  {(Protect.Active ? "" : $"본진 {Percent(myBaseHp, myBaseMax)}% : {(enemyBaseMax > 0 ? Percent(enemyBaseHp, enemyBaseMax) + "%" : "?")}  |  ")}확장 {myOutposts} : {enemyOutposts}{Seen}  |  병력 {myArmy} : {enemyArmy}{Seen}  |  {(!Versus.Active ? Difficulty.Label : Versus.Onlooker ? $"관전 {(Versus.Room?.Watchers ?? 0) + (Versus.Refereeing ? 1 : 0)}명" : (Versus.Room?.Watchers ?? 0) > 0 ? $"멀티 (관전 {Versus.Room.Watchers})" : "멀티 대전")}";
        // 전투력 막대는 구경할 때만 보인다. 직접 하는 동안에는 글 한 줄만 두고,
        // 창은 글 길이에 맞춰 오른쪽 위의 항복 단추를 덮지 않게 한다.
        bool watching = Spectator.Active;
        float w = watching ? 820f : GUI.skin.label.CalcSize(new GUIContent(words)).x + 32f, high = watching ? 56f : 42f;
        float x = (width - w) * 0.5f;
        if (!watching) x = Mathf.Max(10f, Mathf.Min(x, width - SurrenderLeft - 8f - w));
        HudBlock.Add(new Rect(x, 4, w, high));
        GUI.Box(new Rect(x, 4, w, high), "");
        GUI.Label(new Rect(x + 14, 9, w - 20, 30), words);
        if (!watching) return;

        float total = myPower + enemyPower;
        float share = total > 0 ? myPower / total : 0.5f;
        Color old = GUI.color;
        GUI.color = new Color(0.3f, 0.6f, 1f);
        GUI.DrawTexture(new Rect(x + 12, 44, (w - 24) * share, 8), Texture2D.whiteTexture);
        GUI.color = TeamColors.Enemy(new Color(1f, 0.35f, 0.3f));
        GUI.DrawTexture(new Rect(x + 12 + (w - 24) * share, 44, (w - 24) * (1f - share), 8), Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static string Seen => FogView.Active ? "(확인)" : "";

    private static int Percent(float value, float max) => max > 0 ? Mathf.CeilToInt(100f * Mathf.Clamp01(value / max)) : 0;

    private UpgradeUI upgradeWindow;
    private float guideHeight;

    private void DrawAlerts()
    {
        // 업그레이드 창이나 정찰 수첩이 열려 있으면 알림이 창을 가리지 않게 숨긴다.
        if (notebook) return;
        if (upgradeWindow == null) upgradeWindow = FindFirstObjectByType<UpgradeUI>();
        if (upgradeWindow != null && upgradeWindow.uiPanel != null && upgradeWindow.uiPanel.activeSelf) return;

        float y = Arena.Enabled && Arena.Played + (Arena.Running ? 1 : 0) > 0 ? 114f : 66f + guideHeight; // 대결 현황판이나 첫 게임 안내 아래
        if (ModeStage.BannerShowing) y = Mathf.Max(y, (ModeStage.BANNER_BOTTOM + 8f) / ScreenFit.Boost);
        float protectPanel = ProtectUI.Bottom;
        if (protectPanel > 0f) y = Mathf.Max(y, (protectPanel - (Screen.height - ScreenFit.Safe.yMax)) / scale + 6f); // "나를 지켜라!" 안내 판 아래
        // 지도를 덜 가리도록 최신 세 줄만 6초 동안 보여 준다.
        int older = alerts.FindAll(a => Time.unscaledTime - a.time <= 6f).Count - 3;
        int closed = -1;
        for (int i = 0; i < alerts.Count; i++)
        {
            var alert = alerts[i];
            if (Time.unscaledTime - alert.time > 6f || older-- > 0) continue;
            // 글자가 잘리지 않게 길이에 맞춰 넓히고, 화면보다 길면 두 줄로 접는다.
            float screen = ScreenFit.Safe.width / scale;
            var style = GuiStyles.From(GUI.skin.button, (s, _) => s.wordWrap = true);
            var content = new GUIContent(alert.text);
            float wide = GuiStyles.From(style, (s, _) => s.wordWrap = false).CalcSize(content).x + 32f;
            float w = Mathf.Min(screen - 40f, Mathf.Max(600f, wide));
            float h = Mathf.Max(36f, style.CalcHeight(content, w) + 6f);
            if (HudBlock.Button(new Rect((screen - w) * 0.5f, y, w, h), content, style))
            {
                if (alert.hasPlace) LookAt(alert.y, alert.x);
                closed = i; // 누른 알림은 닫는다
            }
            y += h + 4f;
        }
        if (closed >= 0) alerts.RemoveAt(closed);
    }

    private void DrawHelp(float width)
    {
        string help =
            $"조작 방법\n\n{Hotkeys.Name(Hotkeys.Act.Hold)} 버티기   {Hotkeys.Name(Hotkeys.Act.Advance)} 전진   {Hotkeys.Name(Hotkeys.Act.Retreat)} 후퇴   {Hotkeys.Name(Hotkeys.Act.Lane)} 갈래 바꾸기\n" +
            "전진과 후퇴는 거점 한 칸씩, 적은 범위 안에서 알아서 상대\n" +
            "명령을 받으면 싸우던 것을 두고 먼저 따름 (전진은 3초 뒤 다시 교전)\n" +
            "분대는 방패, 근접, 원거리, 지원 순으로 줄 맞춰 이동\n" +
            $"거점 위 버튼: 그 거점만 버티기   {Hotkeys.Name(Hotkeys.Act.HoldTop)}/{Hotkeys.Name(Hotkeys.Act.HoldBottom)}: 맨 앞   Shift+{Hotkeys.Name(Hotkeys.Act.Hold)}: 모두\n" +
            "버티기로 거점에 들어가면 체력·보호막이 초당 5%씩 차고, 3초 뒤 상태 이상이 풀립니다\n" +
            "WASD·가운데 끌기: 이동   휠: 확대·축소   Home: 전체   Z: 일꾼 창   Ctrl+5~8: 분대 갈래\n" +
            "Alt+5~8 분대 보기   9 / 0: 모든 분대 전진·후퇴   U: 창 숨기기   Shift+WASD: 빠르게\n" +
            "Space 일시정지   Tab 배속 (Shift: 거꾸로)   1~4 배속(1, 2, 4, 8배)\n" +
            "5~8 분대 전진   Shift+5~8 분대 후퇴\n" +
            $"{Hotkeys.Name(Hotkeys.Act.Castle)} 수비병 배치   {Hotkeys.Name(Hotkeys.Act.Work)} 길목 건물 (Shift+클릭: 연속)\n" +
            "건물 안 병력은 무적   중앙 거점은 자원 2배\n" +
            "승전보: 아군 거점 원 안에서 적을 처치하면 체력 5% 회복\n" +
            "감시탑(" + Hotkeys.Name(Hotkeys.Act.Tower) + "): 중앙 거점을 지으면 연결 길이 열림. 차지하면 사거리 27 안이 보이고 1분마다 보급 (오른쪽 클릭: 생산 병력 집결)\n" +
            "수리(휴머닉, Z 일꾼 창): 거점 먼저, 다음 붙은 길목 건물. 다시 누르면 중지\n" +
            "화면 가장자리로도 카메라 이동\n" +
            "B 본진   H 적 본진   Esc 창 닫기   알림 누르기: 보고 닫기\n" +
            $"{Hotkeys.Name(Hotkeys.Act.Produce)} 누른 채 1~9, 0: 생산 (Shift: 5개)\n" +
            "K 작은 지도(확대할 때, 항상, 끔)   작은 지도 누르기·끌기: 그곳 보기\n" +
            "대기 병력 아이콘을 분대 칸에 끌어 놓아 편성\n" +
            "분대 칸 누르기: 그곳 보기   오른쪽 클릭: 해산\n" +
            "Shift+클릭 5개 예약   Backspace 취소   Shift+Backspace 모두 취소\n" +
            "I 백과사전   F1 봇 상태   F2 이 도움말   M 소리 끄기   F9 봇 대 봇\n" +
            "관전: F3 자동 카메라   F5·Home 전체   F6 싸움   F7 정보창   F8 시야\n" +
            "관전: 유닛 누르기 따라보기   Z·X 거점, C·V 분대(거듭: 다음)   U 숨기기\n" +
            "F4: 다친 유닛의 체력바만 보기\n" +
            "아군 거점 오른쪽 클릭: 병력과 일꾼의 집결지 정하기/해제\n\n" +
            "생산, 연구, 확장, 일꾼은 직접 눌러서 합니다.\n" +
            "길목 건물은 일꾼이 가서 짓고, 적은 건물보다 유닛을 먼저 칩니다.\n" +
            "N 알림 자리(거듭: 이전)   , 길목 건물   . 쉬는 일꾼   Ctrl+9 분대 갈래 모두\n" +
            "근접 유닛은 공중 유닛을 공격할 수 없습니다.\n" +
            $"감시탑: Shift+{Hotkeys.Name(Hotkeys.Act.Tower)} 모든 분대, Alt+{Hotkeys.Name(Hotkeys.Act.Tower)} 보기, 탑 누르기로도 보냄\n" +
            $"O 정찰 수첩   Shift+F5~F8 화면 저장, F5~F8 이동\nShift+분대 칸: 대기 병력 전부 편성   교전 방식 {Hotkeys.Name(Hotkeys.Act.Stance)}: 자동, 집중, 분산   병력이 가 있는 빈 자리에는 거점 짓기 단추가 뜸";
        var sheet = GuiStyles.From(GUI.skin.box, (s, _) => { s.wordWrap = true; s.fontSize = 18; });
        float tall = sheet.CalcHeight(new GUIContent(help), 720f) + 12f;
        float top = Mathf.Max(8f, (ScreenFit.Safe.height / scale - tall - 60f) * 0.5f);
        HudBlock.Add(new Rect((width - 720f) * 0.5f, top, 720f, tall));
        GUI.Box(new Rect((width - 720f) * 0.5f, top, 720f, tall), help, sheet);

    }

    private static readonly GUIContent measured = new GUIContent();

    // 글이 칸보다 길면 들어갈 때까지 글자를 줄인다.
    private static GUIStyle Fit(GUIStyle style, string text, float width)
    {
        var probe = GuiStyles.From(style, (s, _) => { }); // 재어 보는 데만 쓴다
        int size = style.fontSize > 0 ? style.fontSize : GUI.skin.label.fontSize;
        measured.text = text;
        for (probe.fontSize = size; size > 14 && probe.CalcSize(measured).x > width; probe.fontSize = size) size--;
        return GuiStyles.From(style, (s, fit) => s.fontSize = fit, size);
    }

    private void DrawResult(float width)
    {
        bool watched = Arena.Enabled || Versus.Onlooker;
        bool win = GameManager.I.PlayerWon;
        // 결과 창을 잠깐 접고 마지막 전장을 볼 수 있다.
        if (resultFolded)
        {
            if (HudBlock.Button(new Rect((width - 260f) * 0.5f, 126f, 260f, 46f), "결과 다시 보기")) resultFolded = false;
            return;
        }
        var box = new Rect((width - 760f) * 0.5f, 126f, 760f, 846f); // 단추 두 줄까지 창 안에 담는다
        GUI.Box(box, "");
        GUI.Box(box, ""); // 뒤의 전장이 비치지 않게 겹쳐 그린다

        var title = GuiStyles.From(GUI.skin.label, (s, _) => { s.fontSize = 30; s.alignment = TextAnchor.MiddleCenter; });
        var head = GuiStyles.From(GUI.skin.label, (s, _) => { s.fontSize = 22; s.alignment = TextAnchor.MiddleCenter; });
        var cell = GuiStyles.From(GUI.skin.label, (s, _) => s.alignment = TextAnchor.MiddleCenter);
        string mirror = GameManager.I.playerRace == GameManager.I.enemyRace ? "   [미러전]" : "";
        string headline = watched ? Sides.Team(win ? 0 : 1) + " 승리" : win ? $"승리: {Sides.Team(1)} 본진을 파괴했습니다" : $"패배: {Sides.Team(0)} 본진이 파괴되었습니다";
        if (SurrenderCare.Who != null && !Versus.Active)
            headline = watched ? $"{Sides.Team(win ? 0 : 1)} 승리 ({Sides.Team(win ? 1 : 0)} 항복)" : win ? $"승리: {Sides.Subject(Sides.Team(1))} 항복했습니다"
                : SurrenderCare.Voted ? "패배: 투표로 항복 (BOT 팀원 찬성)" : "패배: 항복했습니다";
        if (Challenge.Active) headline = (win ? "도전 성공: " : "도전 실패: ") + Challenge.Name;
        if (Challenge.MoreStages) headline = $"세 종족 도전: 다음 상대는 {Challenge.StageName} (다시 시작)";
        if (Practice.Completed) headline = $"튜토리얼 완료: {Practice.Name}";
        if (Modes.Active && Modes.Result.Length > 0) headline = Modes.Result;
        if (Replay.Playing) headline = win ? $"다시 보기 끝: {Sides.Team(0)} 승리" : $"다시 보기 끝: {Sides.Team(1)} 승리";
        else if (Versus.Active) headline = Versus.Headline(win);
        else if (watched && Arena.Games > 1) headline += $"   (연속 대전 {Arena.MyWins} : {Arena.EnemyWins})";
        // 누가 이겼는지만 크게 쓰고, 항복·연속 대전 점수·미러전은 아랫줄에 작게 적는다. 한 줄에 다 쓰면 양옆이 잘린다.
        int cut = headline.IndexOf(" (");
        string main = cut < 0 ? headline : headline.Substring(0, cut).TrimEnd();
        string extra = ((cut < 0 ? "" : headline.Substring(cut).Trim()) + mirror).Trim();
        float inner = box.width - 24f;
        GUI.Label(new Rect(box.x + 12f, box.y + (extra.Length > 0 ? 6f : 10f), inner, 40f), main, Fit(title, main, inner));
        if (extra.Length > 0)
        {
            var small = GuiStyles.From(cell, (s, _) => s.fontSize = 18);
            GUI.Label(new Rect(box.x + 12f, box.y + 40f, inner, 24f), extra, Fit(small, extra, inner));
        }
        GUI.Label(new Rect(box.x, box.y + (extra.Length > 0 ? 62f : 52f), box.width, extra.Length > 0 ? 26f : 30f), $"경기 시간  {(int)(playTime / 60f):00}:{(int)(playTime % 60f):00}   |   {Career()}", cell);

        float labelX = box.x + 290f, leftX = box.x + 20f, rightX = box.x + 470f;
        // 글자색은 스타일에서 정한다. 테마의 어두운 글자에 GUI.color를 곱하면 색이 보이지 않는다.
        GUI.Label(new Rect(leftX, box.y + 88f, 270f, 32f), Sides.Team(0), Tinted(head, new Color(0.05f, 0.3f, 0.75f)));
        GUI.Label(new Rect(rightX, box.y + 88f, 270f, 32f), Sides.Team(1) + (watched || Versus.Active ? "" : $" · {Difficulty.Name(Difficulty.Of(1))}"), Tinted(head, TeamColors.ColorBlind ? new Color(0.72f, 0.36f, 0f) : new Color(0.75f, 0.1f, 0.08f)));
        var best = Tinted(cell, new Color(0.8f, 0.36f, 0f));
        best.fontStyle = FontStyle.Bold;

        var a = MatchStats.Sides[0];
        var b = MatchStats.Sides[1];
        float y = box.y + 122f;
        DrawResultTools(box, headline, a, b);
        string tip = watched || Versus.Active || Practice.Active ? null : MatchStats.NextTip(playTime, Research("Player"));
        var fresh = Achievements.Fresh;
        // 새 업적이 있으면 그 줄에 업적을 보여 주고, 없을 때만 다음에 해 볼 것을 알려 준다.
        string note = Replay.Playing ? "지난 경기를 다시 본 것입니다. 전적에는 남지 않습니다."
            : Versus.Active ? Versus.RoomLine
            : !watched && fresh.Count > 0
            ? $"새 업적({Achievements.Count}/{Achievements.All.Length}): " + string.Join(", ", fresh.GetRange(0, Mathf.Min(3, fresh.Count))) + (fresh.Count > 3 ? $" 외 {fresh.Count - 3}개" : "")
            : !watched && Records.Fresh.Length > 0 ? Records.Fresh
            : !watched && StrategyDex.Fresh.Length > 0 ? StrategyDex.Fresh
            : watched && Forecast.Fresh.Length > 0 ? Forecast.Fresh
            : Practice.Completed && Practice.Current + 1 < Practice.All.Length ? $"다음 장: {Practice.All[Practice.Current + 1].name}"
            : Challenge.Active && !win ? $"시련: {Challenge.All[Challenge.Current].trial}. 다시 시작하면 같은 도전입니다."
            : tip != null ? "다음에 해 볼 것: " + tip : null;
        if (note != null) GUI.Label(new Rect(box.x + 10f, box.y + 702f, box.width - 20f, 30f), note, Fit(Tinted(cell, new Color(0.05f, 0.3f, 0.75f)), note, box.width - 20f));
        if (resultView == 1) { DrawArmyGraph(box, a, b); DrawResultButtons(box); return; }
        if (resultView == 2) { DrawTimeline(box); DrawResultButtons(box); return; }
        // 두 편 가운데 더 큰 수치는 주황색 굵은 글씨로 눈에 띄게 한다.
        void Row(string name, string left, string right)
        {
            bool numbers = int.TryParse(left, out int l) & int.TryParse(right, out int r);
            GUI.Label(new Rect(leftX, y, 270f, 30f), left, numbers && l > r ? best : cell);
            GUI.Label(new Rect(rightX, y, 270f, 30f), right, numbers && r > l ? best : cell);
            GUI.Label(new Rect(labelX, y, 180f, 30f), name, cell);
            y += 26.2f;
        }
        string HomeHealth(string tag)
        {
            var home = BaseController.activeBases.Find(x => x != null && !x.isOutpost && x.CompareTag(tag));
            return home == null || home.currentHP <= 0f ? "0%" : $"{Mathf.CeilToInt(100f * home.currentHP / home.maxHP)}%";
        }
        if (!Protect.Active) Row("남은 본진 체력", HomeHealth("Player"), HomeHealth("Enemy"));
        Row("획득한 철", $"{a.iron}", $"{b.iron}");
        Row("획득한 기름", $"{a.oil}", $"{b.oil}");
        Row("생산한 병력", $"{a.army}", $"{b.army}");
        Row("생산한 일꾼", $"{a.workers}", $"{b.workers}");
        Row("가장 많이 뽑음", a.Favorite(), b.Favorite());
        Row("최대 병력", $"{a.peakArmy}", $"{b.peakArmy}");
        Row("처치한 적", $"{a.kills}", $"{b.kills}");
        Row("손실한 병력", $"{a.lostArmy}", $"{b.lostArmy}");
        Row("손실한 일꾼", $"{a.lostWorkers}", $"{b.lostWorkers}");
        Row("가한 피해", $"{Mathf.RoundToInt(a.damage)}", $"{Mathf.RoundToInt(b.damage)}");
        Row("수리한 체력", $"{Mathf.RoundToInt(a.repaired)}", $"{Mathf.RoundToInt(b.repaired)}");
        Row("지은 길목 건물", $"{a.works}", $"{b.works}");
        Row("부순 길목 건물", $"{a.razed}", $"{b.razed}");
        Row("배치한 수비병", $"{a.castles}", $"{b.castles}");
        Row("지은 거점", $"{a.outpostsBuilt}", $"{b.outpostsBuilt}");
        Row("첫 거점 시각", Clock(a.firstOutpost), Clock(b.firstOutpost));
        Row("중앙 점유(초)", $"{Mathf.RoundToInt(a.centerSeconds)}", $"{Mathf.RoundToInt(b.centerSeconds)}");
        Row("감시탑 보유(초)", $"{Mathf.RoundToInt(a.towerSeconds)}", $"{Mathf.RoundToInt(b.towerSeconds)}");
        Row("잃은 거점", $"{a.outpostsLost}", $"{b.outpostsLost}");
        Row("완료한 연구", $"{Research("Player")}", $"{Research("Enemy")}");
        if (!Versus.Active)
        {
            string mine = watched ? StrategyDirector.PlayerPlanName : "직접 지휘", theirs = StrategyDirector.EnemyPlanName;
            if (LaneMap.Team)
            {
                mine = $"{mine} · {TeamMate.PlanOf("Player", true, "")}";
                theirs = $"{theirs} · {TeamMate.PlanOf("Enemy", true, "")}";
            }
            Row("전략", mine, theirs);
        }

        DrawResultButtons(box);
    }

    private static string Clock(float seconds) => seconds < 0f ? "-" : $"{(int)(seconds / 60f):00}:{(int)(seconds % 60f):00}";

    private static bool resultFolded;

    // 결과 창이 펼쳐져 있다. 그 동안 위쪽의 관전 판은 감춘다.
    public static bool ResultOpen => GameManager.I != null && GameManager.I.IsGameOver && !resultFolded;
    private int resultView; // 0 표, 1 병력 추이, 2 복기 연표
    private Vector2 timelineScroll;
    private float copiedAt = -9f;
    private bool copyAsked, timelineBrief;

    private void DrawResultTools(Rect box, string headline, MatchStats.Side a, MatchStats.Side b)
    {
        if (HudBlock.Button(new Rect(box.x + 110f, box.yMax - 56f, 260f, 46f), (resultView == 0 ? "병력 추이" : resultView == 1 ? "복기 연표" : "표") + Hotkeys.Key("V"))) resultView = (resultView + 1) % 3;
        if (HudBlock.Button(new Rect(box.x + 390f, box.yMax - 56f, 260f, 46f), Time.unscaledTime - copiedAt < 2f ? "복사했습니다" : "결과 복사" + Hotkeys.Key("C")) || copyAsked)
        {
            GUIUtility.systemCopyBuffer = $"LINE TACTICS {headline}\n경기 시간 {Clock(playTime)} · {(Versus.Active ? "멀티 대전" : Difficulty.Label)}\n" +
                $"{Sides.Team(0)}: 병력 {a.army}, 처치 {a.kills}, 손실 {a.lostArmy}, 거점 {a.outpostsBuilt}\n" +
                $"{Sides.Team(1)}: 병력 {b.army}, 처치 {b.kills}, 손실 {b.lostArmy}, 거점 {b.outpostsBuilt}\n" +
                (Versus.Active ? "" : $"{Sides.Team(1)} 전략 {StrategyDirector.EnemyPlanName} · ") + $"감시탑 {Mathf.RoundToInt(a.towerSeconds)}초 : {Mathf.RoundToInt(b.towerSeconds)}초 · 중앙 {Mathf.RoundToInt(a.centerSeconds)}초 : {Mathf.RoundToInt(b.centerSeconds)}초" +
                $"\n주력 병과 {a.Favorite()} : {b.Favorite()} · 가장 많이 잃음 {Most(a.died)} : {Most(b.died)} · 캔 자원 {a.iron + a.oil} : {b.iron + b.oil}" +
                Story();
            copiedAt = Time.unscaledTime;
            copyAsked = false;
        }
    }

    private static string Most(System.Collections.Generic.Dictionary<string, int> counts)
    {
        string best = "-";
        int top = 0;
        foreach (var pair in counts)
            if (pair.Value > top) { top = pair.Value; best = $"{pair.Key} {pair.Value}"; }
        return best;
    }

    private readonly System.Collections.Generic.Dictionary<int, PowerGraph> resultGraphs = new System.Collections.Generic.Dictionary<int, PowerGraph>();
    private int resultZoom; // 0 둘 다, 1 전투력만 크게, 2 생산력만 크게

    // 시간에 따른 양쪽 전투력과 생산력. 파랑이 내 편, 빨강(색약 표시는 주황)이 적이다.
    private void DrawArmyGraph(Rect box, MatchStats.Side a, MatchStats.Side b)
    {
        if (resultZoom != 2)
            DrawResultGraph(box, false, box.y + 130f, resultZoom == 1 ? 450f : 220f,
                            $"전투력 흐름   최고 {a.peakPower:0} : {b.peakPower:0}   점선: 거점을 잃은 때");
        if (resultZoom != 1)
            DrawResultGraph(box, true, box.y + (resultZoom == 2 ? 130f : 424f), resultZoom == 2 ? 450f : 180f,
                            $"생산력 흐름 (분당 캐낸 자원)   최고 {a.peakOutput:0} : {b.peakOutput:0}");
        GUI.Label(new Rect(box.x + 40f, box.y + 670f, box.width - 80f, 28f),
                  $"가로: 경기 시간(분:초)   {Sides.Team(0)} · {Sides.Team(1)}   그래프를 {(TouchInput.Active ? "누르면" : "가리키면")} 그때 값");
    }

    private void DrawResultGraph(Rect box, bool output, float top, float height, string title)
    {
        var heading = new Rect(box.x + 40f, top, box.width - 240f, 30f);
        GUI.Label(heading, title, Fit(GUI.skin.label, title, heading.width));
        int mode = output ? 2 : 1;
        if (HudBlock.Button(new Rect(box.xMax - 180f, top - 2f, 150f, 32f), resultZoom == mode ? "접기" : "크게 보기")) resultZoom = resultZoom == mode ? 0 : mode;
        var plot = new Rect(box.x + 90f, top + 36f, box.width - 120f, height);
        int w = Mathf.RoundToInt(plot.width), h = Mathf.RoundToInt(plot.height);
        int key = w * 4096 + h * 2 + (output ? 1 : 0);
        if (!resultGraphs.TryGetValue(key, out var graph)) resultGraphs[key] = graph = new PowerGraph(w, h, output);
        graph.Refresh();
        GUI.DrawTexture(plot, graph.Picture);
        var tick = GuiStyles.From(GUI.skin.label, (s, _) => { s.alignment = TextAnchor.MiddleRight; s.fontSize = 17; });
        for (int i = 0; i <= 4; i++)
            GUI.Label(new Rect(box.x + 6f, plot.yMax - PowerGraph.TickHeight(h, i) - 13f, 78f, 26f), $"{graph.Top * i / 4f:0}", tick);
        for (int i = 0; i <= 4; i++)
        {
            tick.alignment = i == 0 ? TextAnchor.MiddleLeft : i == 4 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            float x = Mathf.Clamp(plot.x + plot.width * i / 4f - 40f, plot.x, plot.xMax - 80f);
            GUI.Label(new Rect(x, plot.yMax + 2f, 80f, 24f), PowerGraph.Clock(graph.Seconds * i / 4f), tick);
        }
        var mouse = Event.current.mousePosition;
        if (graph.Count < 2 || !plot.Contains(mouse)) return;
        int at = Mathf.Clamp(Mathf.RoundToInt((mouse.x - plot.x) / plot.width * (graph.Count - 1)), 0, graph.Count - 1);
        float line = plot.x + plot.width * at / (graph.Count - 1);
        GUI.DrawTexture(new Rect(line - 1f, plot.y, 2f, plot.height), Texture2D.whiteTexture);
        var note = new Rect(line + 440f > plot.xMax ? line - 438f : line + 8f, plot.y + 6f, 430f, 32f);
        GUI.Box(note, GUIContent.none);
        var words = GuiStyles.From(GUI.skin.label, (s, _) => { s.richText = true; s.fontSize = 18; s.alignment = TextAnchor.MiddleLeft; });
        words.normal.textColor = Color.white;
        GUI.Label(new Rect(note.x + 8f, note.y, note.width - 12f, note.height), graph.Read(at), words);
    }

    // 흐름이 갈린 일을 시간순으로. 왼쪽이 내 편, 오른쪽이 적이다.
    private void DrawTimeline(Rect box)
    {
        var list = MatchStats.Timeline;
        if (HudBlock.Button(new Rect(box.xMax - 150f, box.y + 120f, 130f, 34f), timelineBrief ? "모두 보기" : "연구 빼기")) { timelineBrief = !timelineBrief; timelineScroll = Vector2.zero; }
        if (timelineBrief) list = list.FindAll(m => !m.text.StartsWith("연구:"));
        var area = new Rect(box.x + 20f, box.y + 158f, box.width - 40f, 538f);
        var time = GuiStyles.From(GUI.skin.label, (s, _) => s.alignment = TextAnchor.MiddleCenter);
        var text = GuiStyles.From(GUI.skin.label, (s, _) => { s.alignment = TextAnchor.MiddleCenter; s.fontSize = 18; s.clipping = TextClipping.Clip; });
        bool tape = !Versus.Active && Replay.Available || Replay.Playing; // 그때부터 다시 볼 수 있다
        if (list.Count == 0) { GUI.Label(new Rect(area.x, area.y + 40f, area.width, 30f), "남길 만한 일이 없었습니다", time); return; }
        int fights = 0;
        float last = -100f;
        foreach (var m in list)
            if (m.text.Contains(" 교전, ") && Mathf.Abs(m.at - last) > 0.01f) { fights++; last = m.at; }
        // 양쪽 이름은 윗줄에 이미 있다. 오른쪽의 "연구 빼기" 단추를 비운 자리에 맞춰 적는다.
        string summary = $"큰 교전 {fights}번   거점 상실 {MatchStats.Sides[0].outpostsLost} : {MatchStats.Sides[1].outpostsLost}   " + (tape ? "시각을 누르면 다시 보기" : "▶를 누르면 그 자리");
        var room = new Rect(box.x + 16f, box.y + 122f, box.width - 180f, 30f);
        GUI.Label(room, summary, Fit(time, summary, room.width));
        // 교전은 끝난 뒤에 적히므로 시작 시각으로 다시 줄 세운다.
        if (timelineBrief) list.Sort((p, q) => p.at.CompareTo(q.at)); // 거른 목록은 복사본이라 매번 세운다
        else if (timelineSorted != list.Count) { list.Sort((p, q) => p.at.CompareTo(q.at)); timelineSorted = list.Count; }
        const float ROW = 32f;
        timelineScroll = GUI.BeginScrollView(area, timelineScroll, new Rect(0f, 0f, area.width - 24f, list.Count * ROW));
        float side = (area.width - 24f - 100f) * 0.5f;
        for (int i = 0; i < list.Count; i++)
        {
            var moment = list[i];
            float y = i * ROW;
            if (!tape) GUI.Label(new Rect(side, y, 100f, ROW), Clock(moment.at), time);
            else if (GUI.Button(new Rect(side + 6f, y + 2f, 88f, ROW - 4f), Clock(moment.at))) Replay.Seek(moment.at - 5f);
            var ink = moment.team == 0 ? new Color(0.05f, 0.3f, 0.75f) : TeamColors.ColorBlind ? new Color(0.72f, 0.36f, 0f) : new Color(0.75f, 0.1f, 0.08f);
            var cell = new Rect(moment.team == 0 ? 0f : side + 100f, y, side, ROW);
            // 자리가 남은 일은 눌러서 전장의 그곳을 본다.
            if (!moment.placed) GUI.Label(cell, moment.text, Tinted(text, ink));
            else if (GUI.Button(cell, moment.text + "  ▶", Tinted(text, ink))) { resultFolded = true; LookAt(moment.place.y, moment.place.x); }
        }
        GUI.EndScrollView();
    }

    private int timelineSorted;

    // 결과 복사에 덧붙이는 연표
    private static string Story()
    {
        var list = new System.Collections.Generic.List<MatchStats.Moment>(MatchStats.Timeline);
        list.Sort((p, q) => p.at.CompareTo(q.at));
        var text = new System.Text.StringBuilder();
        foreach (var m in list) text.Append('\n').Append(Clock(m.at)).Append($" {Spectator.SideName(m.team)} ").Append(m.text);
        return text.ToString();
    }

    private void DrawResultButtons(Rect box)
    {
        if (Replay.Playing)
        {
            if (HudBlock.Button(new Rect(box.xMax - 150f, box.y - 44f, 150f, 38f), "전장 보기")) resultFolded = true;
            if (HudBlock.Button(new Rect(box.x + 110f, box.yMax - 108f, 260f, 46f), "처음부터 다시 보기")) Replay.Play();
            if (HudBlock.Button(new Rect(box.x + 390f, box.yMax - 108f, 260f, 46f), "로비로" + Hotkeys.Key("L"))) Replay.Stop();
            return;
        }
        if (!Versus.Active && Replay.Available && HudBlock.Button(new Rect(box.x, box.y - 44f, 260f, 38f), "이 경기 다시 보기")) Replay.Play();
        if (Versus.Active)
        {
            if (HudBlock.Button(new Rect(box.xMax - 150f, box.y - 44f, 150f, 38f), "전장 보기")) resultFolded = true;
            var room = Versus.Room;
            bool together = room != null && room.Alive && room.Me != NetRoom.Role.Watcher;
            if (together)
            {
                GUI.enabled = !room.MyAgain && (room.Me == NetRoom.Role.Guest || (room.HostWatching ? room.SeatsFilled : room.HasGuest || room.TeamGame));
                if (HudBlock.Button(new Rect(box.x + 30f, box.yMax - 108f, 226f, 46f), room.MyAgain ? "상대를 기다리는 중" : "다시 하기")) room.Again();
                GUI.enabled = true;
                if (HudBlock.Button(new Rect(box.x + 267f, box.yMax - 108f, 226f, 46f), "대기실로")) room.ToLobby();
            }
            if (HudBlock.Button(new Rect(together ? box.x + 504f : box.x + 250f, box.yMax - 108f, together ? 226f : 260f, 46f), "나가기" + Hotkeys.Key("L"))) BackToLobby();
            return;
        }
        // 연속 대전이 남아 있어도 여기서 그만두고 로비로 돌아갈 수 있다.
        string again = (!Arena.HasNext ? "다시 시작" : ArenaRunner.Countdown > 0 ? $"다음 판 {ArenaRunner.Countdown}초" : "다음 판") + Hotkeys.Key("R");
        if (HudBlock.Button(new Rect(box.xMax - 150f, box.y - 44f, 150f, 38f), "전장 보기")) resultFolded = true;
        if (NextMatch.Expedition || NextMatch.Lesson) { DrawNextButtons(box); return; }
        if (HudBlock.Button(new Rect(box.x + 110f, box.yMax - 108f, 260f, 46f), again)) GameManager.I.RestartGame();
        if (HudBlock.Button(new Rect(box.x + 390f, box.yMax - 108f, 260f, 46f), "로비로" + Hotkeys.Key("L"))) BackToLobby();
    }

    // 원정·튜토리얼의 결과 창: 다음 판/장 이어하기(두 규칙 중 고르는 판은 단추 둘), 로비로.
    private void DrawNextButtons(Rect box)
    {
        var labels = new System.Collections.Generic.List<string>();
        var actions = new System.Collections.Generic.List<System.Action>();
        if (NextMatch.Expedition && Modes.Running)
        {
            // 졌으면 같은 곳에 다시, 이겼으면 지도에서 전리품과 갈 곳을 고른다.
            bool retry = !GameManager.I.PlayerWon;
            labels.Add(retry ? "다시 도전" : "원정 지도로");
            actions.Add(retry ? () => NextMatch.Battle() : (System.Action)NextMatch.Map);
        }
        if (NextMatch.HasLesson) { labels.Add("다음 장 이어하기"); actions.Add(NextMatch.Chapter); }
        labels.Add("로비로" + Hotkeys.Key("L"));
        actions.Add(BackToLobby);
        float width = labels.Count == 3 ? 236f : 280f, gap = 12f;
        float x = box.center.x - (labels.Count * width + (labels.Count - 1) * gap) * 0.5f;
        for (int i = 0; i < labels.Count; i++)
            if (HudBlock.Button(new Rect(x + i * (width + gap), box.yMax - 108f, width, 46f), labels[i])) actions[i]();
    }

    // 남은 판을 이어서 시작하지 않고 로비로 돌아간다.
    public static void BackToLobby()
    {
        if (Replay.Playing) { Replay.Stop(); return; }
        if (Versus.Active) { Versus.Quit(); return; }
        Arena.Running = false;
        LobbyUI.Go(LobbyUI.Screens.Home);
        GameManager.I.RestartGame();
    }

    private string career;

    // 내 편 종족의 통산 전적. 결과 화면에서 한 번만 파일을 읽는다.
    private string Career()
    {
        if (career != null) return career;
        if (Replay.Playing) return career = "다시 보기";
        if (Versus.Onlooker) return career = "멀티 관전";
        if (Versus.Active) return career = $"멀티 전적 {VersusRecord.Line()}";
        string race = RaceName(GameManager.I.playerRace);
        var total = StatsDatabase.Total(StatsDatabase.Load(), race, LaneMap.Team ? (Arena.Enabled ? StatsDatabase.BOT_TEAM : StatsDatabase.PLAYED_TEAM)
                                                                                : Arena.Enabled ? StatsDatabase.BOT : StatsDatabase.PLAYED);
        return career = $"{race}{(LaneMap.Team ? " 2대2" : "")} 통산 {total.wins}승 {total.losses}패" + (Arena.Enabled ? "" : Streak(race));
    }

    // 방금 끝난 판까지 이어진 연승, 그리고 가장 빠른 승리였는지
    private static string Streak(string race)
    {
        if (Challenge.Active || Practice.Active || Modes.Active) return "";
        var matches = StatsDatabase.Load().matches;
        string control = LaneMap.Team ? StatsDatabase.PLAYED_TEAM : StatsDatabase.PLAYED;
        int run = 0;
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            var m = matches[i];
            if (m.mine == null || m.mine.control != control) continue;
            if (!m.mine.won) break;
            run++;
        }
        string text = run >= 2 ? $"   |   {run}연승" : "";
        if (matches.Count == 0) return text;
        var last = matches[matches.Count - 1];
        if (last.mine == null || !last.mine.won || last.mine.control != control || SurrenderCare.Who != null) return text;
        bool earlier = false;
        for (int i = 0; i < matches.Count - 1; i++)
        {
            var m = matches[i];
            if (m.mine == null || !m.mine.won || m.mine.race != race || m.mine.control != control) continue;
            if (m.seconds <= last.seconds) return text;
            earlier = true;
        }
        return earlier ? text + "   |   최단 승리 갱신" : text;
    }

    private static GUIStyle Tinted(GUIStyle style, Color color)
    {
        Color32 c = color;
        return GuiStyles.From(style, (made, rgba) =>
            made.normal.textColor = made.hover.textColor = new Color32((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba),
            c.r << 24 | c.g << 16 | c.b << 8 | c.a);
    }

    private static string RaceName(UnitRace race) =>
        race == UnitRace.Demonic ? "데모닉" : race == UnitRace.Angelic ? "엔젤릭" : "휴머닉";

    private static int Research(string tag)
    {
        int done = 0;
        if (UpgradeManager.I != null)
            foreach (var u in UpgradeManager.I.allUpgrades)
                if (u != null && UpgradeManager.I.IsUnlocked(u, tag)) done++;
        return done;
    }
}
