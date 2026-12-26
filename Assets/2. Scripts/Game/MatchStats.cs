using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 한 판의 기록. 0 = 내 편, 1 = 적. 결과 화면에서 쓴다.
public class MatchStats : MonoBehaviour
{
    public class Side
    {
        public int iron, oil, army, workers, lostArmy, lostWorkers, kills, peakArmy, outpostsBuilt, outpostsLost, castles, works, razed;
        public float centerSeconds; // 중앙 거점을 가지고 있던 게임 시간
        public float towerSeconds;  // 감시탑을 가지고 있던 게임 시간
        public float firstOutpost = -1f;
        public int peakWorkers, lostTroops; // 업적용: 동시에 가장 많았던 일꾼, 잃은 전투 유닛(소환체 제외)
        public bool homeHit;                // 본진 체력이 깎인 적이 있는가
        public float homeHP;
        public readonly HashSet<UnitType> kinds = new HashSet<UnitType>(); // 뽑은 전투 유닛의 종류(소환체, 군주 제외)
        public readonly List<int> history = new List<int>(); // 10초마다의 병력 수
        public float damage;
        public float repaired; // 일꾼이 수리한 체력
        public int peakOutposts, peakPopulation;
        public readonly List<int> lostMarks = new List<int>(); // 거점을 잃은 때(병력 기록의 몇 번째인지)
        public readonly List<float> power = new List<float>(); // 5초마다의 전투력
        public float powerNow, peakPower;
        public readonly List<float> output = new List<float>(); // 5초마다의 생산력(분당 캐낸 철재와 기름)
        public float outputNow, peakOutput;
        public readonly Queue<Vector2> gathered = new Queue<Vector2>(); // (경기 시간, 그때까지 캔 양)
        public float idleSeconds, fullSeconds; // 돈이 있는데 생산이 쉰 시간, 인구가 막힌 시간(내 편만)
        public readonly Dictionary<string, int> produced = new Dictionary<string, int>(); // 병력만
        public readonly Dictionary<string, int> made = new Dictionary<string, int>();     // 일꾼까지
        public readonly Dictionary<string, int> died = new Dictionary<string, int>();

        // 가장 많이 뽑은 병과
        public string Favorite()
        {
            string best = "-";
            int count = 0;
            foreach (var pair in produced)
                if (pair.Value > count) { best = $"{pair.Key} {pair.Value}"; count = pair.Value; }
            return best;
        }
    }

    public static readonly Side[] Sides = { new Side(), new Side() };

    // 복기 연표: 흐름이 갈린 일만 시각과 함께 남긴다. 결과 화면에서 본다.
    public struct Moment { public float at; public int team; public string text; public bool placed; public Vector2 place; }
    public static readonly List<Moment> Timeline = new List<Moment>();
    public const int BATTLE_LOSS = 10;     // 이만큼 잃으면 큰 교전으로 친다
    public const float BATTLE_GAP = 8f;    // 이만큼 아무도 안 죽으면 교전이 끝난 것
    private static readonly int[] fallen = new int[2];
    private static float battleStart, lastDeath;
    private static int towerOwner = Watchtower.NONE;
    private static Vector2 fellSum;
    private static readonly bool[] breached = new bool[2];
    private static bool closed;
    private static int leader = -1;           // 전투력이 뚜렷이 앞선 편
    public const float LEAD = 1.3f;           // 이만큼 앞서야 우세로 친다
    public const int LEAD_ARMY = 16;          // 두 편 병력이 이보다 적으면 우세를 따지지 않는다

    public static float Now => SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
    // place: 그 일이 벌어진 자리. 있으면 눌러서 가 볼 수 있다.
    public static void Note(int team, string text, Vector2? place = null) => Note(Now, team, text, place);
    private static void Note(float at, int team, string text, Vector2? place)
    {
        if (Timeline.Count < 200) Timeline.Add(new Moment { at = at, team = team, text = text, placed = place.HasValue, place = place ?? Vector2.zero });
    }

    private static void Fell(int team, Vector2 at)
    {
        fellSum = fallen[0] + fallen[1] == 0 ? at : fellSum + at;
        if (fallen[0] + fallen[1] == 0) battleStart = Now;
        fallen[team]++;
        lastDeath = Now;
    }

