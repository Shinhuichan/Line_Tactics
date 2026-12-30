using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro; // 🌟 TMP 사용을 위해 추가

// 씬이 다시 로드되면 다른 매니저보다 먼저 깨어나 재시작 상태를 정리한다.
[DefaultExecutionOrder(-1000)]
public class GameManager : SingletonBehaviour<GameManager>
{
    // 씬의 버튼과 타이머 텍스트가 이 오브젝트를 직접 참조하므로, 재시작 때 씬과 함께 새로 만들어져야 한다.
    protected override bool IsDontDestroy() => false;

    [Header("Game State")]
    public UnitRace playerRace;
    public UnitRace enemyRace;
    public bool isGameStarted = false;

    // 🌟 [신규] 상태 확인용 (외부에서 읽기 가능)
    public bool IsGameOver => isGameOver;
    public bool PlayerWon { get; private set; }
    private bool isGameOver = false;

    [Header("UI 연결")]
    // 🌟 [신규] 시간을 표시할 텍스트 (Inspector에서 연결)
    public TextMeshProUGUI gameTimerText; 

    // ⏱️ [신규] 실제 플레이 시간 누적 변수
    private float playTimeTimer = 0f;

    protected override void Awake()
    {
        SingletonReload.IsReloading = false;
        base.Awake();
        Time.timeScale = 0f; // 시작 전 정지
    }

    private void Update()
    {
        // ⏱️ [신규] 게임이 시작되었고, 끝나지 않았을 때만 시간 흐름
        if (isGameStarted && !isGameOver && !Versus.Puppet)
        {
            // Time.deltaTime은 timeScale의 영향을 받으므로, 
            // 일시정지 시에는 자동으로 멈추고 배속 시에는 빨리 흐릅니다.
            playTimeTimer += Time.deltaTime;
            
            UpdateTimerUI();
        }

        if (isGameOver && !Versus.Active && Input.GetKeyDown(KeyCode.R)) { if (Lab.Active) Lab.Fight(); else NextMatch.Key(); }
    }

