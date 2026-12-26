using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 길목 건물: 거점이나 본진에 붙은 길목의 한가운데에 짓는다. 세 종족 모두 철 150.
// 휴머닉 목책(적 지상 유닛을 막는다), 데모닉 포탑(공중까지 쏜다), 엔젤릭 신전(길목의 엔젤릭 보호막을 채운다).
public static class RoadWorks
{
    public const int PRICE = 150;
    public static int Price => Challenge.WorkPrice(PRICE); // 지금 판의 값
    // 목책 그림이 덮어야 하는 반폭. 지상 유닛이 걷는 길은 가운데 선에서 3 안쪽이다.
    public const float WALL_HALF = 3.5f;
    public const float BUILD_SECONDS = 8f, SHRINE_RADIUS = 19f, TURRET_RANGE = 4f, SHRINE_RATE = 12f;
    private const float HOME_RADIUS = 8f, SPOT_RADIUS = 7f;

    public class Segment
    {
        public Vector3 a, b, at;   // 양 끝 거점 자리와 길목 한가운데
        public Vector3 along;      // 길을 따라가는 방향(길이 1)
        public int lane;
        public UnitController work;
        public WorkerAbility builder;
        public bool Occupied => work != null && !work.isDead && work.gameObject.activeSelf && work.roadWork == this;
    }

    private static List<Segment> segments;
    private static readonly UnitData[] data = new UnitData[3];
    private static PoolManager installed;
    private static readonly float[] nextBot = new float[2];

