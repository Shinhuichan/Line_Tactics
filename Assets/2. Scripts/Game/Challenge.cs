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
        new Entry("가난한 땅", "모든 광맥과 유전의 매장량이 절반"),
        new Entry("소수 정예", "양쪽 병력 인구 45까지 (일꾼 제외)"),
        new Entry("중앙 쟁탈", "중앙 거점을 3분 연속 지키면 승리"),
        new Entry("버티기", "15분 동안 왕성을 지키면 승리"),
        new Entry("속전", "10분 안에 적 왕성을 부숴야 승리"),
        new Entry("길목 장인", "병력 생산 시간 2배, 길목 건물 절반 값"),
    };
    private const int POOR = 0, ELITE = 1, CENTER = 2, SURVIVE = 3, RUSH = 4, ROADS = 5;
    private const int ELITE_CAP = 45, ELITE_ATTACK = 18;
    private const float SURVIVE_SECONDS = 900f, RUSH_SECONDS = 600f, CENTER_SECONDS = 180f;

    public static int Current = -1; // -1 = 보통 경기
    public static bool Active => Current >= 0 && !Arena.Enabled;
    public static string Name => Active ? All[Current].name : "";

    public static float BuildScale => Active && Current == ROADS ? 2f : 1f;
    public static int WorkPrice(int price) => Active && Current == ROADS ? price / 2 : price;
    public static int ArmyLimit => Active && Current == ELITE ? ELITE_CAP : int.MaxValue;
    // 병력 상한이 있는 판에서는 봇도 더 적은 병력으로 출발한다.
    public static int AttackArmy(int needed) => Active && Current == ELITE ? Mathf.Min(needed, ELITE_ATTACK) : needed;

    // 이긴 난이도 중 가장 높은 것. 0 = 아직 못 깸, 1 쉬움, 2 보통, 3 어려움
    public static int Best(int index) => PlayerPrefs.GetInt("lt.challenge." + index, 0);
    public static int Cleared
    {
        get { int n = 0; for (int i = 0; i < All.Length; i++) if (Best(i) > 0) n++; return n; }
    }
    public static string BestLabel(int index) => Best(index) == 0 ? "미달성" : Difficulty.Name((Difficulty.Level)(Best(index) - 1)) + " 성공";

    public static void Finished(bool won)
    {
        if (!Active || !won) return;
        PlayerPrefs.SetInt("lt.challenge." + Current, Mathf.Max(Best(Current), (int)Difficulty.Current + 1));
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Current = -1;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        shownPlayed = shownHeld = 0f;
        shownHolder = 0;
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
            if (!Active) return null;
            string head = "도전 · " + Name + "   ";
            if (Current == SURVIVE) return head + "남은 시간 " + Clock(SURVIVE_SECONDS - shownPlayed);
            if (Current == RUSH) return head + "남은 시간 " + Clock(RUSH_SECONDS - shownPlayed);
            if (Current == CENTER && shownHolder != 0)
                return head + (shownHolder > 0 ? "중앙 승리까지 " : "적의 중앙 승리까지 ") + Clock(CENTER_SECONDS - shownHeld);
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
        if (!Active || game == null || !game.isGameStarted || game.IsGameOver) return;
        float now = Time.time;
        float passed = lastTime > 0f && now > lastTime ? now - lastTime : 0f;
        lastTime = now;
        played += passed;
        shownPlayed = played;
        shownHeld = held;
        shownHolder = holder;
        if (!begun && played >= 1f) Begin();
        if (!begun) return;

        if (Current == CENTER) HoldCenter(passed);
        else if (Current == SURVIVE) { Remind(SURVIVE_SECONDS, "버티기"); if (played >= SURVIVE_SECONDS) game.OnGameEnd(true); }
        else if (Current == RUSH) { Remind(RUSH_SECONDS, "제한 시간"); if (played >= RUSH_SECONDS) game.OnGameEnd(false); }
    }

    private void Begin()
    {
        begun = true;
        if (Current == POOR)
            foreach (var node in Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
            {
                node.maxAmount /= 2;
                node.currentAmount = Mathf.Min(node.currentAmount, node.maxAmount);
            }
        Toast($"도전 · {All[Current].name}: {All[Current].rule}");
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
            if (side != 0) Toast(side > 0 ? "중앙 점령! 3분 지키면 승리합니다" : "적이 중앙을 점령했습니다. 3분 안에 빼앗으세요");
        }
        if (side == 0) return;
        held += passed;
        float left = CENTER_SECONDS - held;
        float mark = left <= 30f ? 30f : left <= 60f ? 60f : 0f;
        if (mark > 0f && mark != notified)
        {
            notified = mark;
            Toast($"{(side > 0 ? "중앙 승리까지" : "적의 중앙 승리까지")} {mark:0}초");
        }
        if (held >= CENTER_SECONDS) GameManager.I.OnGameEnd(side > 0);
    }

    private static void Toast(string text) { if (UIManager.I != null) UIManager.I.ShowToast(text); }
}
