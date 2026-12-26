using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// "나를 지켜라!": 본진 없이 맵 밖에서 걸어 들어오는 병력으로, 거점 자리를 옮겨 다니는 군주를 지킨다.
// 적은 여러 길목에서 몰려오고 점점 강해진다. 군주가 쓰러지면 끝이고 버틴 시간을 남긴다.
// 수치는 모두 시험하기 전의 첫 값이다. 화면은 ProtectUI가 맡는다.
public class Protect : MonoBehaviour
{
    public const int CHASE = 0, HARASS = 1, ASSASSIN = 2, BOSS = 3;
    public const float REWARD_SECONDS = 1200f;
    private const float FIRST_DEPART = 60f, MOVE_EVERY = 300f, NOTICE = 30f;
    private const float FIRST_WAVE = 60f, WAVE_SLOW = 75f, WAVE_FAST = 30f;
    private const float SHELTER_LIMIT = 20f, REFILL_EVERY = 300f, SKILL_COOLDOWN = 60f;
    private const int ENEMY_LIMIT = 150, START_IRON = 800, START_OIL = 200, START_WORKERS = 3;

    public const float PHASE = 300f; // 낮과 밤이 5분마다 바뀐다.
    public static bool Night(float t) => (int)(t / PHASE) % 2 == 1;
    private bool night;

    public static bool Active => Modes.Current == Modes.Kind.Protect && !Arena.Enabled;

    public static Protect I { get; private set; }

    public UnitController Monarch { get; private set; }
    public int Destination { get; private set; }          // 지금 향하는(머무는) 자리
    public int NextDestination { get; private set; }      // 다음 자리
    public float MoveIn { get; private set; }             // 떠나기까지 남은 초
    public bool NextShown => MoveIn <= NOTICE;
    public float Courage { get; private set; } = 100f;    // 0이 되면 달아난다
    public bool Fleeing => Time.time < fleeUntil;
    public float SkillWait { get; private set; }
    public int SupportChoices { get; private set; }       // 대장을 잡고 아직 고르지 않은 지원 수

    public static string MonarchName(UnitRace race) => race == UnitRace.Demonic ? "마왕" : race == UnitRace.Angelic ? "천신" : "국왕";
    public static string SkillName(UnitRace race) => race == UnitRace.Demonic ? "망자의 부름" : race == UnitRace.Angelic ? "가호" : "왕의 깃발";

    public static float SkillCooldown(UnitRace race) => SKILL_COOLDOWN;

    // 모드에 들어가기 전 화면, 게임 안 안내, 백과사전이 같은 말을 쓴다.
    public static string SkillText(UnitRace race) =>
        race == UnitRace.Demonic ? "마왕 곁에 해골병 5기를 불러 호위로 세웁니다." :
        race == UnitRace.Angelic ? "천신 둘레 아군과 천신의 보호막을 가득 채웁니다." :
        "둘레 아군의 공격 속도가 10초 동안 30% 늘어납니다. 곁의 휴머닉은 늘 피해를 20% 덜 받습니다.";

    public static string Trait(UnitRace race) => race == UnitRace.Demonic ? "강한 한 방" : race == UnitRace.Angelic ? "원거리 빛 공격" : "단단한 몸";

    // ───────── 마지막 공세 ─────────
    // 20분에 내 종족이 아닌 두 군주 가운데 하나가 분대를 거느리고 온다. 쓰러뜨리면 승리.
    public bool FinalWave { get; private set; }
    private readonly List<UnitController> finalLords = new List<UnitController>();

    public int LordsLeft
    {
        get
        {
            int left = 0;
            foreach (var u in finalLords)
                if (u != null && !u.isDead && u.monarch && u.gameObject.activeInHierarchy) left++;
            return left;
        }
    }

    private void Final()
    {
        FinalWave = true;
        var mine = GameManager.I.playerRace;
        float power = 1f + 0.12f * Level(Now);
        string lordName = "";
        var open = new List<int>();
        for (int i = 0; i < ProtectMap.Gates.Length; i++)
            if (Now >= ProtectMap.GateOpens[i]) open.Add(ProtectMap.Gates[i]);
        var escort = new[] { UnitType.Swordsman, UnitType.Corpse, UnitType.Warden, UnitType.Spearman, UnitType.Gluttony, UnitType.Archer, UnitType.Harpooner, UnitType.Radiant };
        var race = (UnitRace)(((int)mine + 1 + random.Next(2)) % 3);
        // 분대 둘이 서로 다른 길목으로 오고, 군주는 첫 분대를 이끈다.
        for (int s = 0; s < 2; s++)
        {
            int pick = random.Next(open.Count), gate = open[pick];
            if (open.Count > 1) open.RemoveAt(pick);
            int id = ++squadCount;
            if (s == 0 && Spawn(MonarchData(race), "Enemy", ProtectMap.Nodes[gate]) is { } lord)
            {
                lord.monarch = true;
                lord.Enlarge(1.6f);
                lord.protectRole = BOSS;
                lord.protectSquad = id;
                lord.protectSince = Now;
                attackers.Add(lord);
                finalLords.Add(lord);
                lordName = MonarchName(race);
            }
            foreach (var type in escort)
            {
                var data = DataOf(type);
                if (data == null || Spawn(data, "Enemy", ProtectMap.Nodes[gate], power) is not { } unit) continue;
                unit.protectRole = CHASE;
                unit.protectSquad = id;
                unit.protectSince = Now;
                attackers.Add(unit);
            }
        }
        ModeStage.Announce("마지막 공세!", $"적의 {lordName}이 직접 옵니다. 쓰러뜨리면 승리!");
        if (finalLords.Count > 0) Signals.Raise(Signals.Kind.Wave, finalLords[0].transform.position);
    }