    public static bool Placing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode) => Reset();

    public static void Reset()
    {
        segments = null;
        Placing = false;
        nextBot[0] = nextBot[1] = 0f;
    }

    public static List<Segment> Segments
    {
        get
        {
            if (segments != null) return segments;
            segments = new List<Segment>();
            float[] rows = { -LaneMap.END, -LaneMap.BEND, 0f, LaneMap.BEND, LaneMap.END };
            for (int lane = 0; lane < 2; lane++)
            {
                float x = lane == LaneMap.LEFT ? -LaneMap.LANE_X : LaneMap.LANE_X;
                for (int i = 0; i + 1 < rows.Length; i++)
                {
                    var seg = new Segment
                    {
                        lane = lane,
                        // 1대1은 두 갈래가 왕성 하나(x 0)로 모이고, 2대2는 갈래마다 왕성이 있어 끝까지 곧다.
                        a = new Vector3(i == 0 && !LaneMap.Team ? 0f : x, rows[i], 0f),
                        b = new Vector3(i + 1 == rows.Length - 1 && !LaneMap.Team ? 0f : x, rows[i + 1], 0f),
                    };
                    Vector3 d = seg.b - seg.a;
                    float length = d.magnitude;
                    seg.along = d / length;
                    // 원(본진 8, 거점 7) 사이에 남는 길의 한가운데
                    float from = i == 0 ? HOME_RADIUS : SPOT_RADIUS, to = i + 1 == rows.Length - 1 ? HOME_RADIUS : SPOT_RADIUS;
                    seg.at = seg.a + seg.along * (from + (length - from - to) * 0.5f);
                    segments.Add(seg);
                }
            }
            return segments;
        }
    }

    public static UnitData DataOf(UnitRace race) => data[(int)race];
    public static UnitData DataByType(UnitType type)
    {
        EnsureData();
        return System.Array.Find(data, d => d.type == type);
    }

    public static string NameOf(UnitRace race) => race == UnitRace.Humanic ? "목책" : race == UnitRace.Demonic ? "포탑" : "신전";

    private static UnitRace Race(string team) => team == "Enemy" ? GameManager.I.enemyRace : GameManager.I.playerRace;

    private static UnitData Make(UnitRace race, UnitType type, string name, string about, float hp, float defense, float attack, float range)
    {
        var d = ScriptableObject.CreateInstance<UnitData>();
        d.name = d.unitName = name;
        d.type = type; d.race = race; d.description = about;
        d.hp = hp; d.defense = defense; d.attackDamage = attack; d.attackCooldown = 1f;
        d.attackRange = Mathf.Max(0.5f, range); d.detectRange = Mathf.Max(6f, range);
        d.moveSpeed = 0f; d.ironCost = PRICE; d.oilCost = 0;
        d.isRangedUnit = range > 1f; d.isMechanical = true;
        return d;
    }

    // 세 건물의 자료. 백과사전은 경기를 시작하기 전에도 쓴다.
    public static void EnsureData()
    {
        if (data[0] != null) return;
        data[0] = Make(UnitRace.Humanic, UnitType.Palisade, "목책", "적의 지상 유닛이 길목을 지나지 못합니다(짓는 중에도). 부숴야 지나갑니다. 붙은 거점에서 수리 명령을 내리면 일꾼이 고칩니다.", 1100f, 10f, 0f, 0f);
        data[1] = Make(UnitRace.Demonic, UnitType.Turret, "포탑", $"사거리 {TURRET_RANGE} 안의 적을 쏩니다. 공중 유닛도 공격합니다.", 500f, 5f, 14f, TURRET_RANGE);
        data[2] = Make(UnitRace.Angelic, UnitType.Shrine, "신전", $"사거리 {SHRINE_RADIUS} 안의 엔젤릭 유닛 보호막을 채웁니다.", 700f, 5f, 0f, 0f);
        string[] icons = { "Palisade", "Turret", "Shrine" };
        for (int i = 0; i < data.Length; i++) data[i].icon = Resources.Load<Sprite>("LTArt/Icons/Building_" + icons[i]);
    }

    // 게임 장면마다 한 번
    public static void Install()
    {
        var pool = PoolManager.I;
        if (pool == null || pool == installed) return;
        installed = pool;
        EnsureData();
        Angelic.Register(pool, UnitType.Palisade, UnitType.Archer);
        Angelic.Register(pool, UnitType.Turret, UnitType.Archer);
        Angelic.Register(pool, UnitType.Shrine, UnitType.Archer);
    }

    private static bool Owns(string team, Vector3 end)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isConstructed && b.CompareTag(team) && (b.transform.position - end).sqrMagnitude < 9f) return true;
        return false;
    }

    public static bool CanBuild(string team, Segment seg) => !Challenge.NoWorks(team) && !seg.Occupied && (Owns(team, seg.a) || Owns(team, seg.b));

    // 적 병력이 올라선 길목에는 짓지 못한다. 짓던 것은 그대로 둔다. 숨은 적은 세지 않는다(위치가 드러나지 않게).
    public const float BLOCK_RANGE = 4f;
    public static bool Blocked(string team, Segment seg)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isStealthed && u.gameObject.activeInHierarchy && !u.CompareTag(team) && !u.IsStaticUnit &&
                ((Vector2)(u.transform.position - seg.at)).sqrMagnitude <= BLOCK_RANGE * BLOCK_RANGE) return true;
        return false;
    }

    public static bool Affordable(string team) =>
        team == "Enemy" ? EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(Price, 0)
                        : ResourceManager.I != null && ResourceManager.I.CheckCost(Price, 0);

    public static bool Build(string team, Segment seg)
    {
        if (GameManager.I == null || PoolManager.I == null || seg == null || !CanBuild(team, seg) || Blocked(team, seg) || !Affordable(team)) return false;
        var unitData = DataOf(Race(team));
        if (unitData == null) return false;
        if (Worker(team, seg.at) == null) return false; // 지으러 보낼 일꾼이 있어야 한다
        if (team == "Player" && Versus.Relay(NetCommand.Kind.RoadWork, Segments.IndexOf(seg))) return true;
        var go = PoolManager.I.Get(unitData.type);
        if (go == null) return false;
        if (team == "Enemy") EnemyResourceManager.I.SpendResource(Price, 0);
        else ResourceManager.I.SpendResource(Price, 0);
        go.transform.position = seg.at;
        go.transform.rotation = Quaternion.identity;
        var unit = go.GetComponent<UnitController>();
        unit.Initialize(unitData, team);
        unit.BeginWork(seg);
        seg.work = unit;
        seg.builder = null;
        Call(seg, team);
        MatchStats.Of(team).works++;
        if (Versus.Human(team)) Versus.Cue(team, Signals.Kind.Construct, seg.at);
        return true;
    }

    // 다 지어진 건물을 값 없이 세운다(도전 과제의 BOT 혜택).
    public static void Grant(string team, Segment seg, UnitData unitData)
    {
        if (seg == null || seg.Occupied || unitData == null || PoolManager.I == null) return;
        var go = PoolManager.I.Get(unitData.type);
        if (go == null) return;
        go.transform.position = seg.at;
        go.transform.rotation = Quaternion.identity;
        var unit = go.GetComponent<UnitController>();
        unit.Initialize(unitData, team);
        unit.BeginWork(seg);
        unit.CompleteWork();
        seg.work = unit;
        seg.builder = null;
    }

    // 사람이 고른 길목에 짓는다. 못 짓는 까닭을 그 사람에게 알려 준다.
    public static bool Order(string team, Segment seg)
    {
        if (seg == null || !CanBuild(team, seg)) return false;
        if (Blocked(team, seg)) { Versus.Toast(team, "길목에 적이 있어 지을 수 없습니다"); return false; }
        if (!Affordable(team)) { Versus.Toast(team, $"자원이 부족합니다 (철 {Price})"); return false; }
        if (Worker(team, seg.at) == null) { Versus.Toast(team, "지으러 보낼 일꾼이 없습니다"); return false; }
        return Build(team, seg);
    }

    // 손이 빈 일꾼 가운데 가장 가까운 일꾼
    public static WorkerAbility Worker(string team, Vector3 at)
    {
        WorkerAbility best = null;
        float nearest = float.MaxValue;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.gameObject.activeInHierarchy || !u.CompareTag(team) || u.mate || !UnitKinds.IsWorker(u.unitType)) continue;
            var worker = u.GetComponent<WorkerAbility>();
            if (worker == null || !worker.Free) continue;
            float d = (u.transform.position - at).sqrMagnitude + (u.squadSlot >= 0 ? 1000000f : 0f);
            if (d < nearest) { nearest = d; best = worker; }
        }
        return best;
    }

    // 공사 중인 건물에 일꾼을 보낸다.
    public static void Call(Segment seg, string team)
    {
        var worker = Worker(team, seg.at);
        if (worker == null) return;
        seg.builder = worker;
        worker.StartRoadJob(seg, seg.work);
    }

    public static void BeginPlacing()
    {
        if (Placing) { Placing = false; return; }
        if (Challenge.NoWorks("Player"))
        {
            if (UIManager.I != null) UIManager.I.ShowToast("이 도전에서는 길목 건물을 지을 수 없습니다");
            return;
        }
        bool own = Segments.Exists(s => s.Occupied && s.work.CompareTag("Player"));
        if (!Affordable("Player") && !own)
        {
            if (UIManager.I != null) UIManager.I.ShowToast($"자원이 부족합니다 (철 {Price})");
            return;
        }
        if (!own && !Segments.Exists(s => CanBuild("Player", s)))
        {
            if (UIManager.I != null) UIManager.I.ShowToast("지을 수 있는 길목이 없습니다");
            return;
        }
        if (SpawnManager.I != null) SpawnManager.I.CancelDefensePlacement();
        Placing = true;
    }

    public static void CancelPlacing() => Placing = false;

    // 눌러서 고른 길목에 짓는다. keep이면 연속 배치.
    public static bool PlaceAt(Vector2 point, bool keep)
    {
        foreach (var seg in Segments)
        {
            if (Vector2.Distance(point, seg.at) > 4f) continue;
            if (seg.Occupied && seg.work.CompareTag("Player")) { Demolish(seg); Placing = false; return true; }
            if (!Order("Player", seg)) continue;
            Placing = keep && Affordable("Player");
            return true;
        }
        return false;
    }

    // 배치 상태에서 내 건물을 누르면 헐고 값의 절반을 돌려받는다.
    public static Segment Demolished; // 내가 헌 곳은 '잃었다'고 알리지 않는다

    public static void Demolish(Segment seg)
    {
        if (seg == null || !seg.Occupied) return;
        var work = seg.work;
        Demolished = seg;
        if (work.CompareTag("Player") && Versus.Relay(NetCommand.Kind.Demolish, Segments.IndexOf(seg))) return;
        int refund = work.UnderConstruction ? Price : Price / 2;
        seg.work = null;
        if (work.CompareTag("Player")) ResourceManager.I.AddResource(refund, 0);
        else EnemyResourceManager.I.AddResource(refund, 0);
        work.FinishDeath();
    }

    // 봇: 첫 거점을 잡은 뒤 여유가 있으면 적에게 가까운 길목부터 짓는다.
    public static void BotTick(string team)
    {
        if (SpawnManager.I == null || GameManager.I == null) return;
        int index = team == "Enemy" ? 1 : 0;
        float now = SpawnManager.I.MatchSeconds;
        if (now < nextBot[index] && nextBot[index] - now < 30f) return;
        nextBot[index] = now + 12f;
        // 신전은 지킬 병력이 있어야 값을 한다. 이르게 많이 지으면 병력이 비어 졌다(모의 180짝).
        bool shrine = Race(team) == UnitRace.Angelic;
        if (now < (shrine ? 300f : 150f)) return;

        int limit = PartBot.On(index) ? PartBot.Road(index) : Difficulty.Of(index) == Difficulty.Level.Easy ? 1 : shrine ? 2 : 3;
        int owned = 0, outposts = 0;
        foreach (var s in Segments) if (s.Occupied && s.work.CompareTag(team)) owned++;
        foreach (var b in BaseController.activeBases) if (b != null && b.isOutpost && b.isConstructed && b.CompareTag(team)) outposts++;
        if (owned >= limit || outposts == 0) return;
        int iron = team == "Enemy" ? (EnemyResourceManager.I != null ? EnemyResourceManager.I.currentIron : 0)
                                   : (ResourceManager.I != null ? ResourceManager.I.currentIron : 0);
        if (iron < Price + (PartBot.On(index) ? 0 : shrine ? 250 : 200)) return;

        float forward = team == "Enemy" ? -1f : 1f;
        Segment best = null;
        foreach (var s in Segments)
            if (CanBuild(team, s) && !Blocked(team, s) && (best == null || s.at.y * forward > best.at.y * forward)) best = s;
        if (best != null) Build(team, best);
    }
}
