using UnityEngine;
using UnityEngine.SceneManagement;

// 도전 과제: 나에게는 시련 하나, BOT에게는 혜택 하나를 건 판. BOT의 지능과 조작 방법은 보통 경기와 같다.
// 오늘의 전장과 원정은 rule(양쪽에 같은 규칙)만 빌려 쓰고 시련과 혜택은 받지 않는다.
public class Challenge : MonoBehaviour
{
    public struct Entry
    {
        public readonly string name, rule, trial, boon; // rule: 오늘의 전장·원정용, trial·boon: 도전 과제
        public Entry(string name, string rule, string trial, string boon) { this.name = name; this.rule = rule; this.trial = trial; this.boon = boon; }
        public string Both => $"시련: {trial}\nBOT: {boon}";
    }

    public static readonly Entry[] All =
    {
        new Entry("첫 성벽", "", "길목 건물 금지", "철 600 더 갖고 시작"),
        new Entry("두 갈래", "적이 공격할 때마다 갈래를 번갈아 옵니다", "적이 갈래를 번갈아 공격", "병력 생산 25% 빠름"),
        new Entry("가난한 땅", "모든 광맥과 유전의 매장량이 절반", "내 채취량 30% 감소", "채취량 20% 증가"),
        new Entry("소수 정예", "양쪽 병력 인구 45까지 (일꾼 제외)", "병력 인구 30까지", "병력 인구 60까지"),
        new Entry("중앙 쟁탈", "", "중앙을 4분 지켜야 승리", "2분만 지키면 승리"),
        new Entry("버티기", "", "15분 생존, 왕성 봉인(수리 불가)", "3분마다 늘어나는 무료 증원"),
        new Entry("속전", "", "12분 안에 왕성 파괴", "목책과 포탑을 갖고 시작"),
        new Entry("길목 장인", "병력 생산 시간 2배, 길목 건물 절반 값", "병력 생산 시간 2배", "길목 건물을 갖고 시작"),
        new Entry("검은 하늘", "적이 비행 병력을 앞세운 전략을 씁니다", "적이 비행 전략 사용", "공격 연구와 비행 병력"),
        new Entry("세 종족", "", "세 종족 연속 승리", "시작 철 추가, 끝판 군주"),
    };
    public const int FIRST = 0, TWIN = 1, POOR = 2, ELITE = 3, CENTER = 4, SURVIVE = 5, RUSH = 6, ROADS = 7, SKY = 8, THREE = 9;
    private const int FIRST_IRON = 600;
    private const int ELITE_CAP = 45, ELITE_ATTACK = 18, ELITE_MINE = 30, ELITE_BOT = 60;
    private const float SURVIVE_SECONDS = 900f, RUSH_SECONDS = 720f, CENTER_SECONDS = 240f, CENTER_BOT_SECONDS = 120f;
    private const float WAVE_SECONDS = 180f;
    private const int THREE_IRON = 300;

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
    public static int WorkPrice(int price) => Rule == ROADS && !Active ? price / 2 : price;
    public static int ArmyLimit(string team) => Rule != ELITE ? int.MaxValue : !Active ? ELITE_CAP : team == "Player" ? ELITE_MINE : ELITE_BOT;
    // 병력 상한이 낮은 판(오늘의 전장·원정)에서는 봇도 더 적은 병력으로 출발한다.
    public static int AttackArmy(int needed) => Rule == ELITE && !Active ? Mathf.Min(needed, ELITE_ATTACK) : needed;

    // BOT의 병력 생산 시간에 곱한다. 길목 장인의 2배는 나에게만 걸린다.
    public static float BotBuildScale => !Active ? Expedition.BotBuildScale : Current == TWIN ? 0.75f : Current == ROADS ? 0.5f : 1f;
    public static bool NoWorks(string team) => Active && Current == FIRST && team == "Player";
    public static bool Sealed(BaseController b) => Active && Current == SURVIVE && !b.isOutpost && b.CompareTag("Player");

    // 가난한 땅: 일꾼이 내려놓는 자원의 양. 소수점 아래는 모아 둔다.
    private static readonly float[] carry = new float[2];
    public static int Gathered(string team, int load)
    {
        if (!Active && Expedition.Active && team == "Player") return Expedition.Gathered(load);
        if (!Active || Current != POOR) return load;
        int side = team == "Player" ? 0 : 1;
        float amount = load * (side == 0 ? 0.7f : 1.2f) + carry[side];
        int whole = Mathf.FloorToInt(amount + 0.001f);
        carry[side] = amount - whole;
        return whole;
    }

    // 이긴 난이도 중 가장 높은 것. 0 = 아직 못 깸, 1~5 = 그 단계. 예전 기록(쉬움 1, 보통 2, 어려움 3)은 1·3·5단계로 읽는다.
    public static int Best(int index)
    {
        int old = PlayerPrefs.GetInt("lt.challenge2." + index, 0);
        return PlayerPrefs.GetInt("lt.challenge3." + index, old == 0 ? 0 : old * 2 - 1);
    }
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
        PlayerPrefs.SetInt("lt.challenge3." + Current, Mathf.Max(Best(Current), (int)Difficulty.Of(1) + 1));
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
        carry[0] = carry[1] = 0f;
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
            if (!Active) return Expedition.Active ? Expedition.Line : Modes.Line;
            string head = "도전 · " + Name + "   ";
            if (Current == SURVIVE) return head + "남은 시간 " + Clock(SURVIVE_SECONDS - shownPlayed);
            if (Current == RUSH) return head + "남은 시간 " + Clock(RUSH_SECONDS - shownPlayed);
            if (Current == CENTER && shownHolder != 0)
                return head + (shownHolder > 0 ? "중앙 승리까지 " : "적의 중앙 승리까지 ") + Clock((shownHolder > 0 ? CENTER_SECONDS : CENTER_BOT_SECONDS) - shownHeld);
            if (Current == THREE) return head + $"{Stage + 1}/3 상대: {StageName}";
            return head + All[Current].trial;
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

