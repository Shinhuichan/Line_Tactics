using UnityEngine;
using UnityEngine.SceneManagement;

// 도전 과제: 지금의 맵과 봇에 규칙 하나만 바꾼 판. 봇의 자원 수급량과 전략은 바꾸지 않는다.
public class Challenge : MonoBehaviour
{
    public struct Entry
    {
        public readonly string name, rule;
        public Entry(string name, string rule) { this.name = name; this.rule = rule; }
    }

    public static readonly Entry[] All =
    {
        new Entry("첫 성벽", "적은 쉬움, 시작 철 600을 받고 시작"),
        new Entry("두 갈래", "적이 공격할 때마다 갈래를 번갈아 옵니다"),
        new Entry("가난한 땅", "모든 광맥과 유전의 매장량이 절반"),
        new Entry("소수 정예", "양쪽 병력 인구 45까지 (일꾼 제외)"),
        new Entry("중앙 쟁탈", "중앙 거점을 3분 연속 지키면 승리"),
        new Entry("버티기", "15분 동안 왕성을 지키면 승리"),
        new Entry("속전", "10분 안에 적 왕성을 부숴야 승리"),
        new Entry("길목 장인", "병력 생산 시간 2배, 길목 건물 절반 값"),
        new Entry("검은 하늘", "적이 비행 병력을 앞세운 전략을 씁니다"),
        new Entry("세 종족", "휴머닉, 데모닉, 엔젤릭을 이어서 이기기"),
    };
    public const int FIRST = 0, TWIN = 1, POOR = 2, ELITE = 3, CENTER = 4, SURVIVE = 5, RUSH = 6, ROADS = 7, SKY = 8, THREE = 9;
    private const int FIRST_IRON = 600;
    private const int ELITE_CAP = 45, ELITE_ATTACK = 18;
    private const float SURVIVE_SECONDS = 900f, RUSH_SECONDS = 600f, CENTER_SECONDS = 180f;

    public static int Current = -1; // -1 = 보통 경기
    public static bool Active => Current >= 0 && !Arena.Enabled;
    public static string Name => Active ? All[Current].name : "";
    // 지금 판에 걸린 규칙. 오늘의 전장과 원정은 규칙만 빌려 쓴다.
    public static int Rule => Arena.Enabled ? -1 : Active ? Current : Modes.Rule;

    public static int Stage; // 세 종족 도전에서 지금 상대할 차례

    public static void Select(int index) { Current = index; Stage = 0; }

    // 이 도전이 정한 적 종족. 정하지 않으면 -1
    public static int EnemyRace => Active && Current == THREE ? Stage : -1;

    // 이 도전이 정한 적 전략. 정하지 않으면 -1
    public static int EnemyPlan(UnitRace race)
    {
        if (Rule != SKY) return Modes.EnemyPlan;
        string wanted = race == UnitRace.Humanic ? "그림자와 하늘" : race == UnitRace.Demonic ? "고르곤의 시선" : "천검의 제공권";
        var plans = StrategyBook.Of(race);
        for (int i = 0; i < plans.Length; i++)
            if (plans[i].name == wanted) return i;
        return -1;
    }

    // 세 종족 도전이 아직 남았는가 (방금 이긴 뒤)
    public static bool MoreStages { get; private set; }
    public static string StageName => Stage == 0 ? "휴머닉" : Stage == 1 ? "데모닉" : "엔젤릭";

    public static bool EasyEnemy => Active && Current == FIRST;
    private static int waves;

    // 두 갈래 도전에서 이번 공격이 갈 갈래. 상관없으면 -1
    public static int NextLane() => Rule == TWIN ? waves++ % 2 : -1;

    public static float BuildScale => Rule == ROADS ? 2f : 1f;
    public static int WorkPrice(int price) => Rule == ROADS ? price / 2 : price;
    public static int ArmyLimit => Rule == ELITE ? ELITE_CAP : int.MaxValue;
    // 병력 상한이 있는 판에서는 봇도 더 적은 병력으로 출발한다.
    public static int AttackArmy(int needed) => Rule == ELITE ? Mathf.Min(needed, ELITE_ATTACK) : needed;

    // 이긴 난이도 중 가장 높은 것. 0 = 아직 못 깸, 1 쉬움, 2 보통, 3 어려움
    public static int Best(int index) => PlayerPrefs.GetInt("lt.challenge." + index, 0);
    public static int Cleared
    {
        get { int n = 0; for (int i = 0; i < All.Length; i++) if (Best(i) > 0) n++; return n; }
    }
    public static string BestLabel(int index) => Best(index) == 0 ? "미달성" : Difficulty.Name((Difficulty.Level)(Best(index) - 1)) + " 성공";