    // 두 본진 사이 어디에서 싸웠는지
    public static string Where(Vector2 at)
    {
        BaseController mine = null, theirs = null;
        foreach (var b in BaseController.activeBases)
            if (b != null && !b.isOutpost) { if (b.CompareTag("Enemy")) theirs = b; else mine = b; }
        if (mine == null || theirs == null) return "큰";
        float a = Vector2.Distance(at, mine.transform.position), c = Vector2.Distance(at, theirs.transform.position);
        float lean = a / Mathf.Max(0.01f, a + c);
        return lean < 0.38f ? global::Sides.Color(0) + " 진영" : lean > 0.62f ? global::Sides.Color(1) + " 진영" : "가운데";
    }

    public const float OUTPUT_WINDOW = 30f;

    // 최근 30초 동안 캔 양을 1분치로 바꾼다. 쓴 것과는 상관없다.
    public static void Output(Side side, float now)
    {
        side.gathered.Enqueue(new Vector2(now, side.iron + side.oil));
        while (side.gathered.Count > 1 && now - side.gathered.Peek().x > OUTPUT_WINDOW) side.gathered.Dequeue();
        var first = side.gathered.Peek();
        float span = now - first.x;
        side.outputNow = span < 5f ? 0f : (side.iron + side.oil - first.y) * 60f / span;
        side.peakOutput = Mathf.Max(side.peakOutput, side.outputNow);
    }