    // 방금 온 원군. 발밑에 고리를 그려 알려 준다.
    public static readonly List<UnitController> Reinforced = new List<UnitController>();
    public static float ReinforcedUntil;
    private const float WARN_AHEAD = 30f;
    private bool warned;

    private bool begun;
    public const float BORED_AFTER = 45f, BORED_WARNING = 5f, WANDER = 20f;
    private const float CALM_RANGE = 10f;
    private float quiet, wanderFrom = -1f;
    private Vector3 wanderTo;
    // 말풍선을 띄우는 동안 → 밖을 돌아다니는 동안
    public bool Sighing => wanderFrom >= 0f && Time.time < wanderFrom;
    public bool Wandering => wanderFrom >= 0f && Time.time >= wanderFrom && Time.time < wanderFrom + WANDER;

    private float fleeUntil, waveIn, bossAt = 600f, refillAt = REFILL_EVERY, tick;
    private Vector3 fleeTo;
    private int moves, waves, bosses;
    private System.Random random;
    private readonly List<UnitController> attackers = new List<UnitController>();
    private readonly Dictionary<UnitController, float> hidden = new Dictionary<UnitController, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        I = null;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[Protect]", typeof(Protect));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Awake() => I = this;

    private static float Now => SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;

    private void Update()
    {
        var game = GameManager.I;
        if (!Active || game == null || !game.isGameStarted || game.IsGameOver || SpawnManager.I == null || PoolManager.I == null) return;
        if (!begun) Begin();
        float passed = Time.deltaTime;
        if (passed <= 0f) return;

        if (Monarch == null || Monarch.isDead || !Monarch.gameObject.activeInHierarchy)
        {
            game.OnGameEnd(false);
            return;
        }
        SkillWait = Mathf.Max(0f, SkillWait - passed);
        Schedule(passed);
        Waves(passed);
        if (!warned && PHASE - Now % PHASE <= WARN_AHEAD)
        {
            warned = true;
            if (!FinalWave && Now + WARN_AHEAD + 1f >= REWARD_SECONDS)
                ModeStage.Announce("마지막 공세가 다가옵니다", $"{(int)WARN_AHEAD}초 뒤 적의 군주가 옵니다. 원군도 함께 옵니다!");
            else
                ModeStage.Announce(night ? "곧 날이 밝습니다" : "해가 집니다", $"{(int)WARN_AHEAD}초 뒤 원군이 옵니다. 조금만 버티세요!");
        }
        if (Night(Now) != night)
        {
            night = !night;
            warned = false;
            RefillEscort();
        }
        if (!FinalWave && Now >= REWARD_SECONDS) Final();
        else if (FinalWave && finalLords.Count > 0 && LordsLeft == 0)
        {
            game.OnGameEnd(true);
            return;
        }
        tick += passed;
        if (tick < 0.25f) return;
        TickCourage(tick);
        TickBoredom(tick);
        TickShelters(tick);
        tick = 0f;
        // 적은 자원으로 아무것도 짓지 않는다. 병력은 길목에서만 온다.
        if (EnemyResourceManager.I != null) EnemyResourceManager.I.SpendResource(EnemyResourceManager.I.currentIron, 0);
        if (Now >= refillAt) { refillAt += REFILL_EVERY; Refill(); }
    }