    public static void Finished(bool won)
    {
        MoreStages = false;
        if (!Active) return;
        if (Current == THREE)
        {
            if (!won) { Stage = 0; return; }
            if (Stage < 2) { Stage++; MoreStages = true; return; }
            Stage = 0;
        }
        if (!won) return;
        PlayerPrefs.SetInt("lt.challenge." + Current, Mathf.Max(Best(Current), (int)Difficulty.Of(1) + 1));
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Current = -1;
        Stage = 0;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        shownPlayed = shownHeld = 0f;
        shownHolder = 0;
        waves = 0;
        var go = new GameObject("[Challenge]", typeof(Challenge));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private static float shownPlayed, shownHeld;
    private static int shownHolder;

    // 화면 위쪽에 늘 보이는 한 줄: 남은 시간이나 규칙
    public static string Line
    {
        get
        {
            if (!Active) return Modes.Line;
            string head = "도전 · " + Name + "   ";
            if (Current == SURVIVE) return head + "남은 시간 " + Clock(SURVIVE_SECONDS - shownPlayed);
            if (Current == RUSH) return head + "남은 시간 " + Clock(RUSH_SECONDS - shownPlayed);
            if (Current == CENTER && shownHolder != 0)
                return head + (shownHolder > 0 ? "중앙 승리까지 " : "적의 중앙 승리까지 ") + Clock(CENTER_SECONDS - shownHeld);
            if (Current == THREE) return head + $"{Stage + 1}/3 상대: {StageName}";
            return head + All[Current].rule;
        }
    }

    private static string Clock(float seconds)
    {
        int left = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return $"{left / 60}:{left % 60:00}";
    }

    private bool begun;
    private float played, held, notified;
    private int holder; // 1 = 내 편, -1 = 적
    private float lastTime;

    private void Update()
    {
        var game = GameManager.I;
        if ((!Active && !Modes.Active) || game == null || !game.isGameStarted || game.IsGameOver) return;
        float now = Time.time;
        float passed = lastTime > 0f && now > lastTime ? now - lastTime : 0f;
        lastTime = now;
        played += passed;
        shownPlayed = played;
        shownHeld = held;
        shownHolder = holder;
        if (!begun && played >= 1f) Begin();
        if (!begun) return;

        if (!Active) return;
        if (Current == CENTER) HoldCenter(passed);
        else if (Current == SURVIVE) { Remind(SURVIVE_SECONDS, "버티기"); if (played >= SURVIVE_SECONDS) game.OnGameEnd(true); }
        else if (Current == RUSH) { Remind(RUSH_SECONDS, "제한 시간"); if (played >= RUSH_SECONDS) game.OnGameEnd(false); }
    }

    private void Begin()
    {
        begun = true;
        if (Rule == FIRST && ResourceManager.I != null) ResourceManager.I.AddResource(FIRST_IRON, 0);
        if (Rule == POOR)
            foreach (var node in Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
            {
                node.maxAmount /= 2;
                node.currentAmount = Mathf.Min(node.currentAmount, node.maxAmount);
            }
        if (Active) Toast($"도전 · {All[Current].name}: {All[Current].rule}");
        else if (Rule >= 0) Toast(Modes.RuleText(Rule));
    }

    // 남은 시간이 5분, 1분일 때 한 번씩 알려 준다.
    private void Remind(float limit, string what)
    {
        float left = limit - played;
        float mark = left <= 60f ? 60f : left <= 300f ? 300f : 0f;
        if (mark <= 0f || mark == notified) return;
        notified = mark;
        Toast($"{what} {mark / 60f:0}분 남음");
    }

    private void HoldCenter(float passed)
    {
        bool mine = false, theirs = false;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.isConstructed && ConstructionManager.IsCenter(b.transform.position))
            {
                if (b.CompareTag("Player")) mine = true; else theirs = true;
            }
        // 양쪽이 하나씩 가지고 있으면 누구의 시간도 흐르지 않는다.
        int side = mine && !theirs ? 1 : theirs && !mine ? -1 : 0;
        if (side != holder)
        {
            holder = side;
            held = 0f;
            notified = 0f;
            if (side != 0) Toast(side > 0 ? "중앙 점령! 3분 지키면 승리합니다" : Sides.Subject(Sides.Team(1)) + " 중앙을 점령했습니다. 3분 안에 빼앗으세요");
        }
        if (side == 0) return;
        held += passed;
        float left = CENTER_SECONDS - held;
        float mark = left <= 30f ? 30f : left <= 60f ? 60f : 0f;
        if (mark > 0f && mark != notified)
        {
            notified = mark;
            Toast($"{(side > 0 ? "중앙 승리까지" : Sides.Team(1) + "의 중앙 승리까지")} {mark:0}초");
        }
        if (held >= CENTER_SECONDS) GameManager.I.OnGameEnd(side > 0);
    }

    private static void Toast(string text) { if (UIManager.I != null) UIManager.I.ShowToast(text); }
}
