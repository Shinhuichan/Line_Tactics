using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// 튜토리얼: 고른 종족의 군주가 주제마다 "알려 줄까?" 하고 묻고, 한 가지씩 설명한 뒤 직접 해 보게 한다.
// 적 봇은 멈춰 있고, 건너뛴 내용에 필요한 유닛과 건물은 여기서 마련해 준다. 전적과 업적에는 넣지 않는다.
// 화면(말풍선, 선택지, 화살표)은 TutorialUI가 맡는다.
public class Practice : MonoBehaviour
{
    public enum Phase { Menu, Ask, Gist, Say, Praise, Done }

    public class Step
    {
        public string text;
        public string mark;          // 화살표가 가리킬 곳
        public Func<bool> done;      // 없으면 읽고 "다음"
        public Action enter;
    }

    public class Topic
    {
        public string name, ask, gist;
        public Step[] steps;
        public Action skip;          // 설명을 안 들어도 뒤에서 막히지 않게
    }

    public class Course
    {
        public string name, about;
        public Func<Topic[]> topics;
    }

    private const int BONUS_IRON = 1500, BONUS_OIL = 300;

    public static int Current = -1; // -1 = 튜토리얼 아님
    public static bool Active => Current >= 0 && !Arena.Enabled;
    public static string Name => Active ? All[Current].name : "";
    public static bool Completed => Active && finished;
    public static bool Done(int index) => PlayerPrefs.GetInt("lt.tut." + index, 0) == 1;
    public static int DoneCount
    {
        get { int n = 0; for (int i = 0; i < All.Length; i++) if (Done(i)) n++; return n; }
    }
    public static string Line => null; // 안내는 말풍선으로 한다.
    private static bool finished;

    public static Practice I { get; private set; }
    public Phase State { get; private set; }
    public Topic[] Topics { get; private set; }
    public bool[] Picked { get; private set; }
    public int TopicIndex { get; private set; }
    public int StepIndex { get; private set; }
    private bool onlyPicked;

    public Topic Now => Topics != null && TopicIndex < Topics.Length ? Topics[TopicIndex] : null;
    public Step NowStep => Now != null && StepIndex < Now.steps.Length ? Now.steps[StepIndex] : null;
    // 설명을 읽거나 고르는 동안에는 전장이 멈춘다. 직접 해 볼 때만 움직인다.
    public bool Waiting => State != Phase.Done && (State != Phase.Say || NowStep?.done == null);

    private readonly List<UnitController> foes = new List<UnitController>();
    private bool begun, stopped;
    // 설명 중이라 멈춘 것인가. 이때는 일시정지 창을 띄우지 않는다.
    public static bool Talking => Active && I != null && I.stopped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Current = -1;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        finished = false;
        var go = new GameObject("[Practice]", typeof(Practice));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Awake() => I = this;

    private void Update()
    {
        var game = GameManager.I;
        if (!Active || game == null || !game.isGameStarted) return;
        if (game.IsGameOver)
        {
            if (game.PlayerWon && !finished) Record(); // 마지막 장은 적 본진을 부수면 끝난다.
            State = Phase.Done;
            return;
        }
        if (!begun) Begin();
        var step = NowStep;
        Refill(step);
        if (State != Phase.Say || step?.done == null || !step.done()) { doneAt = 0f; return; }
        // 해낸 것(완공·생산)이 화면에 보이도록 잠깐 둔 다음 칭찬한다.
        if (doneAt <= 0f) doneAt = Time.time + 1.5f;
        if (Time.time < doneAt) return;
        doneAt = 0f;
        Signals.Raise(Signals.Kind.Command, new Vector3(0f, -200f, 0f)); // 소리만
        State = Phase.Praise;
    }

    // 해 보는 단계에서 막히지 않게: 자원이 모자라면 채워 주고, 싸울 병사가 다 쓰러졌으면 다시 보내 준다.
    private float refillAt, doneAt;