    // ───────── 시작 ─────────
    private void Begin()
    {
        begun = true;
        random = new System.Random();
        foreach (var bot in FindObjectsByType<EnemyBot>(FindObjectsSortMode.None)) bot.enabled = false;

        float homeReach = 10f;
        // 양쪽 모두 본진이 없다. 내 본진 객체는 길 정보가 가리키고 있어 없애지 않고 꺼 둔다.
        foreach (var b in BaseController.activeBases.ToArray())
        {
            if (b == null || b.isOutpost) continue;
            bool foe = b.CompareTag("Enemy");
            if (!foe) homeReach = b.resourceScanRange; // 시작 거점이 본진 자리의 광맥까지 캔다
            BaseController.activeBases.Remove(b);
            b.gameObject.SetActive(false);
            if (foe) Destroy(b.gameObject);
        }
        gatePoint = new GameObject("[증원 길목]");
        gatePoint.transform.position = ProtectMap.Nodes[ProtectMap.GATE];
        // 생산한 병력과 원군은 맵 밖의 길 끝에서 걸어 들어온다.
        entryPoint = new GameObject("[증원 길]");
        entryPoint.transform.position = ProtectMap.Nodes[ProtectMap.ENTRY];
        SpawnManager.I.RefreshSpawnPoints();

        // 시작 일꾼은 시작 거점에서 다시 내보낸다.
        int workers = 0;
        UnitData worker = null;
        foreach (var u in UnitController.activeUnits.ToArray())
        {
            if (u == null) continue;
            if (u.CompareTag("Enemy")) Vanish(u);
            else if (UnitKinds.IsWorker(u.unitType)) { workers++; worker = SpawnManager.I.GetUnitDataByType(u.unitType); Vanish(u); }
        }
        // 적 쪽 본진 자리의 광맥은 치운다. 증원 길목의 것은 시작 거점이 캔다.
        foreach (var node in FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
        {
            Vector3 p = node.transform.position;
            if (Mathf.Abs(p.x) <= 8f && p.y > LaneMap.END - 8f) { node.gameObject.SetActive(false); Destroy(node.gameObject); }
        }
        var bank = ResourceManager.I;
        if (bank != null) bank.AddResource(Mathf.Max(0, START_IRON - bank.currentIron), Mathf.Max(0, START_OIL - bank.currentOil));

        int first = random.Next(2) == 0 ? ProtectMap.A : ProtectMap.B;
        var home = ConstructionManager.I != null ? ConstructionManager.I.Grant(Gate, "Player", homeReach) : null;
        if (home != null)
        {
            if (worker == null) worker = SpawnManager.I.UnitsOf(GameManager.I.playerRace).Find(u => u != null && UnitKinds.IsWorker(u.type));
            if (worker != null)
                for (int i = 0; i < Mathf.Max(workers, START_WORKERS); i++) Spawn(worker, "Player", home.transform.position + Vector3.up);
        }

        Summon();
        foreach (var type in Escorts(GameManager.I.playerRace, 0)) Guard(type, Gate + Vector3.up * 2f);
        Destination = ProtectMap.GATE;
        NextDestination = first;
        MoveIn = FIRST_DEPART;
        waveIn = FIRST_WAVE;
    }

    // 종족별 원군. 한 번에 오는 값(철 + 기름 × 2)을 비슷하게 맞췄다: 시작 500~600, 그 뒤 1000~1100.
    private static UnitType[] Escorts(UnitRace race, int tier)
    {
        const UnitType Sw = UnitType.Swordsman, Ar = UnitType.Archer, Sp = UnitType.Spearman, Mg = UnitType.Mage,
                       Ha = UnitType.Harpooner, Co = UnitType.Corpse, Su = UnitType.Succubus, Gl = UnitType.Gluttony,
                       Wa = UnitType.Warden, Ra = UnitType.Radiant, Ph = UnitType.Phantom;
        if (race == UnitRace.Demonic)
            return tier == 0 ? new[] { Ha, Ha, Ha, Ha } : tier == 1 ? new[] { Co, Co, Co, Co, Co, Co } : new[] { Gl, Su, Gl, Su, Gl, Su };
        if (race == UnitRace.Angelic)
            return tier == 0 ? new[] { Wa, Wa, Wa } : tier == 1 ? new[] { Ra, Ra, Ra, Ra } : new[] { Ph, Ph, Ph, Ph };
        return tier == 0 ? new[] { Sw, Sw, Sw, Sw } : tier == 1 ? new[] { Ar, Ar, Ar, Ar, Ar, Ar } : new[] { Sp, Mg, Sp, Mg, Sp, Mg };
    }

    private static UnitData DataOf(UnitType type)
    {
        Angelic.Install();
        return SpawnManager.I.GetUnitDataByType(type);
    }

    private void Guard(UnitType type, Vector3 at)
    {
        var data = DataOf(type);
        if (data == null || Spawn(data, "Player", at) is not { } guard) return;
        guard.royal = guard.bodyguard = true;
        guard.squadSlot = -1;
    }

    // 낮과 밤이 바뀔 때마다 쓰러진 호위를 군주 곁에 다시 채운다. 시간이 갈수록 나은 병사가 온다.
    private void RefillEscort()
    {
        int alive = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && u != Monarch && !u.isDead && u.royal && u.bodyguard && u.CompareTag("Player")) alive++;
        Reinforced.Clear();
        var names = new Dictionary<string, int>();
        var set = Escorts(GameManager.I.playerRace, Mathf.Min(2, (int)(Now / PHASE)));
        for (int i = alive; i < set.Length; i++)
        {
            var before = new HashSet<UnitController>(UnitController.activeUnits);
            Guard(set[i], Monarch.transform.position);
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || before.Contains(u)) continue;
                Reinforced.Add(u);
                var data = DataOf(u.unitType);
                string name = data != null ? data.unitName : "병사";
                names.TryGetValue(name, out int n);
                names[name] = n + 1;
            }
        }
        string sky = night ? "밤이 되었습니다" : "날이 밝았습니다";
        if (Reinforced.Count == 0) { ModeStage.Announce(sky, $"호위가 가득 차 있어 원군은 쉬고 있습니다 ({set.Length}명)"); return; }
        var list = new List<string>();
        foreach (var pair in names) list.Add($"{pair.Key} {pair.Value}");
        ReinforcedUntil = Time.time + 8f;
        ModeStage.Announce($"원군 {Reinforced.Count}명 도착!", $"{sky}. {string.Join(", ", list)} 이(가) {MonarchName(GameManager.I.playerRace)} 곁에 섰습니다");
        Signals.Mine = true;
        Signals.Raise(Signals.Kind.Wave, Monarch.transform.position);
    }

    private static void Vanish(UnitController u)
    {
        if (u.GetComponent<WorkerAbility>() is { } worker) worker.OnDie();
        u.isDead = true;
        PoolManager.I.Return(u.unitType, u.gameObject);
    }

    private static Vector3 Gate => ProtectMap.Nodes[ProtectMap.GATE];

    private static GameObject gatePoint, entryPoint;
    public static Transform Entry => Active && entryPoint != null ? entryPoint.transform : null;

    // 편의 근거지. 이 모드의 내 편은 본진이 없어 증원 길목을 가리킨다(병력이 나오고 물러나는 곳).
    public static GameObject Home(string tag) =>
        Active && tag == "Player" && gatePoint != null ? gatePoint : GameObject.FindGameObjectWithTag(tag);

    private static UnitController Spawn(UnitData data, string team, Vector3 at, float power = 1f)
    {
        var go = PoolManager.I.Get(data.type);
        if (go == null) return null;
        go.transform.position = at + (Vector3)(Random.insideUnitCircle * 1.5f);
        var unit = go.GetComponent<UnitController>();
        unit.Initialize(data, team);
        if (power != 1f)
        {
            unit.protectPower = power;
            unit.RecalculateStats();
            unit.currentHP = unit.maxHP;
        }
        return unit;
    }

    // 군주의 능력치는 그 종족의 튼튼한 병사를 바탕으로 만든다. 그림은 monarch 표시를 보고 그래픽 코드가 입힌다.
    // 국왕은 단단한 몸, 마왕은 강한 한 방, 천신은 원거리 공격으로 갈린다. 내 군주와 마지막 공세의 군주가 같은 값을 쓴다.
    public static UnitData MonarchData(UnitRace race)
    {
        var type = race == UnitRace.Demonic ? UnitType.Gluttony : race == UnitRace.Angelic ? UnitType.Warden : UnitType.Swordsman;
        var source = DataOf(type);
        var data = Instantiate(source);
        data.name = data.unitName = MonarchName(race);
        data.hp = race == UnitRace.Demonic ? 2600f : race == UnitRace.Angelic ? 1500f : 3800f;
        data.shield = race == UnitRace.Angelic ? 2000f : 0f;
        data.defense = race == UnitRace.Humanic ? 25f : 15f;
        data.attackDamage = race == UnitRace.Demonic ? 80f : race == UnitRace.Angelic ? 35f : 25f;
        data.attackCooldown = race == UnitRace.Demonic ? 2f : race == UnitRace.Angelic ? 1.5f : 1f;
        if (race == UnitRace.Angelic)
        {
            data.isRangedUnit = true;
            data.attackRange = 5f;
        }
        data.moveSpeed = source.moveSpeed * 0.75f;
        data.isFlyingUnit = false;
        return data;
    }

    private void Summon()
    {
        var data = MonarchData(GameManager.I.playerRace);
        Monarch = Spawn(data, "Player", Gate + Vector3.up * 3f);
        if (Monarch == null) return;
        Monarch.monarch = true;
        Monarch.Enlarge(1.6f);
    }

    // 그 종족의 병사를 값이 싼 순서로 고른다. 지원 전담과 일꾼은 뺀다.
    private static List<UnitData> Roster(UnitRace race)
    {
        Angelic.Install();
        var list = SpawnManager.I.UnitsOf(race).FindAll(u => u != null && !UnitKinds.IsWorker(u.type) && !UnitKinds.IsDrone(u.type) &&
            !UnitKinds.IsFixed(u.type) && !UnitKinds.CannotAttack(u.type) && u.type != UnitType.Bomber && u.attackDamage > 0f);
        list.Sort((a, b) => (a.ironCost + a.oilCost * 2).CompareTo(b.ironCost + b.oilCost * 2));
        return list;
    }

    // ───────── 군주 ─────────
    public static Vector3 MonarchGoal
    {
        get
        {
            var p = I;
            if (p == null || p.Monarch == null) return Gate;
            if (p.Fleeing) return p.fleeTo;
            if (p.Wandering) return p.wanderTo;
            return ProtectMap.Nodes[p.Destination];
        }
    }

    private int[] Stops()
    {
        float t = Now;
        if (t < 360f) return new[] { ProtectMap.A, ProtectMap.B };
        if (t < 720f) return new[] { ProtectMap.C, ProtectMap.D, ProtectMap.TOWER };
        return new[] { ProtectMap.E, ProtectMap.F, ProtectMap.C, ProtectMap.D, ProtectMap.TOWER };
    }

    private void Schedule(float passed)
    {
        MoveIn -= passed;
        if (MoveIn > 0f) return;
        Destination = NextDestination;
        moves++;
        var stops = Stops();
        int next;
        do next = stops[random.Next(stops.Length)];
        while (next == Destination);
        // 12분을 넘기면 처음에는 새로 열린 적 쪽 자리로 간다.
        if (Now >= 720f && Destination != ProtectMap.E && Destination != ProtectMap.F && moves % 2 == 0)
            next = random.Next(2) == 0 ? ProtectMap.E : ProtectMap.F;
        NextDestination = next;
        MoveIn = MOVE_EVERY;
        if (UIManager.I != null) UIManager.I.ShowToast($"{MonarchName(GameManager.I.playerRace)} 행차: {ProtectMap.SpotName(Destination)}");
    }

    // 둘레의 적이 호위보다 많으면 담력이 줄고, 바닥나면 잠깐 내 편 쪽으로 달아난다.
    private void TickCourage(float passed)
    {
        if (Fleeing) return;
        Vector3 at = Monarch.transform.position;
        int foes = 0, friends = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u == Monarch || u.isDead || u.isDecoy || UnitKinds.IsWorker(u.unitType) || UnitKinds.IsDrone(u.unitType)) continue;
            if (((Vector2)(u.transform.position - at)).sqrMagnitude > 64f) continue;
            if (u.CompareTag("Enemy")) foes++; else friends++;
        }
        if (foes > friends) Courage -= passed * Mathf.Min(25f, 5f + (foes - friends) * 3f);
        else Courage = Mathf.Min(100f, Courage + passed * 12f);
        if (Courage > 0f) return;
        Courage = 50f;
        fleeUntil = Time.time + 5f;
        fleeTo = Refuge(at);
        if (UIManager.I != null) UIManager.I.ShowToast($"{MonarchName(GameManager.I.playerRace)}: 겁을 먹고 달아납니다");
    }

    // 둘레가 오래 조용하면 심심해져 적 길목 쪽으로 나가 돌아다닌다. 적을 만나면 내 편 쪽으로 달아난다.
    private void TickBoredom(float passed)
    {
        Vector3 at = Monarch.transform.position;
        bool near = false;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.CompareTag("Enemy") && !u.isStealthed &&
                ((Vector2)(u.transform.position - at)).sqrMagnitude <= CALM_RANGE * CALM_RANGE) { near = true; break; }

        if (near)
        {
            quiet = 0f;
            if (wanderFrom < 0f) return;
            bool outside = Wandering;
            wanderFrom = -1f;
            if (!outside || Fleeing) return;
            fleeUntil = Time.time + 5f;
            fleeTo = Refuge(at);
            return;
        }
        if (wanderFrom >= 0f)
        {
            if (Wandering && ((Vector2)(wanderTo - at)).sqrMagnitude < 4f) wanderTo = Stroll(at);
            if (Time.time >= wanderFrom + WANDER) { wanderFrom = -1f; quiet = 0f; }
            return;
        }
        quiet += passed;
        if (quiet < BORED_AFTER || Fleeing) return;
        wanderTo = Stroll(at);
        wanderFrom = Time.time + BORED_WARNING;
    }

    // 가까운 곳 가운데 아무 데나(적 길목 쪽도 간다)
    private Vector3 Stroll(Vector3 from)
    {
        var near = new List<Vector3>();
        for (int i = 1; i < ProtectMap.ENTRY; i++)
        {
            float d = ((Vector2)from - ProtectMap.Nodes[i]).magnitude;
            if (d > 6f && d < 28f) near.Add(ProtectMap.Nodes[i]);
        }
        return near.Count == 0 ? from : near[random.Next(near.Count)];
    }

    // 가장 가까운 내 병사(멀리 있는)나 거점, 길목
    private Vector3 Refuge(Vector3 at)
    {
        Vector3 best = Gate;
        float near = (Gate - at).sqrMagnitude;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.CompareTag("Player")) Closer(b.transform.position);
        foreach (var u in UnitController.activeUnits)
            if (u != null && u != Monarch && !u.isDead && (u.royal || ArmySquads.IsArmy(u))) Closer(u.transform.position);
        return best;

        void Closer(Vector3 p)
        {
            float d = (p - at).sqrMagnitude;
            if (d > 36f && d < near) { near = d; best = p; }
        }
    }

    public bool UseSkill()
    {
        if (!begun || SkillWait > 0f || Monarch == null || Monarch.isDead) return false;
        SkillWait = SKILL_COOLDOWN;
        var race = GameManager.I.playerRace;
        Vector3 at = Monarch.transform.position;
        if (race == UnitRace.Demonic)
        {
            var before = new HashSet<UnitController>(UnitController.activeUnits);
            for (int i = 0; i < 5; i++) UnitController.RaiseSkeleton(at + (Vector3)(Random.insideUnitCircle * 2f), "Player");
            foreach (var u in UnitController.activeUnits)
                if (u != null && !before.Contains(u)) u.bodyguard = true;
        }
        else
        {
            foreach (var u in UnitController.activeUnits.ToArray())
            {
                if (u == null || u.isDead || !u.CompareTag("Player") || ((Vector2)(u.transform.position - at)).sqrMagnitude > 64f) continue;
                if (race == UnitRace.Angelic) u.currentShield = u.maxShield;
                else if (u != Monarch) u.ApplyTemporaryAttackSpeedBuff(0.3f, 10f);
            }
        }
        Signals.Raise(Signals.Kind.Command, at);
        return true;
    }

    // 국왕 곁의 아군은 피해를 덜 받는다.
    public static bool Guarded(UnitController u)
    {
        var p = I;
        return Active && p != null && p.Monarch != null && u != p.Monarch && u.CompareTag("Player") && u.unitRace == UnitRace.Humanic &&
               ((Vector2)(u.transform.position - p.Monarch.transform.position)).sqrMagnitude <= 49f;
    }

    public static Vector3 EscortSpot(UnitController u)
    {
        var p = I;
        if (p == null || p.Monarch == null) return u.transform.position;
        int seed = u.GetHashCode() & 0x7fffffff;
        float angle = seed % 360 * Mathf.Deg2Rad, reach = u.isRangedUnit ? 1.6f : 3f;
        return p.Monarch.transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * reach;
    }

    // ───────── 적 ─────────
    public static Vector3 EnemyGoal(UnitController u)
    {
        var p = I;
        if (p == null || p.Monarch == null) return u.transform.position;
        if (p.Waits(u)) return u.transform.position;
        if (u.protectRole == HARASS)
        {
            BaseController near = null;
            foreach (var b in BaseController.activeBases)
                if (b != null && b.isOutpost && b.CompareTag("Player") &&
                    (near == null || (b.transform.position - u.transform.position).sqrMagnitude < (near.transform.position - u.transform.position).sqrMagnitude)) near = b;
            if (near != null) return near.transform.position;
        }
        return p.Monarch.transform.position;
    }

    public static GameObject InReach(UnitController u)
    {
        var p = I;
        if (p == null || p.Monarch == null || !u.CanHit(p.Monarch)) return null;
        float reach = u.attackRange + 0.6f;
        return ((Vector2)(p.Monarch.transform.position - u.transform.position)).sqrMagnitude <= reach * reach ? p.Monarch.gameObject : null;
    }

    public static int Level(float t) => t < 300f ? 0 : t < 600f ? 1 : t < 900f ? 2 : t < REWARD_SECONDS ? 3 : 3 + (int)((t - REWARD_SECONDS) / 240f);
    public static float WaveGap(float t) => Mathf.Lerp(WAVE_SLOW, WAVE_FAST, t / REWARD_SECONDS);
    private static int WaveSize(float t) => t < 300f ? 3 + (int)(t / 150f) : t < 600f ? 7 : t < 900f ? 10 : t < REWARD_SECONDS ? 13 : 15 + (int)((t - REWARD_SECONDS) / 120f);

    private void Waves(float passed)
    {
        float t = Now;
        for (int i = attackers.Count - 1; i >= 0; i--)
            if (attackers[i] == null || attackers[i].isDead || attackers[i].protectRole < 0)
            {
                if (attackers[i] != null && attackers[i].isDead && attackers[i].protectRole == BOSS) SupportChoices++;
                attackers.RemoveAt(i);
            }
        if (FinalWave || t >= REWARD_SECONDS) return; // 마지막 공세 뒤로는 새로 오지 않는다.
        if (t >= bossAt)
        {
            bosses++;
            bossAt += t < REWARD_SECONDS ? 300f : Mathf.Max(120f, 300f - 30f * bosses);
            Boss();
        }
        waveIn -= passed;
        if (waveIn > 0f) return;
        waveIn = WaveGap(t);
        waves++;

        March(t);
    }

    // ───────── 침공 분대 ─────────
    // 세 종족이 섞인 분대. 뒤의 분대일수록 늦게 나온다.
    private static readonly (float opens, string name, UnitType[] units)[] Squads =
    {
        (0f, "방패벽", new[] { UnitType.Swordsman, UnitType.Corpse, UnitType.Warden, UnitType.Archer }),
        (180f, "기습대", new[] { UnitType.Skirmisher, UnitType.Cavalry, UnitType.Phantom }),
        (420f, "진군대", new[] { UnitType.Spearman, UnitType.Harpooner, UnitType.Guardian }),
        (600f, "포격대", new[] { UnitType.Gluttony, UnitType.Ballista, UnitType.Luminar }),
        (900f, "공중대", new[] { UnitType.Gargoyle, UnitType.Balloon, UnitType.Seraph }),
    };
    private const float MARCH_TOGETHER = 45f, CLOSE = 12f;
    private int squadCount;
    // 분대마다 가장 뒤처진 인원의 남은 거리
    private readonly Dictionary<int, float> rear = new Dictionary<int, float>();
    private float rearAt;

    private static int Cost(UnitData d) => d.ironCost + d.oilCost * 2;

    // 한 번의 공세에 쓰는 값. 한 종족이 쳐들어올 때의 평균과 같게 잡아 더 세지지 않게 한다.
    private static float Budget(float t)
    {
        float sum = 0f;
        for (int r = 0; r < 3; r++)
        {
            var list = Roster((UnitRace)r);
            if (list.Count == 0) continue;
            int kinds = Mathf.Clamp(t < 300f ? 2 : t < 600f ? 5 : t < 900f ? list.Count - 1 : list.Count, 1, list.Count);
            float total = 0f;
            for (int i = 0; i < kinds; i++) total += Cost(list[i]);
            sum += total / kinds;
        }
        return sum / 3f * WaveSize(t);
    }

    private void March(float t)
    {
        var open = new List<int>();
        for (int i = 0; i < ProtectMap.Gates.Length; i++)
            if (t >= ProtectMap.GateOpens[i]) open.Add(ProtectMap.Gates[i]);
        var ready = new List<int>();
        for (int i = 0; i < Squads.Length; i++)
            if (t >= Squads[i].opens) ready.Add(i);

        int count = t < 300f ? 1 : t < 600f ? 2 : 3;
        float share = Budget(t) / count;
        int size = WaveSize(t), room = ENEMY_LIMIT - attackers.Count;
        // 적의 수가 한도에 닿으면 더 나오는 대신 강해진다.
        float power = 1f + 0.12f * Level(t) + Mathf.Max(0, size - room) * 0.04f;

        var gates = new List<int>(open);
        for (int s = 0; s < count && room > 0; s++)
        {
            // 새로 열린 분대부터 차례로 돌아가며 나온다.
            var squad = Squads[ready[(waves + s) % ready.Count]];
            if (gates.Count == 0) gates.AddRange(open);
            int pick = random.Next(gates.Count), gate = gates[pick];
            gates.RemoveAt(pick);
            // 두 번째 분대는 거점을 노린다. 한 분대만 올 때는 번갈아 가며.
            bool raid = t >= 240f && (count > 1 ? s == 1 : waves % 2 == 0);
            int id = ++squadCount;
            float spent = 0f;
            for (int i = 0; i < 12 && room > 0; i++)
            {
                var data = DataOf(squad.units[i % squad.units.Length]);
                if (data == null) continue;
                if (i >= 2 && spent + Cost(data) * 0.5f > share) break;
                var unit = Spawn(data, "Enemy", ProtectMap.Nodes[gate], power);
                if (unit == null) continue;
                spent += Cost(data);
                room--;
                unit.protectRole = raid ? HARASS : CHASE;
                unit.protectSquad = id;
                unit.protectSince = t;
                attackers.Add(unit);
            }
        }
        // 10분부터는 이따금 암살자 둘이 따로 군주를 노린다.
        if (t >= 600f && waves % 2 == 0)
            for (int i = 0; i < 2 && room > 0; i++, room--)
            {
                var data = DataOf(i == 0 ? UnitType.Phantom : t >= 900f ? UnitType.Gargoyle : UnitType.Cavalry);
                if (data == null) continue;
                var unit = Spawn(data, "Enemy", ProtectMap.Nodes[open[random.Next(open.Count)]], power);
                if (unit == null) continue;
                unit.protectRole = ASSASSIN;
                attackers.Add(unit);
            }
    }

    // 앞선 인원은 뒤처진 인원을 잠시 기다려 뭉쳐서 온다.
    private bool Waits(UnitController u)
    {
        if (u.protectSquad == 0 || Now - u.protectSince > MARCH_TOGETHER) return false;
        if (Time.time >= rearAt)
        {
            rearAt = Time.time + 0.5f;
            rear.Clear();
            foreach (var other in attackers)
            {
                if (other == null || other.isDead || other.protectSquad == 0) continue;
                float far = Vector2.Distance(other.transform.position, Monarch.transform.position);
                if (!rear.TryGetValue(other.protectSquad, out float was) || far > was) rear[other.protectSquad] = far;
            }
        }
        float mine = Vector2.Distance(u.transform.position, Monarch.transform.position);
        return mine > CLOSE && rear.TryGetValue(u.protectSquad, out float last) && mine < last - 4f;
    }

    private static readonly string[] WaveNames = { "검은 행군", "붉은 나팔", "강철 파도", "불타는 밤", "마지막 새벽" };

    private void Boss()
    {
        var list = Roster((UnitRace)(bosses % 3)).FindAll(u => !u.isFlyingUnit); // 대장은 종족을 돌아가며
        if (list.Count == 0) return;
        list.Sort((a, b) => b.hp.CompareTo(a.hp));
        var unit = Spawn(list[0], "Enemy", ProtectMap.Nodes[ProtectMap.FRONT], 3f + 0.4f * (bosses - 1));
        if (unit == null) return;
        unit.protectRole = BOSS;
        unit.Enlarge(1.7f);
        attackers.Add(unit);
        // 큰 공세마다 이름과 뿔나팔
        ModeStage.Announce($"제{bosses}공세 · {WaveNames[(bosses - 1) % WaveNames.Length]}", "대장이 앞장섰습니다. 쓰러뜨리면 지원을 받습니다");
        Signals.Raise(Signals.Kind.Wave, unit.transform.position);
    }

    // ───────── 대장을 잡은 지원 ─────────
    public static readonly string[] Supports = { "원군 한 무리", "보급: 철 800, 기름 400", "군주의 체력 모두 회복" };

    public void Choose(int support)
    {
        if (SupportChoices <= 0 || Monarch == null) return;
        SupportChoices--;
        if (support == 0)
            foreach (var type in Escorts(GameManager.I.playerRace, 1))
            {
                var data = DataOf(type);
                if (data != null) Spawn(data, "Player", ProtectMap.Nodes[ProtectMap.ENTRY]);
            }
        else if (support == 1) ResourceManager.I.AddResource(800, 400);
        else { Monarch.currentHP = Monarch.maxHP; Monarch.currentShield = Monarch.maxShield; }
    }

    // ───────── 건물과 광맥 ─────────
    // 한 건물에는 20초까지만 숨는다.
    private void TickShelters(float passed)
    {
        var inside = new HashSet<UnitController>();
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            foreach (var u in b.garrisonedUnits.ToArray())
            {
                if (u == null) continue;
                inside.Add(u);
                hidden.TryGetValue(u, out float time);
                time += passed;
                hidden[u] = time;
                if (time < SHELTER_LIMIT) continue;
                u.shelterBan = Time.time + SHELTER_LIMIT;
                b.ReleaseWhere(x => x == u);
                inside.Remove(u);
            }
        }
        var gone = new List<UnitController>();
        foreach (var u in hidden.Keys) if (!inside.Contains(u)) gone.Add(u);
        foreach (var u in gone) hidden.Remove(u);
    }

    public static void Bury(BaseController b)
    {
        foreach (var u in b.garrisonedUnits.ToArray())
        {
            if (u == null) continue;
            u.sheltered = false;
            u.holdBase = null;
            u.gameObject.SetActive(true);
            if (u.GetComponent<WorkerAbility>() is { } worker) worker.OnDie();
            u.FinishDeath();
        }
        b.garrisonedUnits.Clear();
    }

    private static void Refill()
    {
        foreach (var node in FindObjectsByType<ResourceNode>(FindObjectsSortMode.None)) node.currentAmount = node.maxAmount;
        if (UIManager.I != null) UIManager.I.ShowToast("광맥과 유전이 다시 찼습니다");
    }

    // ───────── 기록과 보상 ─────────
    public static int Best(int race) => PlayerPrefs.GetInt("lt.protect.best." + race, 0);
    public static bool SkinEarned(int race) => PlayerPrefs.GetInt("lt.skin.seol." + race, 0) > 0;
    public static string Mark(int seconds) =>
        seconds >= 900 ? "은" : seconds >= 600 ? "동" : "";

    public static string Record(int race, int seconds, bool won)
    {
        int best = Best(race);
        bool newly = won && !SkinEarned(race);
        if (seconds > best) PlayerPrefs.SetInt("lt.protect.best." + race, seconds);
        if (won) PlayerPrefs.SetInt("lt.skin.seol." + race, 1);
        PlayerPrefs.Save();
        var lord = I != null ? I.Monarch : null;
        if (won && !Replay.Playing) Achievements.Protected(lord != null && lord.maxHP > 0f ? lord.currentHP / lord.maxHP : 0f);
        string mark = won ? "금" : Mark(seconds);
        string head = won ? $"마지막 공세를 막아 냈습니다!  {seconds / 60}:{seconds % 60:00}" : $"군주가 쓰러졌습니다. {seconds / 60}:{seconds % 60:00} 버팀";
        return head + (mark.Length > 0 ? $" · {mark} 표식" : "") +
               (newly ? " · 설날 스킨 획득" : !SkinEarned(race) && seconds >= 600 ? " · 마지막 공세를 막으면 설날 스킨" : !won && seconds > best ? " · 최고 기록" : "");
    }
}