    public void RestartGame()
    {
        SingletonReload.IsReloading = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ⏱️ [신규] UI 갱신 로직 (00:00 포맷)
    void UpdateTimerUI()
    {
        if (gameTimerText == null) return;

        int minutes = Mathf.FloorToInt(playTimeTimer / 60F);
        int seconds = Mathf.FloorToInt(playTimeTimer % 60F);

        // "00:00" 형태로 텍스트 갱신
        gameTimerText.text = $"{minutes:00}:{seconds:00}";
    }

    public void SelectRaceAndStart(string raceName)
    {
        Angelic.Install();
        RoadWorks.Install();
        Arena.Picked = raceName;

        // 1. 플레이어 종족
        if (raceName == "Random")
        {
            playerRace = (UnitRace)Random.Range(0, 3);
        }
        else
        {
            if (System.Enum.TryParse(raceName, out UnitRace parsedRace))
                playerRace = parsedRace;
            else
                playerRace = UnitRace.Humanic;
        }

        if (Arena.Enabled && Arena.MyRace >= 0) playerRace = (UnitRace)Arena.MyRace; // 관전 설정의 내 편 종족

        // 2. 적 종족: 로비에서 고른 종족, 고르지 않았으면 셋 중 무작위(같은 종족끼리의 미러전 포함)
        int chosen = Arena.Enabled ? Arena.EnemyRace : Modes.Active ? Modes.EnemyRace : Challenge.EnemyRace >= 0 ? Challenge.EnemyRace : Arena.DirectEnemy;
        enemyRace = chosen >= 0 ? (UnitRace)chosen : (UnitRace)Random.Range(0, 3);

        StartGame();
    }

    // 멀티 대전: 대기실에서 정해진 두 종족으로 시작한다.
    public void StartVersus(UnitRace player, UnitRace enemy)
    {
        Angelic.Install();
        RoadWorks.Install();
        playerRace = player;
        enemyRace = enemy;
        var cards = FindFirstObjectByType<RaceSelectionUI>(); // 종족 카드는 대기실에서 이미 대신했다
        if (cards != null && cards.panelRoot != null) cards.panelRoot.SetActive(false);
        StartGame();
    }

    public void MirrorClock(float seconds)
    {
        playTimeTimer = seconds;
        UpdateTimerUI();
    }

    void StartGame()
    {
        isGameStarted = true;
        playTimeTimer = 0f; 
        Time.timeScale = 1f;
#if !LT_BALANCE
        VersusIntro.Show();
#endif
        if (!Lab.Active && !Versus.Active && !Arena.Enabled && !Challenge.Active && !Practice.Active && !Modes.Active && !LaneMap.Team && Difficulty.Current == Difficulty.Level.Hard)
            Achievements.Begin();

        Debug.Log($"🎮 Game Start! Player: {playerRace}");

        // 🌟 기지 초기화 및 UI 갱신 호출
        if (ConstructionManager.I != null) 
        {
            ConstructionManager.I.InitializeStartingBases(playerRace, enemyRace);
            
            // 🌟 [추가] 건설 버튼 텍스트도 종족에 맞게 변경
            ConstructionManager.I.UpdateBuildButtonUI();
        }
        else
        {
            Debug.LogError("ConstructionManager가 없습니다! 초기화 실패.");
        }

        if (UpgradeUI.I != null) UpgradeUI.I.RefreshUI(); 
        if (SpawnManager.I != null) SpawnManager.I.RefreshUnitButtons(); 
    }

    public void OnGameEnd(bool isPlayerWin)
    {
        if (isGameOver) return;
        isGameOver = true;
        PlayerWon = isPlayerWin;
#if LT_BALANCE
        Time.timeScale = 0f;
        return;
#else
        if (Lab.Active) // 실험실은 전적과 업적에 넣지 않는다.
        {
            Achievements.Fresh.Clear();
            Time.timeScale = 0f;
            return;
        }
        if (Versus.Active) // 멀티 전적은 따로 남긴다. 봇 전적과 업적에는 섞지 않는다.
        {
            Achievements.Fresh.Clear();
            Versus.Finished(isPlayerWin);
            Time.timeScale = 0f;
            return;
        }
        int seconds = SpawnManager.I != null ? Mathf.RoundToInt(SpawnManager.I.MatchSeconds) : 0;
        if (!Challenge.Active && !Practice.Active && !Modes.Active) StatsDatabase.Record(isPlayerWin, playerRace, enemyRace, seconds, LaneMap.Team); // 도전 과제는 전적에 섞지 않는다.
        // 봇 대 봇 관전과 규칙을 바꾼 도전 과제는 업적에 넣지 않는다.
        if (Arena.Enabled) Achievements.Fresh.Clear();
        else if (Challenge.Active || Practice.Active || Modes.Active) { } // 판 수치가 달라 일반 업적은 세지 않는다.
        else if (LaneMap.Team) { Achievements.Fresh.Clear(); Achievements.EvaluateTeam(isPlayerWin, seconds); }
        else Achievements.Evaluate(isPlayerWin, playerRace, seconds);
        Records.Fresh = "";
        if (!Arena.Enabled && !Challenge.Active && !Practice.Active && !Modes.Active && !LaneMap.Team)
            Records.Evaluate(isPlayerWin, playerRace, seconds, MatchStats.Sides[0].kills);
        Challenge.Finished(isPlayerWin);
        Modes.Finished(isPlayerWin, seconds);
        if (Challenge.Active && isPlayerWin) Achievements.Courses();
        Time.timeScale = 0f; // 결과 화면(GameHUD)이 뜨는 동안 전장을 멈춘다.

        Debug.Log(isPlayerWin ? "승리!" : "패배...");
#endif
    }
}