    // 본진이 절반 아래로 깎인 때와 무너진 때
    private static void Homes()
    {
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || b.isOutpost || b.maxHP <= 0f) continue;
            int team = b.CompareTag("Enemy") ? 1 : 0;
            if (b.currentHP < Sides[team].homeHP - 0.5f) Sides[team].homeHit = true;
            Sides[team].homeHP = b.currentHP;
            if (!breached[team] && b.currentHP > 0f && b.currentHP < b.maxHP * 0.5f) { breached[team] = true; Note(team, "본진 체력이 절반 아래로", (Vector2)b.transform.position); }
        }
    }

    // 전투력 우세가 한 편에서 다른 편으로 넘어간 때
    private static void Lead(float mine, float theirs, int army)
    {
        if (army < LEAD_ARMY) return;
        int now = mine > theirs * LEAD ? 0 : theirs > mine * LEAD ? 1 : -1;
        if (now < 0 || now == leader) return;
        if (leader >= 0) Note(now, "전투력 우세를 가져옴");
        leader = now;
    }

    public static void Finish()
    {
        if (closed) return;
        closed = true;
        CloseBattle(true);
        int loser = GameManager.I.PlayerWon ? 1 : 0;
        var home = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag(loser == 1 ? "Enemy" : "Player"));
        if (home == null || home.currentHP <= 0f) Note(loser, "본진 함락", home != null ? (Vector2?)home.transform.position : null);
    }

    public static void CloseBattle(bool force = false)
    {
        if (fallen[0] + fallen[1] == 0 || !force && Now - lastDeath < BATTLE_GAP) return;
        if (fallen[0] >= BATTLE_LOSS || fallen[1] >= BATTLE_LOSS)
            for (int i = 0; i < 2; i++)
                if (fallen[i] > 0) Note(battleStart, i, $"{Where(fellSum * (1f / (fallen[0] + fallen[1])))} 교전, 병력 {fallen[i]} 손실",
                                        fellSum * (1f / (fallen[0] + fallen[1])));
        fallen[0] = fallen[1] = 0;
    }
    private static readonly HashSet<BaseController> built = new HashSet<BaseController>();
    private float timer;

    public static Side Of(string tag) => Sides[tag == "Enemy" ? 1 : 0];

    public static void Gather(string tag, int iron, int oil)
    {
        var side = Of(tag);
        side.iron += Mathf.Max(0, iron);
        side.oil += Mathf.Max(0, oil);
    }

    public static void Damage(string victimTag, float amount) => Sides[victimTag == "Enemy" ? 0 : 1].damage += Mathf.Max(0f, amount);

    // 결과 화면의 "다음에 해 볼 것" 한 줄. 위에서부터 처음 해당하는 것만 알려 준다.
    public static string NextTip(float playTime, int research)
    {
        var me = Sides[0];
        if (playTime < 60f) return null;
        if (me.idleSeconds >= playTime * 0.4f) return "자원이 있는데 생산이 자주 쉬었습니다. 여러 번 눌러 예약해 두세요.";
        if (me.fullSeconds >= playTime * 0.2f) return "인구가 자주 막혔습니다. 거점을 늘려 보세요.";
        if (playTime >= 300f && (me.firstOutpost < 0f || me.firstOutpost > 300f)) return "거점 확장이 늦었습니다. 5분 전에 첫 거점을 지어 보세요.";
        if (playTime >= 300f && research == 0) return "연구를 하지 않았습니다. 업그레이드를 하나 이상 해 보세요.";
        return null;
    }

    public static void OutpostLost(string tag, Vector2? place = null)
    {
        Of(tag).outpostsLost++;
        Of(tag).lostMarks.Add(Mathf.Max(0, Sides[0].power.Count - 1));
        Note(tag == "Enemy" ? 1 : 0, "거점 상실", place);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Reset();
        var go = new GameObject("[MatchStats]", typeof(MatchStats));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    public static void Reset()
    {
        for (int i = 0; i < 2; i++) Sides[i] = new Side();
        built.Clear();
        Timeline.Clear();
        fallen[0] = fallen[1] = 0;
        towerOwner = Watchtower.NONE;
        breached[0] = breached[1] = closed = false;
        leader = -1;
        StrategyDex.Forget();
        Forecast.Reset();
        Achievements.Fresh.Clear();
    }

    private void OnEnable() { UnitController.OnSpawned += Spawned; UnitController.OnDied += Died; }
    private void OnDisable() { UnitController.OnSpawned -= Spawned; UnitController.OnDied -= Died; }

    private static void Spawned(UnitController u)
    {
        if (Versus.Puppet || u == null || u.isDecoy || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWork(u.unitType)) return;
        var side = Of(u.tag);
        Count(side.made, u);
        if (UnitKinds.IsWorker(u.unitType)) { side.workers++; side.peakWorkers = Mathf.Max(side.peakWorkers, side.workers - side.lostWorkers); return; }
        if (!u.IsSummon && !u.monarch) side.kinds.Add(u.unitType);
        side.army++;
        Count(side.produced, u);
    }

    private static void Died(UnitController u)
    {
        if (Versus.Puppet) return; // 기록은 호스트가 세어 끝날 때 보낸다
        // 상대가 부순 길목 건물만 센다(직접 헌 것은 맞은 적이 없다).
        if (u != null && UnitKinds.IsWork(u.unitType) && u.currentHP <= 0f) Sides[u.CompareTag("Enemy") ? 0 : 1].razed++;
        if (u == null || u.isDecoy || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWork(u.unitType)) return;
        var side = Of(u.tag);
        Count(side.died, u);
        if (UnitKinds.IsWorker(u.unitType)) side.lostWorkers++; else { side.lostArmy++; if (!u.IsSummon) side.lostTroops++; Fell(u.CompareTag("Enemy") ? 1 : 0, u.transform.position); }
        Sides[u.CompareTag("Enemy") ? 0 : 1].kills++;
    }

    private static void Count(Dictionary<string, int> table, UnitController u)
    {
        string name = u.LinkedData != null ? u.LinkedData.unitName : u.unitType.ToString();
        table.TryGetValue(name, out int count);
        table[name] = count + 1;
    }

    // 관전 화면: 기록은 호스트가 몇 초마다 보내 주고, 그 사이의 지금 전투력만 여기서 잰다.
    private void Watched()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f || !Versus.Watching || GameManager.I == null || GameManager.I.IsGameOver) return;
        timer = 0.5f;
        for (int i = 0; i < 2; i++)
        {
            Sides[i].powerNow = ArmyPower.Team(i == 0 ? "Player" : "Enemy");
            Sides[i].peakPower = Mathf.Max(Sides[i].peakPower, Sides[i].powerNow);
        }
    }

    private float lastSample, elapsed;
    private UpgradeManager watching;

    private static void Researched(UpgradeData data, string tag)
    {
        if (data != null) Note(tag == "Enemy" ? 1 : 0, "연구: " + data.upgradeName);
    }

    private void OnDestroy() { if (watching != null) watching.OnResearched -= Researched; }

    private void Update()
    {
        if (Versus.Puppet) { Watched(); return; }
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f || GameManager.I == null || !GameManager.I.isGameStarted) return;
        if (GameManager.I.IsGameOver) { Finish(); return; }
        timer = 0.5f / Mathf.Max(1f, Time.timeScale); // 배속에서도 경기 시간 0.5초마다 잰다
        if (watching == null && UpgradeManager.I != null) { watching = UpgradeManager.I; watching.OnResearched += Researched; }
        CloseBattle();
        Homes();
        if (Watchtower.Owner[0] != towerOwner)
        {
            towerOwner = Watchtower.Owner[0];
            if (towerOwner != Watchtower.NONE) Note(towerOwner, "감시탑 점령", Watchtower.At(0));
        }
        float passed = lastSample > 0f && Time.time > lastSample ? Time.time - lastSample : 0f;
        lastSample = Time.time;
        if (SpawnManager.I != null && ResourceManager.I != null)
        {
            if (SpawnManager.I.Orders("Player").Count == 0 && ResourceManager.I.CheckCost(150, 0)) Sides[0].idleSeconds += passed;
            if (SpawnManager.I.IsPopulationFull("Player", UnitType.Worker)) Sides[0].fullSeconds += passed;
            Sides[0].peakPopulation = Mathf.Max(Sides[0].peakPopulation, SpawnManager.I.UsedPopulation("Player"));
            Sides[0].peakOutposts = Mathf.Max(Sides[0].peakOutposts,
                BaseController.activeBases.FindAll(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag("Player")).Count);
        }
        foreach (var tag in new[] { "Player", "Enemy" })
            if (BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag(tag) && ConstructionManager.IsCenter(b.transform.position)))
                Of(tag).centerSeconds += passed;
        if (Watchtower.Owner[0] != Watchtower.NONE) Sides[Watchtower.Owner[0]].towerSeconds += passed;
        var army = new int[2];
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsDrone(u.unitType) && !UnitKinds.IsWorker(u.unitType))
                army[u.CompareTag("Enemy") ? 1 : 0]++;
        for (int i = 0; i < 2; i++) Sides[i].peakArmy = Mathf.Max(Sides[i].peakArmy, army[i]);
        if (!Lab.Active) Achievements.Progress();
        elapsed += passed;
        if (elapsed >= Sides[0].history.Count * 10f)
            for (int i = 0; i < 2; i++) Sides[i].history.Add(army[i]);
        for (int i = 0; i < 2; i++)
        {
            Sides[i].powerNow = ArmyPower.Team(i == 0 ? "Player" : "Enemy");
            Sides[i].peakPower = Mathf.Max(Sides[i].peakPower, Sides[i].powerNow);
        }
        Lead(Sides[0].powerNow, Sides[1].powerNow, army[0] + army[1]);
        for (int i = 0; i < 2; i++) Output(Sides[i], elapsed);
        while (elapsed >= Sides[0].output.Count * 5f) // 화면이 끊겨도 가로축이 경기 시간과 어긋나지 않는다
            for (int i = 0; i < 2; i++) Sides[i].output.Add(Sides[i].outputNow);
        while (elapsed >= Sides[0].power.Count * 5f)
            for (int i = 0; i < 2; i++) Sides[i].power.Add(Sides[i].powerNow);
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.isConstructed && built.Add(b)) {
                var side = Of(b.tag);
                side.outpostsBuilt++;
                Note(b.CompareTag("Enemy") ? 1 : 0, ConstructionManager.IsCenter(b.transform.position) ? "중앙 거점 확보" : "거점 건설", (Vector2)b.transform.position);
                if (side.firstOutpost < 0f) side.firstOutpost = elapsed;
            }
    }
}