        if (Expedition.Active) { Expedition.Tick(passed); return; }
        if (!Active) return;
        if (Current == CENTER) HoldCenter(passed);
        else if (Current == SURVIVE) { Remind(SURVIVE_SECONDS, "버티기"); if (played >= SURVIVE_SECONDS) game.OnGameEnd(true); }
        else if (Current == RUSH) { Remind(RUSH_SECONDS, "제한 시간"); if (played >= RUSH_SECONDS) game.OnGameEnd(false); }
        if (Current == SURVIVE && sent < 4 && played >= WAVE_SECONDS * (sent + 1) && played < SURVIVE_SECONDS) Reinforce(++sent);
    }

    private int sent; // 지금까지 온 증원

    // 버티기: 3분마다 BOT 왕성에 4, 6, 8, 10기가 더해진다. 인구에는 세지 않는다.
    private static void Reinforce(int wave)
    {
        var race = GameManager.I.enemyRace;
        var melee = race == UnitRace.Humanic ? UnitType.Swordsman : race == UnitRace.Demonic ? UnitType.Corpse : UnitType.Warden;
        var ranged = race == UnitRace.Humanic ? UnitType.Archer : race == UnitRace.Demonic ? UnitType.Harpooner : UnitType.Radiant;
        Give(melee, wave + 1);
        Give(ranged, wave + 1);
        Toast($"적에게 증원 {2 * (wave + 1)}기가 도착했습니다");
    }

    private static void Give(UnitType type, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var unit = SpawnManager.I.Grant(SpawnManager.I.GetUnitDataByType(type), "Enemy", i);
            if (unit != null) unit.bonus = true;
        }
    }

    // BOT의 혜택 가운데 시작할 때 받는 것
    private static void Boon()
    {
        var game = GameManager.I;
        var bank = EnemyResourceManager.I;
        var race = game.enemyRace;
        if (Current == FIRST && bank != null) bank.AddResource(FIRST_IRON, 0);
        if (Current == THREE && bank != null) bank.AddResource(THREE_IRON * (Stage + 1), 0);
        if (Current == THREE && Stage == 2)
        {
            var lord = SpawnManager.I.Grant(Protect.MonarchData(race), "Enemy", 0);
            if (lord != null) { lord.monarch = true; lord.Enlarge(1.6f); }
        }
        if (Current == SKY)
        {
            string key = race == UnitRace.Humanic ? "HUMAN_ATK_1" : race == UnitRace.Demonic ? "DEMON_ATK_1" : "ANGEL_ATK_1";
            if (UpgradeManager.I != null) UpgradeManager.I.Grant(RaceUpgrades.Find(UpgradeManager.I, key), "Enemy");
            if (race == UnitRace.Humanic) Give(UnitType.Balloon, 3);
            else if (race == UnitRace.Demonic) Give(UnitType.Gargoyle, 4);
            else Give(UnitType.Seraph, 2);
        }
        if (Current != RUSH && Current != ROADS) return;
        // 적 왕성에서 가까운 길목 두 줄. 속전은 왕성 앞 포탑과 그 앞 목책, 길목 장인은 자기 종족 건물.
        foreach (var seg in RoadWorks.Segments)
        {
            bool near = Mathf.Approximately(seg.b.y, LaneMap.END), next = Mathf.Approximately(seg.b.y, LaneMap.BEND);
            if (!near && !next) continue;
            var data = Current == ROADS ? RoadWorks.DataOf(race) : RoadWorks.DataByType(near ? UnitType.Turret : UnitType.Palisade);
            RoadWorks.Grant("Enemy", seg, data);
        }
    }

    private void Begin()
    {
        begun = true;
        if (Active) Boon();
        if (Expedition.Active) Expedition.Begin();
        if (Rule == POOR && !Active)
            foreach (var node in Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
            {
                node.maxAmount /= 2;
                node.currentAmount = Mathf.Min(node.currentAmount, node.maxAmount);
            }
        if (Active) Toast($"BOT 혜택: {All[Current].boon}");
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
            if (side != 0) Toast(side > 0 ? "중앙 점령! 4분 지키면 승리합니다" : Sides.Subject(Sides.Team(1)) + " 중앙을 점령했습니다. 2분 안에 빼앗으세요");
        }
        if (side == 0) return;
        held += passed;
        float need = side > 0 ? CENTER_SECONDS : CENTER_BOT_SECONDS;
        float left = need - held;
        float mark = left <= 30f ? 30f : left <= 60f ? 60f : 0f;
        if (mark > 0f && mark != notified)
        {
            notified = mark;
            Toast($"{(side > 0 ? "중앙 승리까지" : Sides.Team(1) + "의 중앙 승리까지")} {mark:0}초");
        }
        if (held >= need) GameManager.I.OnGameEnd(side > 0);
    }

    private static void Toast(string text) { if (UIManager.I != null) UIManager.I.ShowToast(text); }
}
