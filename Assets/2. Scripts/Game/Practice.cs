using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 연습 과정: 적이 공격하지 않는 짧은 판. 지금 할 일 한 가지를 첫 게임 안내 자리에 보여 준다.
// 전적과 업적에는 넣지 않는다.
public class Practice : MonoBehaviour
{
    public struct Course
    {
        public readonly string name, about;
        public readonly string[] steps;
        public Course(string name, string about, params string[] steps) { this.name = name; this.about = about; this.steps = steps; }
    }

    public static readonly Course[] All =
    {
        new Course("살림", "일꾼, 병력 생산, 거점 확장",
            "일꾼을 2명 더 생산하세요", "병사를 10명 생산하세요", "거점을 하나 지으세요"),
        new Course("지휘", "분대 편성과 전진",
            "병사를 6명 생산하세요", "대기 병력 아이콘을 분대 칸에 끌어 놓으세요", "{전진} 키를 눌러 분대를 전진시키세요", "위쪽 갈래에 나타난 적을 모두 쓰러뜨리세요"),
        new Course("갈래와 시야", "길목 건물, 버티기, 두 갈래 막기",
            "일꾼을 1명 생산하세요 (건물은 일꾼이 짓습니다)", "{길목} 키를 눌러 거점 옆 길목에 건물을 지으세요", "{위} 또는 {아래} 키로 버티기를 해 보세요", "위쪽 갈래에 나타난 적을 쓰러뜨리세요", "아래쪽 갈래에 나타난 적을 쓰러뜨리세요"),
    };

    private const int BONUS_IRON = 1000, FOES = 6;

    public static int Current = -1; // -1 = 연습 아님
    public static bool Active => Current >= 0 && !Arena.Enabled;
    public static int Step { get; private set; }
    public static string Name => Active ? All[Current].name : "";

    public static bool Completed => Active && Step >= All[Current].steps.Length;
    public static int DoneCount
    {
        get { int n = 0; for (int i = 0; i < All.Length; i++) if (Done(i)) n++; return n; }
    }
    public static bool Done(int index) => PlayerPrefs.GetInt("lt.practice." + index, 0) == 1;

    public static string Line => Active && Step < All[Current].steps.Length
        ? $"연습 {Step + 1}/{All[Current].steps.Length}  {Hotkeys.Fill(All[Current].steps[Step])}" : null;

    private readonly List<UnitController> foes = new List<UnitController>();
    private bool begun;
    private int spawnedFor = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Current = -1;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Step = 0;
        var go = new GameObject("[Practice]", typeof(Practice));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Update()
    {
        var game = GameManager.I;
        if (!Active || game == null || !game.isGameStarted || game.IsGameOver) return;
        if (!begun) Begin();

        var course = All[Current];
        if (spawnedFor != Step) Prepare();
        if (!Reached()) return;
        Step++;
        Signals.Raise(Signals.Kind.Command, new Vector3(0f, -200f, 0f)); // 소리만
        if (Step < course.steps.Length)
        {
            ModeStage.Announce("잘했습니다!", $"다음: {Hotkeys.Fill(course.steps[Step])}");
            return;
        }
        PlayerPrefs.SetInt("lt.practice." + Current, 1);
        PlayerPrefs.Save();
        Achievements.Courses();
        game.OnGameEnd(true);
    }

    // 적 봇을 멈추고, 바로 연습할 수 있게 철을 조금 더 준다.
    private void Begin()
    {
        begun = true;
        Step = 0;
        foreach (var bot in Object.FindObjectsByType<EnemyBot>(FindObjectsSortMode.None)) bot.enabled = false;
        foreach (var bot in Object.FindObjectsByType<EnemyTacticsManager>(FindObjectsSortMode.None)) bot.enabled = false;
        foreach (var bot in Object.FindObjectsByType<StrategyDirector>(FindObjectsSortMode.None)) bot.enabled = false;
        if (ResourceManager.I != null) ResourceManager.I.AddResource(BONUS_IRON, 0);
    }

    private void Prepare()
    {
        spawnedFor = Step;
        foes.Clear();
        if (Current == 1 && Step == 3) Spawn(LaneMap.LEFT, FOES);
        else if (Current == 2 && Step == 3) Spawn(LaneMap.LEFT, FOES);
        else if (Current == 2 && Step == 4) Spawn(LaneMap.RIGHT, FOES);
    }

    // 갈래 가운데에 가만히 서 있는 적 검사를 놓는다.
    private void Spawn(int lane, int count)
    {
        if (SpawnManager.I == null || PoolManager.I == null) return;
        var data = SpawnManager.I.GetUnitDataByType(UnitType.Swordsman);
        if (data == null) return;
        int side = lane == LaneMap.RIGHT ? 1 : -1;
        for (int i = 0; i < count; i++)
        {
            var go = PoolManager.I.Get(UnitType.Swordsman);
            if (go == null) return;
            float y = 3f + (i / 3) * 0.8f;
            go.transform.position = new Vector3(RoadPath.X(side, y) + (i % 3 - 1) * 0.8f, y, 0f);
            var unit = go.GetComponent<UnitController>();
            unit.Initialize(data, "Enemy");
            unit.leash = go.transform.position;
            foes.Add(unit);
        }
    }

    private bool Reached()
    {
        var me = MatchStats.Sides[0];
        bool cleared = foes.Count > 0 && foes.TrueForAll(u => u == null || u.isDead || !u.gameObject.activeInHierarchy);
        if (Current == 0)
            return Step == 0 ? me.workers >= 2 : Step == 1 ? me.army >= 10
                 : BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag("Player"));
        if (Current == 1)
        {
            if (Step == 0) return me.army >= 6;
            if (Step == 1) return UnitController.activeUnits.Exists(u => u != null && u.CompareTag("Player") && u.squadSlot >= 0);
            return Step == 2 ? FirstGuide.Advanced : cleared;
        }
        if (Step == 0) return me.workers >= 1;
        if (Step == 1) return me.works > 0;
        if (Step == 2) return LaneHold.IsHeld(0) || LaneHold.IsHeld(1);
        return cleared;
    }
}