    private void Refill(Step step)
    {
        if (State != Phase.Say || step?.done == null || Time.time < refillAt) return;
        refillAt = Time.time + 3f;
        if (ResourceManager.I != null && !ResourceManager.I.CheckCost(600, 200)) ResourceManager.I.AddResource(600, 200);
        if (step.mark == "foe" && !Cleared && Army() < 3) GiveArmy(10);
        if ((step.mark == "work" || step.mark == "outpost") && Workers() == 0) Give(Worker(), 2, 0); // 지으러 갈 일꾼
    }

    // 다른 코드가 배속을 다시 넣어도 여기서 마지막에 멈춘다.
    private void LateUpdate()
    {
        var game = GameManager.I;
        if (!Active || game == null || !game.isGameStarted || game.IsGameOver || !begun) return;
        if (Waiting) { Time.timeScale = 0f; stopped = true; }
        else if (stopped) { Time.timeScale = 1f; stopped = false; }
    }

    private void Begin()
    {
        begun = true;
        foreach (var bot in UnityEngine.Object.FindObjectsByType<EnemyBot>(FindObjectsSortMode.None)) bot.enabled = false;
        foreach (var bot in UnityEngine.Object.FindObjectsByType<EnemyTacticsManager>(FindObjectsSortMode.None)) bot.enabled = false;
        foreach (var bot in UnityEngine.Object.FindObjectsByType<StrategyDirector>(FindObjectsSortMode.None)) bot.enabled = false;
        if (ResourceManager.I != null) ResourceManager.I.AddResource(BONUS_IRON, BONUS_OIL);
        Topics = All[Current].topics();
        Picked = Topics.Select(t => true).ToArray();
        TopicIndex = StepIndex = 0;
        State = Phase.Menu;
    }

    // ───────── 고르기 ─────────
    public void Toggle(int index) { if (State == Phase.Menu) Picked[index] = !Picked[index]; }

    // ask: 주제마다 하나씩 묻는다. 아니면 체크한 것만 들려준다.
    public void Open(bool ask)
    {
        if (State != Phase.Menu) return;
        onlyPicked = !ask;
        TopicIndex = -1;
        NextTopic();
    }

    public void Yes()
    {
        if (State != Phase.Ask && State != Phase.Gist) return;
        StepIndex = 0;
        Enter();
    }

    public void Know()
    {
        if (State != Phase.Ask && State != Phase.Gist) return;
        Now.skip?.Invoke();
        NextTopic();
    }

    public void Gist() { if (State == Phase.Ask) State = Phase.Gist; }

    public void Next()
    {
        if (State != Phase.Praise && !(State == Phase.Say && NowStep?.done == null)) return;
        StepIndex++;
        if (StepIndex < Now.steps.Length) Enter();
        else NextTopic();
    }

    // 해 보는 단계에서 막히면 그냥 넘어갈 수 있다.
    public void Skip()
    {
        if (State != Phase.Say || NowStep?.done == null) return;
        StepIndex++;
        if (StepIndex < Now.steps.Length) Enter();
        else NextTopic();
    }

    private void Enter()
    {
        State = Phase.Say;
        NowStep.enter?.Invoke();
    }

    private void NextTopic()
    {
        TopicIndex++;
        StepIndex = 0;
        while (onlyPicked && TopicIndex < Topics.Length && !Picked[TopicIndex]) { Topics[TopicIndex].skip?.Invoke(); TopicIndex++; }
        if (TopicIndex < Topics.Length)
        {
            if (onlyPicked) Enter();
            else State = Phase.Ask;
            return;
        }
        State = Phase.Done;
        Record();
        GameManager.I.OnGameEnd(true);
    }

    private static void Record()
    {
        finished = true;
        PlayerPrefs.SetInt("lt.tut." + Current, 1);
        PlayerPrefs.Save();
        Achievements.Courses();
    }

    // ───────── 상황 만들기 ─────────
    private static UnitRace Race => GameManager.I.playerRace;
    private static MatchStats.Side Me => MatchStats.Sides[0];

    public static BaseController Home(string tag) => BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag(tag));

    public static UnitData Worker() => SpawnManager.I.UnitsOf(Race).Find(u => u != null && UnitKinds.IsWorker(u.type));

    // 그 종족에서 가장 싼 싸우는 병사
    public static UnitData Soldier() => SpawnManager.I.UnitsOf(Race)
        .Where(u => u != null && !UnitKinds.IsWorker(u.type) && !UnitKinds.IsDrone(u.type) && !UnitKinds.IsFixed(u.type) &&
                    !UnitKinds.CannotAttack(u.type) && u.type != UnitType.Bomber && u.type != UnitType.Skeleton && u.ironCost > 0 && u.attackDamage > 0f && !u.isFlyingUnit)
        .OrderBy(u => u.ironCost + u.oilCost * 2).FirstOrDefault();

    private static UnitController Make(UnitData data, string team, Vector3 at)
    {
        if (data == null || PoolManager.I == null) return null;
        var go = PoolManager.I.Get(data.type);
        if (go == null) return null;
        go.transform.position = at;
        var unit = go.GetComponent<UnitController>();
        unit.Initialize(data, team);
        return unit;
    }

    private static int Army() => UnitController.activeUnits.Count(u => u != null && !u.isDead && u.CompareTag("Player") && ArmySquads.IsArmy(u));
    private static int Idlers() => UnitController.activeUnits.Count(u => u != null && !u.isDead && u.CompareTag("Player") &&
        UnitKinds.IsWorker(u.unitType) && WorkerPost.Waiting(u.GetComponent<WorkerAbility>()));
    // 대기 일꾼이 모두 거점에서 일하는가. 분대에 잘못 넣은 일꾼은 대기 줄로 돌려놓는다.
    private static bool Posted()
    {
        var stray = UnitController.activeUnits.Find(u => u != null && !u.isDead && u.CompareTag("Player") && UnitKinds.IsWorker(u.unitType) && u.squadSlot >= 0);
        if (stray == null) return Idlers() == 0;
        ArmySquads.Move(stray.squadSlot, -1, stray.unitType, true);
        Versus.Toast("Player", "일꾼은 분대가 아니라 본진에 놓아 주세요");
        return false;
    }

    private static int Workers() => UnitController.activeUnits.Count(u => u != null && !u.isDead && u.CompareTag("Player") && UnitKinds.IsWorker(u.unitType));

    // 모자란 만큼만 채운다.
    private static void Give(UnitData data, int count, int have)
    {
        var home = Home("Player");
        if (home == null) return;
        for (int i = have; i < count; i++)
            Make(data, "Player", home.transform.position + new Vector3((i % 3 - 1) * 1.2f, 3f + i / 3 * 0.8f, 0f));
    }

    private static void GiveArmy(int count) => Give(Soldier(), count, Army());

    // 적 병사를 (갈래, 높이) 자리에 놓는다. goal이 있으면 그리로 쳐들어오고, 없으면 그 자리를 지킨다.
    private void Foes(int side, float y, int count, Vector3? goal = null)
    {
        foes.Clear();
        var data = SpawnManager.I.GetUnitDataByType(UnitType.Swordsman);
        for (int i = 0; i < count; i++)
        {
            float row = y + i / 3 * 0.8f;
            var unit = Make(data, "Enemy", new Vector3(RoadPath.X(side, row) + (i % 3 - 1) * 0.8f, row, 0f));
            if (unit == null) return;
            if (goal.HasValue) unit.SetStateToAttackMove(goal.Value); // 쳐들어온다
            else unit.leash = unit.transform.position;               // 제자리를 지킨다
            foes.Add(unit);
        }
    }

    public Vector3? FoeAt => foes.Where(u => Alive(u)).Select(u => (Vector3?)u.transform.position).FirstOrDefault();
    private static bool Alive(UnitController u) => u != null && !u.isDead && u.gameObject.activeInHierarchy;
    private bool Cleared => foes.Count > 0 && !foes.Exists(Alive);

    // 다 지어진 내 길목 건물 수. 지시만 해서는 넘어가지 않고, 완공을 보고 나서 칭찬한다.
    private static int Finished() => RoadWorks.Segments.Count(s => s.Occupied && s.work.CompareTag("Player") && !s.work.UnderConstruction);
    private static bool OutpostDone() => BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag("Player"));

    private static bool HasOutpost() => BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.CompareTag("Player"));

    private static void BuildOutpost()
    {
        var build = ConstructionManager.I;
        var home = Home("Player");
        if (build == null || home == null || HasOutpost()) return;
        var spot = build.constructionSpots
            .Where(s => s != null && !s.isOccupied && s.Allows("Player"))
            .OrderBy(s => (s.transform.position - home.transform.position).sqrMagnitude).FirstOrDefault();
        if (spot != null) build.TryBuildAt(spot);
    }

    private static int Researched() =>
        UpgradeManager.I == null ? 0 : UpgradeManager.I.allUpgrades.Count(u => u != null && UpgradeManager.I.IsUnlocked(u, "Player"));

    // ───────── 말 ─────────
    private static string Greeting => Race == UnitRace.Demonic ? "크크, 왔구나! 마왕님이 직접 알려 주마." : Race == UnitRace.Angelic ? "어서 오렴. 천천히 함께 해 보자." : "어서 와! 나는 국왕이란다.";
    private static string Special => Race == UnitRace.Demonic ? "우리 마족은 쓰러진 적 곁에서 해골을 불러내기도 해. 무섭지? 크크." :
        Race == UnitRace.Angelic ? "우리 천족은 반짝이는 보호막이 있어. 잠시 쉬면 다시 차오른단다." : "우리 인간은 다친 건물을 일꾼이 고칠 수 있어. 뚝딱뚝딱!";

    // 휴대폰에서는 손가락 말로 알려 준다.
    private static string T(string mouse, string touch) => TouchInput.Active ? touch : mouse;

    private static Step Say(string text, string mark = null, Action enter = null) => new Step { text = text, mark = mark, enter = enter };
    private static Step Do(string text, string mark, Func<bool> done, Action enter = null) => new Step { text = text, mark = mark, done = done, enter = enter };
    private static Topic About(string name, string ask, string gist, Action skip, params Step[] steps) =>
        new Topic { name = name, ask = ask, gist = gist, skip = skip, steps = steps };

    private static int mark;

    public static readonly Course[] All =
    {
        new Course { name = "1. 우리 마을", about = "화면 보기, 철과 기름, 일꾼", topics = () => new[]
        {
            About("화면 보기", "우리 마을 둘러보는 법, 알려 줄까?", T("화면을 끌거나 W A S D 로 움직이고, 휠로 크게 볼 수 있어.", "손가락으로 밀어서 움직이고, 두 손가락을 벌려서 크게 볼 수 있어."), null,
                Say($"{Greeting} 저기 큰 성이 우리 집이야. 저게 무너지면 지는 거란다.", "home"),
                Say(T("화면은 끌어서 옮기거나 W A S D 로 움직여. 마우스 휠을 굴리면 크게 볼 수 있어.", "화면은 손가락으로 밀어서 움직여. 두 손가락을 벌리면 크게 볼 수 있어."))),
            About("철과 기름", "병사를 만드는 재료, 알려 줄까?", "철과 기름을 모아서 병사와 건물을 만들어.", null,
                Say("돌에서는 철이 나오고, 유전에서는 기름이 나와. 이게 있어야 뭐든 만들 수 있단다.", "home"),
                Say("화면 위쪽 숫자가 지금 가진 철과 기름이야. 오늘은 넉넉히 넣어 줬어!")),
            About("일꾼", "일꾼 친구를 부르는 법, 알려 줄까?", "일꾼 단추를 누르면 일꾼이 늘고, 일꾼이 많으면 철이 빨리 모여.",
                () => Give(Worker(), Workers() + 2, Workers()),
                Do("지금은 연습이라 빨리 나와. 이 단추를 눌러서 일꾼 친구를 두 명 더 불러 볼까?", "worker", () => Workers() >= mark + 2, () => mark = Workers()),
                Do("새 일꾼은 아래 '대기' 줄에서 기다려. 일꾼 그림을 끌어서 지도의 우리 본진(큰 성)에 놓아 주렴. 분대 칸이 아니란다.", "post", Posted),
                Say("잘했어! 일꾼이 많으면 철이 더 빨리 모인단다.")),
        } },
        new Course { name = "2. 첫 병사", about = "병사 만들기, 인구, 생산 예약", topics = () => new[]
        {
            About("병사 만들기", "우리를 지켜 줄 병사를 만들어 볼까?", "아래 병사 단추를 누르면 병사가 나와.", () => GiveArmy(6),
                Do("지금은 연습이라 빨리 나와. 이 단추를 눌러서 병사를 여섯 명 만들어 보렴.", "soldier", () => Army() >= 6),
                Say("우와, 든든하다!")),
            About("인구", "병사를 몇 명까지 둘 수 있는지 알려 줄까?", "인구 칸이 꽉 차면 더 만들 수 없어.", null,
                Say("이 숫자가 인구야. 꽉 차면 더는 만들 수 없단다.", "pop")),
            About("생산 예약", "미리 줄 세워 두는 법, 알려 줄까?", T("단추를 여러 번 누르면 차례대로 만들어. 오른쪽 클릭은 취소야.", "단추를 여러 번 누르면 차례대로 만들어. 길게 누르면 취소야."), null,
                Say(T("단추를 여러 번 누르면 여기 줄을 서서 차례대로 나와. 마음이 바뀌면 단추를 오른쪽 클릭해.", "단추를 여러 번 누르면 여기 줄을 서서 차례대로 나와. 마음이 바뀌면 단추를 길게 눌러."), "queue")),
        } },
        new Course { name = "3. 같이 움직이자", about = "분대, 전진과 후퇴, 두 갈래 길", topics = () => new[]
        {
            About("분대", "병사들을 한 팀으로 묶는 법, 알려 줄까?", "대기 병력 그림을 분대 칸에 끌어 놓으면 분대가 돼.",
                () => { GiveArmy(8); ArmySquads.AssignAll(0); },
                Do("대기 중인 병사 그림을 끌어서 1번 분대 칸에 놓아 보렴.", "squad",
                   () => UnitController.activeUnits.Exists(u => u != null && u.CompareTag("Player") && u.squadSlot >= 0), () => GiveArmy(8)),
                Say("이제 이 친구들은 함께 다닌단다.", "squad")),
            About("전진과 후퇴", "앞으로 가고 돌아오는 법, 알려 줄까?", "전진은 앞으로, 후퇴는 집 쪽으로 돌아와.", null,
                Do("전진 단추를 눌러 앞으로 가 보자!", "advance", () => FirstGuide.Advanced, () => { FirstGuide.Advanced = false; GiveArmy(8); }),
                Say("위험하면 후퇴 단추를 누르면 돼. 도망도 작전이란다.", "retreat")),
            About("두 갈래 길", "길이 두 개인 이유, 알려 줄까?", "적은 위아래 두 길로 올 수 있어.", null,
                Say("길은 위와 아래 두 갈래야. 이 단추로 병사를 어느 길로 보낼지 바꿔.", "lane"),
                Do("저기 허수아비 적이 있네. 병사를 전진시켜서 물리쳐 볼까?", "foe", () => I.Cleared,
                   () => { GiveArmy(10); I.Foes(TacticalCommandManager.I.currentLane == LaneMap.RIGHT ? 1 : -1, 3f, 4); })),
        } },
        new Course { name = "4. 우리 집 지키기", about = "버티기, 회복, 길목 건물, 안개", topics = () => new[]
        {
            About("버티기", "적이 몰려올 때 꼭꼭 숨는 법, 알려 줄까?", "버티기를 누르면 병사가 건물 안에서 싸우고 다친 곳이 나아.", () => GiveArmy(8),
                Do("우리 성 위의 버티기 단추를 눌러 보렴.", "hold", () => LaneHold.IsHeld(0) || LaneHold.IsHeld(1) ||
                   TacticalCommandManager.I != null && TacticalCommandManager.I.currentState == TacticalState.Siege, () => GiveArmy(8)),
                Say("버티는 동안 병사들은 푹 쉬면서 상처가 나아. 다시 누르면 밖으로 나온단다.", "hold")),
            About("길목 건물", "길에 튼튼한 문을 세우는 법, 알려 줄까?", "길목 건물은 일꾼이 가서 지어. 일꾼이 없으면 먼저 뽑아야 해.", null,
                Do("일꾼이 가야 지어져. 없으면 먼저 뽑으렴. 이 단추를 누르고 빛나는 자리를 골라, 다 지어지는 걸 지켜보자.", "work", () => Finished() > mark, () => mark = Finished()),
                Say("다 지어질 때까지는 적을 못 막아. 미리미리 지어 두렴.")),
            About("전장의 안개", "어두운 곳의 비밀, 알려 줄까?", "내 병사나 건물이 없는 곳은 안 보여.", null,
                Say("우리 친구들이 없는 곳은 안개에 가려져 보이지 않아. 궁금하면 병사를 보내 봐야 해.")),
            About("습격 막기", "진짜로 한 번 막아 볼까?", "적 몇 명이 올 거야. 버티거나 나가서 물리쳐.", null,
                Say("저기 봐, 적 몇 명이 몰래 온대! 겁내지 마, 우리가 이길 거야."),
                Do("버티기를 쓰거나 병사를 보내서 적을 모두 물리쳐 보렴.", "foe", () => I.Cleared,
                   () => { GiveArmy(10); var home = Home("Player").transform.position; I.Foes(-1, home.y + 22f, 4, home); })),
        } },
        new Course { name = "5. 더 커지자", about = "거점, 두 배 자원, 연구, 감시탑", topics = () => new[]
        {
            About("거점", "집을 하나 더 짓는 법, 알려 줄까?", "거점을 지으면 자원을 더 캐고 병사도 모일 수 있어.", BuildOutpost,
                Do("왼쪽의 거점 단추를 누르면 집을 지을 수 있는 곳에 '건설하기' 단추가 떠. 원하는 곳의 단추를 눌러 보렴.", "outpost", OutpostDone),
                Say("새 집 근처의 돌도 캘 수 있게 됐어!")),
            About("두 배 자원", "보물이 많은 곳, 알려 줄까?", "가운데 거점은 자원이 두 배야.", null,
                Say("맵 가운데 거점은 자원이 두 배란다. 적도 탐내니까 잘 지켜야 해.")),
            About("연구", "병사를 더 세게 만드는 법, 알려 줄까?", "업그레이드 창에서 연구를 하면 병사가 강해져.", null,
                Do("이 단추를 눌러 업그레이드 창을 열고, 연구를 하나 골라 보렴.", "upgrade", () => Researched() > mark, () => mark = Researched()),
                Say("똑똑해졌구나! 연구는 모든 병사에게 도움이 돼.")),
            About("감시탑", "높은 탑의 비밀, 알려 줄까?", "감시탑을 차지하면 넓게 볼 수 있고 보급도 받아.", null,
                Say("조금 지나면 가운데에 감시탑 길이 열려. 차지하고 지키면 멀리 보이고, 1분마다 철과 기름도 온단다. 처음 것이 가장 크지.")),
        } },
        new Course { name = "6. 진짜 싸움", about = "이기는 법, 종족의 특기", topics = () => new[]
        {
            About("종족의 특기", "우리만의 특별한 힘, 알려 줄까?", "종족마다 특기가 하나씩 달라.", null, Say(Special)),
            About("이기는 법", "어떻게 하면 이기는지 알려 줄까?", "적의 큰 성을 부수면 이겨.", null,
                Say("저 끝에 있는 적의 큰 성을 부수면 우리가 이겨!", "enemy")),
            About("진짜 싸움", "이제 진짜로 싸워 볼까?", "병사를 모아 적의 성을 부수자.", null,
                Say("병사를 넉넉히 줄게. 분대를 전진시켜서 적의 성까지 가 보자!", "soldier", () =>
                {
                    GiveArmy(20);
                    var enemy = Home("Enemy");
                    if (enemy == null) return;
                    enemy.currentHP = Mathf.Min(enemy.currentHP, enemy.maxHP * 0.3f); // 튜토리얼의 적은 약하다
                    I.Foes(-1, enemy.transform.position.y - 12f, 4);
                }),
                Do("전진! 적의 성을 부수면 끝이야.", "enemy", () => false)),
        } },
    };
}
