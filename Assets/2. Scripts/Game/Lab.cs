using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// 유닛 실험실: 거점 지점 두 곳과 그 사이 길 하나뿐인 맵에서, 플레이어가 짠 두 편이 전멸할 때까지 싸운다.
// 편성과 규칙은 여기, 화면은 LabUI가 맡는다. 결과는 전적과 업적에 넣지 않는다.
public static class Lab
{
    public const float HALF = 14f;        // 두 거점 지점의 가운데(y = ∓HALF)
    public const float PLACE = 6f;        // 유닛을 놓는 원의 반지름
    private const float SPOT = 8f, EDGE = 2.7f;
    public const int LIMIT = 100;         // 한 편의 최대 인원
    public const float STALL = 30f;       // 이만큼(게임 시간) 아무도 다치지 않으면 무승부
    public const int SLOTS = 5;

    // 놓은 유닛. 자리는 원 안에서 -1~1, x는 화면 오른쪽, y는 화면 위.
    public struct Place { public UnitType type; public float x, y; }

    public class Army
    {
        public readonly List<Place> units = new List<Place>();
        public readonly HashSet<string> research = new HashSet<string>();
        public void Clear() { units.Clear(); research.Clear(); }
    }

    public static readonly Army[] Armies = { new Army(), new Army() }; // 0 왼쪽(파랑), 1 오른쪽(빨강)

    public class Row { public UnitType type; public int placed, left, kills; public float damage; }

    public class Result
    {
        public int winner = -1; // -1 무승부
        public float seconds;
        public readonly int[] left = new int[2], iron = new int[2], oil = new int[2];
        public readonly List<Row>[] rows = { new List<Row>(), new List<Row>() };
        public readonly List<Vector3> power = new List<Vector3>(); // (초, 파랑 남은 값, 빨강 남은 값)
    }

    public static bool Active { get; private set; }  // 지금 장면이 실험실인가(다시 보기 포함)
    public static Result Last { get; private set; }
    public static UnitController Actor;               // 지금 자기 차례를 계산하는 유닛(피해 기록용)

    private static bool pending, built;
    private static readonly Dictionary<int, Row> tally = new Dictionary<int, Row>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Active = pending = built = false;
        Last = null;
        Actor = null;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Active) FogOfWar.Enabled = true;
        Active = built = false;
        Actor = null;
        SceneManager.MoveGameObjectToScene(new GameObject("[Lab]", typeof(LabRunner)), scene);
    }

    // ───────── 시작 ─────────
    public static bool Ready => Armies[0].units.Count > 0 && Armies[1].units.Count > 0;

    // 편성 화면이나 결과 창에서: 지금 편성으로 싸운다.
    public static void Fight()
    {
        if (!Ready || GameManager.I == null) return;
        PlayerPrefs.SetString("lt.lab.last", Encode());
        PlayerPrefs.Save();
        Last = null;
        pending = true;
        Replay.Quit();
        LobbyUI.Go(LobbyUI.Screens.Home);
        if (GameManager.I.isGameStarted) GameManager.I.RestartGame();
    }

    // 편성 화면으로 돌아간다.
    public static void Compose()
    {
        pending = false;
        Replay.Quit();
        LobbyUI.Go(LobbyUI.Screens.Lab);
        if (GameManager.I != null && GameManager.I.isGameStarted) GameManager.I.RestartGame();
    }

    // 다시 보기가 실험실 판을 틀 때: 기록을 그리기 전에 맵부터 바꾼다.
    public static void Watch()
    {
        Active = built = true;
        if (!Ready) LoadLast();
        BuildMap();
    }

    // 맵과 병력을 놓기 전의 모습은 다시 보기에 담지 않는다.
    public static bool Waiting => Active && !built;

    public static void Tick()
    {
        var game = GameManager.I;
        if (game == null || SpawnManager.I == null || PoolManager.I == null) return;
        if (pending && !game.isGameStarted)
        {
            if (LaneMap.Team) { LaneMap.Team = false; game.RestartGame(); return; }
            pending = false;
            Arena.Enabled = Arena.Running = false;
            Challenge.Current = Practice.Current = -1;
            Modes.Current = Modes.Kind.None;
            Angelic.Install();
            Active = true;
            built = false;
            game.StartVersus(RaceOf(0), RaceOf(1));
            return;
        }
        if (!Active || !game.isGameStarted || game.IsGameOver) return;
        if (!built)
        {
            built = true;
            BuildMap();
            if (!Replay.Playing) Deploy();
            return;
        }
        if (!Replay.Playing) Judge();
    }

    // 그 편에 가장 많은 종족(건물 색 같은 겉모습에만 쓴다)
    private static UnitRace RaceOf(int side)
    {
        var count = new int[3];
        foreach (var p in Armies[side].units)
        {
            var data = DataOf(p.type);
            if (data != null) count[(int)data.race]++;
        }
        int best = 0;
        for (int i = 1; i < 3; i++)
            if (count[i] > count[best]) best = i;
        return (UnitRace)best;
    }

    public static UnitData DataOf(UnitType type) => SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(type) : null;
    public static string Tag(int side) => side == 0 ? "Player" : "Enemy";

    // 지점을 가운데에 두고 화면 기준 자리(-1~1)를 월드 좌표로. 화면 오른쪽이 +y, 위가 -x.
    public static Vector3 World(int side, float x, float y) =>
        new Vector3(-y * PLACE, (side == 0 ? -HALF : HALF) + x * PLACE, 0f);

    // ───────── 맵 ─────────
    // 본진, 자원, 다른 거점 자리와 감시탑을 치우고 지점 두 곳과 길 하나만 남긴다.
    private static void BuildMap()
    {
        foreach (var b in BaseController.activeBases.ToArray())
        {
            if (b == null) continue;
            BaseController.activeBases.Remove(b);
            b.gameObject.SetActive(false);
        }
        foreach (var node in UnityEngine.Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None)) node.gameObject.SetActive(false);
        var spots = UnityEngine.Object.FindObjectsByType<ConstructionSpot>(FindObjectsSortMode.None);
        for (int i = 0; i < spots.Length; i++)
        {
            if (i < 2) spots[i].transform.position = new Vector3(0f, i == 0 ? -HALF : HALF, spots[i].transform.position.z);
            else spots[i].gameObject.SetActive(false);
        }
        var tower = GameObject.Find("[Watchtowers]");
        if (tower != null) tower.SetActive(false);
        LayRoad();
        foreach (var bot in UnityEngine.Object.FindObjectsByType<EnemyBot>(FindObjectsSortMode.None)) bot.enabled = false;
        foreach (var bot in UnityEngine.Object.FindObjectsByType<PlayerBot>(FindObjectsSortMode.None)) bot.enabled = false;
        FogOfWar.Enabled = false;
        ClearWorkers();
    }

    private static void LayRoad()
    {
        var ground = GameObject.Find("[LineTacticsGround]");
        if (ground == null) return;
        SpriteRenderer source = null;
        foreach (var r in ground.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!r.name.StartsWith("road")) continue;
            if (source == null) source = r;
            r.enabled = false;
        }
        if (source == null) return;
        var road = UnityEngine.Object.Instantiate(source.gameObject, ground.transform).GetComponent<SpriteRenderer>();
        road.enabled = true;
        road.transform.position = new Vector3(0f, 0f, source.transform.position.z - 0.001f);
        road.transform.rotation = Quaternion.identity;
        road.transform.localScale = new Vector3(0.55f, 1f, 1f);
        road.size = new Vector2(road.size.x, 2f * HALF + 6f);
    }

    private static void ClearWorkers()
    {
        foreach (var u in UnitController.activeUnits.ToArray())
        {
            if (u == null) continue;
            if (u.GetComponent<WorkerAbility>() is { } worker) worker.OnDie();
            u.isDead = true;
            PoolManager.I.Return(u.unitType, u.gameObject);
        }
    }

    // 길과 두 지점 원 밖은 풀밭이다. 지상 유닛은 그 안에서만 움직인다.
    public static Vector3 Clamp(Vector3 p)
    {
        if (Mathf.Abs(p.x) <= EDGE && Mathf.Abs(p.y) <= HALF) return p;
        var center = new Vector2(0f, p.y < 0f ? -HALF : HALF);
        Vector2 off = (Vector2)p - center;
        if (off.magnitude <= SPOT) return p;
        Vector2 onSpot = center + off.normalized * SPOT;
        var onRoad = new Vector2(Mathf.Clamp(p.x, -EDGE, EDGE), Mathf.Clamp(p.y, -HALF, HALF));
        Vector2 best = ((Vector2)p - onSpot).sqrMagnitude < ((Vector2)p - onRoad).sqrMagnitude ? onSpot : onRoad;
        return new Vector3(best.x, best.y, p.z);
    }

    // ───────── 진형 ─────────
    public const float FORM = 1.5f; // 시작할 때 진형을 보여 주는 시간(게임 초)
    public static bool Holding => Active && SpawnManager.I != null && SpawnManager.I.MatchSeconds < FORM;

    // 앞에서부터: 0 방패, 1 근접·돌격, 2 원거리, 3 비행, 4 치유·지원·공성
    public static int Rank(UnitType type)
    {
        switch (type)
        {
            case UnitType.Healer: case UnitType.FlagBearer: case UnitType.Trumpeter: case UnitType.Choir:
            case UnitType.Necromancer: case UnitType.Ballista:
                return 4;
        }
        var data = DataOf(type);
        if (data != null && data.isFlyingUnit) return 3;
        switch (type)
        {
            case UnitType.Shielder: case UnitType.Warden: case UnitType.Bulwark: case UnitType.Guardian:
            case UnitType.Gluttony: case UnitType.Giant: case UnitType.Corpse: case UnitType.Skeleton:
                return 0;
        }
        return data != null && data.isRangedUnit ? 2 : 1;
    }

    public static int Order(UnitType a, UnitType b)
    {
        int rank = Rank(a).CompareTo(Rank(b));
        return rank != 0 ? rank : a.CompareTo(b);
    }

    // 놓은 순서와 상관없이, 상대를 마주 보고 앞줄부터 가지런히 세운다.
    private static void Arrange(int side)
    {
        const int WIDE = 9;          // 옆으로 서는 인원
        const float GAP = 1.1f, BETWEEN = 0.4f, DEEP = 10.5f;
        var units = Armies[side].units;
        units.Sort((a, b) => Order(a.type, b.type));
        var column = new int[units.Count];
        var lateral = new float[units.Count];
        var rank = new int[units.Count];
        int columns = 0, ranks = 0;
        for (int start = 0, end; start < units.Count; start = end)
        {
            int group = Rank(units[start].type);
            for (end = start + 1; end < units.Count && Rank(units[end].type) == group; end++) { }
            for (int i = start; i < end; i++)
            {
                int inColumn = Mathf.Min(WIDE, end - start - (i - start) / WIDE * WIDE);
                column[i] = columns + (i - start) / WIDE;
                lateral[i] = ((inColumn - 1) * 0.5f - (i - start) % WIDE) * GAP;
                rank[i] = ranks;
            }
            columns += (end - start + WIDE - 1) / WIDE;
            ranks++;
        }
        float total = Mathf.Max(0, columns - 1) * GAP + Mathf.Max(0, ranks - 1) * BETWEEN;
        float squeeze = total > DEEP ? DEEP / total : 1f;
        float forward = side == 0 ? 1f : -1f;
        for (int i = 0; i < units.Count; i++)
        {
            float depth = (column[i] * GAP + rank[i] * BETWEEN) * squeeze;
            var p = units[i];
            p.x = forward * (total * squeeze * 0.5f - depth) / PLACE;
            p.y = lateral[i] / PLACE;
            units[i] = p;
        }
    }

    // ───────── 배치와 판정 ─────────
    private static float quiet, lastDamage, sampled;
    private static readonly List<Vector3> power = new List<Vector3>();

    // 시각별로 남은 병력의 값(철+기름)을 적어 결과 그래프를 그린다.
    private static void Sample()
    {
        var value = new float[2];
        foreach (var u in UnitController.activeUnits)
        {
            if (!Alive(u) || UnitKinds.IsDrone(u.unitType)) continue;
            var data = DataOf(u.unitType);
            if (data != null) value[u.CompareTag("Enemy") ? 1 : 0] += data.ironCost + data.oilCost;
        }
        sampled = SpawnManager.I.MatchSeconds;
        power.Add(new Vector3(sampled, value[0], value[1]));
    }

    private static void Deploy()
    {
        tally.Clear();
        power.Clear();
        quiet = 0f;
        lastDamage = -1f;
        for (int side = 0; side < 2; side++)
        {
            var upgrades = UpgradeManager.I;
            if (upgrades != null && upgrades.allUpgrades != null)
                foreach (var u in upgrades.allUpgrades)
                    if (u != null && Armies[side].research.Contains(u.id)) upgrades.Grant(u, Tag(side));
            Arrange(side);
            foreach (var p in Armies[side].units)
            {
                var data = DataOf(p.type);
                var go = data != null ? PoolManager.I.Get(data.type) : null;
                if (go == null) continue;
                go.transform.position = World(side, p.x, p.y);
                var unit = go.GetComponent<UnitController>();
                unit.Initialize(data, Tag(side));
                unit.RecalculateStats();
                unit.currentHP = unit.maxHP;
                RowOf(side, p.type).placed++;
            }
        }
    }

    private static Row RowOf(int side, UnitType type)
    {
        int key = (int)type * 2 + side;
        if (!tally.TryGetValue(key, out var row)) tally[key] = row = new Row { type = type };
        return row;
    }

    // UnitController.TakeDamage에서. 지속 피해처럼 때린 쪽을 알 수 없는 것은 세지 않는다.
    public static void Hit(UnitController victim, float amount, bool killed)
    {
        if (victim != null) Count(Actor, victim.tag, amount, killed);
    }

    // 본진과 거점을 친 피해. 처치 수에는 넣지 않는다.
    public static void Hit(BaseController building, float amount)
    {
        if (building != null) Count(Actor, building.tag, amount, false);
    }

    private static void Count(UnitController by, string victimTag, float amount, bool killed)
    {
        if (by != null) Hit(by.tag, by.unitType, victimTag, amount, killed);
    }

    // 때린 유닛이 먼저 사라져도 셀 수 있게 편과 종류만 받는다.
    public static void Hit(string byTag, UnitType byType, string victimTag, float amount, bool killed)
    {
        if (byTag == victimTag) return;
        var row = RowOf(byTag == "Enemy" ? 1 : 0, byType);
        row.damage += Mathf.Max(0f, amount);
        if (killed) row.kills++;
    }

    private static bool Alive(UnitController u) => u != null && !u.isDead && !u.isDecoy && u.gameObject.activeInHierarchy;

    private static void Judge()
    {
        var left = new int[2];
        foreach (var u in UnitController.activeUnits)
            if (Alive(u) && !UnitKinds.IsDrone(u.unitType)) left[u.CompareTag("Enemy") ? 1 : 0]++;
        if (power.Count == 0 || SpawnManager.I.MatchSeconds - sampled >= 0.5f) Sample();
        float damage = MatchStats.Sides[0].damage + MatchStats.Sides[1].damage;
        quiet = damage > lastDamage ? 0f : quiet + Time.deltaTime;
        lastDamage = damage;
        if (left[0] > 0 && left[1] > 0 && quiet < STALL) return;

        var result = new Result
        {
            winner = left[0] > 0 && left[1] == 0 ? 0 : left[1] > 0 && left[0] == 0 ? 1 : -1,
            seconds = SpawnManager.I.MatchSeconds
        };
        foreach (var u in UnitController.activeUnits)
        {
            if (!Alive(u) || UnitKinds.IsDrone(u.unitType)) continue;
            int side = u.CompareTag("Enemy") ? 1 : 0;
            RowOf(side, u.unitType).left++;
            result.left[side]++;
            var data = DataOf(u.unitType);
            if (data != null) { result.iron[side] += data.ironCost; result.oil[side] += data.oilCost; }
        }
        Sample();
        result.power.AddRange(power);
        foreach (var pair in tally) result.rows[pair.Key % 2].Add(pair.Value);
        for (int side = 0; side < 2; side++) result.rows[side].Sort((a, b) => b.damage.CompareTo(a.damage));
        Last = result;
        GameManager.I.OnGameEnd(result.winner == 0);
    }

    // ───────── 편성 저장과 파일 ─────────
    public static int Cost(int side, bool oil)
    {
        int sum = 0;
        foreach (var p in Armies[side].units)
        {
            var data = DataOf(p.type);
            if (data != null) sum += oil ? data.oilCost : data.ironCost;
        }
        return sum;
    }

    private static string Num(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public static string Encode()
    {
        var text = new StringBuilder("LAB1");
        foreach (var army in Armies)
        {
            text.Append('|');
            foreach (var p in army.units) text.Append((int)p.type).Append(',').Append(Num(p.x)).Append(',').Append(Num(p.y)).Append(';');
            text.Append('|').Append(string.Join(";", army.research));
        }
        return text.ToString();
    }

    public static bool Decode(string code)
    {
        var part = (code ?? "").Trim().Split('|');
        if (part.Length != 5 || part[0] != "LAB1") return false;
        for (int side = 0; side < 2; side++)
        {
            var army = Armies[side];
            army.Clear();
            foreach (var one in part[1 + side * 2].Split(';'))
            {
                var f = one.Split(',');
                if (f.Length != 3 || army.units.Count >= LIMIT || !int.TryParse(f[0], out int type) || !Enum.IsDefined(typeof(UnitType), type)) continue;
                if (!float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                    !float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) continue;
                army.units.Add(new Place { type = (UnitType)type, x = Mathf.Clamp(x, -1f, 1f), y = Mathf.Clamp(y, -1f, 1f) });
            }
            foreach (var id in part[2 + side * 2].Split(';'))
                if (id.Length > 0) army.research.Add(id);
        }
        return true;
    }

    public static void Save(int slot) { PlayerPrefs.SetString("lt.lab.slot" + slot, Encode()); PlayerPrefs.Save(); }
    public static bool Saved(int slot) => PlayerPrefs.GetString("lt.lab.slot" + slot, "").Length > 0;
    public static bool Load(int slot) => Decode(PlayerPrefs.GetString("lt.lab.slot" + slot, ""));
    public static bool LoadLast() => Decode(PlayerPrefs.GetString("lt.lab.last", ""));

    public static string Folder => Path.Combine(Application.persistentDataPath, "lab");

    // 편성, 연구, 결과, 유닛별 기록을 글 파일로. 마지막의 SETUP 줄로 같은 편성을 다시 불러온다.
    public static string Export()
    {
        var text = new StringBuilder("LINE TACTICS 유닛 실험실\n");
        var r = Last;
        if (r != null)
            text.Append(r.winner < 0 ? "무승부" : Sides.Color(r.winner) + " 승리").Append($"  ·  {(int)r.seconds / 60:00}:{(int)r.seconds % 60:00}\n");
        for (int side = 0; side < 2; side++)
        {
            text.Append($"\n[{Sides.Color(side)}] {Armies[side].units.Count}명, 철 {Cost(side, false)}, 기름 {Cost(side, true)}\n");
            var upgrades = UpgradeManager.I;
            if (upgrades != null && upgrades.allUpgrades != null)
                foreach (var u in upgrades.allUpgrades)
                    if (u != null && Armies[side].research.Contains(u.id)) text.Append("연구: ").Append(u.upgradeName).Append('\n');
            if (r == null) continue;
            text.Append($"남은 유닛 {r.left[side]}명 (철 {r.iron[side]}, 기름 {r.oil[side]})\n");
            foreach (var row in r.rows[side])
                text.Append($"  {DataOf(row.type)?.unitName ?? row.type.ToString()}: 배치 {row.placed}, 생존 {row.left}, 준 피해 {Mathf.RoundToInt(row.damage)}, 처치 {row.kills}\n");
        }
        text.Append("\nSETUP ").Append(Encode()).Append('\n');
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, $"lab_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(path, text.ToString(), Encoding.UTF8);
            return path;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("내보내지 못했습니다: " + e.Message); return null; }
    }

    // 가장 최근에 내보낸 파일의 편성을 불러온다.
    public static bool Import()
    {
        try
        {
            if (!Directory.Exists(Folder)) return false;
            var files = Directory.GetFiles(Folder, "lab_*.txt");
            if (files.Length == 0) return false;
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var line in File.ReadAllLines(files[files.Length - 1], Encoding.UTF8))
                if (line.StartsWith("SETUP ")) return Decode(line.Substring(6));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("불러오지 못했습니다: " + e.Message); }
        return false;
    }
}

// 조용하면 빨리, 교전이 크면 느리게. 실험실 대전과 다시 보기가 쓴다.
public class AutoPace
{
    private float calm, quiet, look;
    private float pace = 2f;

    public float Next(float passed)
    {
        look += passed;
        if (look < 0.25f) return pace;
        float step = Mathf.Min(look, 0.5f);
        look = 0f;
        int fight = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.RecentlyHit) fight++;
        quiet = fight == 0 ? quiet + step : 0f;
        float target = fight >= 12 ? 1f : fight > 0 ? 2f : quiet >= 8f ? 8f : quiet >= 3f ? 4f : 2f;
        if (target <= pace) { pace = target; calm = 0f; }
        else if ((calm += step) >= 1f) { pace = Mathf.Min(target, pace * 2f); calm = 0f; }
        return pace;
    }
}

// 장면마다 하나. 다시 보기(-490)보다 먼저 돌아 첫 모습을 담기 전에 맵과 병력을 놓는다.
[DefaultExecutionOrder(-495)]
public class LabRunner : MonoBehaviour
{
    private static readonly float[] Speeds = { 1f, 2f, 4f, 8f };
    public static bool AutoCamera = true, AutoSpeed;
    private readonly AutoPace pace = new AutoPace();
    private Camera view;
    private VerticalScrollCamera scroller;
    private float driven;

    private void Start() => gameObject.AddComponent<LabActorEnd>();

    private void Update()
    {
        Lab.Tick();
        var game = GameManager.I;
        LabResult.Tick(transform);
        if (!Lab.Active || Replay.Playing || game == null || !game.isGameStarted || game.IsGameOver) return;
        if (!AutoSpeed || Time.timeScale == 0f) { driven = 0f; return; }
        if (driven > 0f && !Mathf.Approximately(Time.timeScale, driven)) { AutoSpeed = false; driven = 0f; return; } // 단축키로 바꿈
        Time.timeScale = driven = pace.Next(Time.unscaledDeltaTime);
    }

    // 손으로 배속을 고르면 자동 배속을 끈다.
    public static void SetSpeed(int index)
    {
        AutoSpeed = false;
        Time.timeScale = Speeds[Mathf.Clamp(index, 0, Speeds.Length - 1)];
    }

    // 자동 카메라: 남은 유닛이 모두 보이게 따라간다.
    private void LateUpdate()
    {
        var game = GameManager.I;
        if (!Lab.Active || game == null || !game.isGameStarted) return;
        if (view == null)
        {
            view = Camera.main;
            if (view == null) return;
            scroller = view.GetComponent<VerticalScrollCamera>();
        }
        if (scroller != null) scroller.enabled = !AutoCamera;
        if (!AutoCamera) return;
        float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
        bool any = false;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead) continue;
            Vector3 p = u.transform.position;
            if (!any) { minX = maxX = p.x; minY = maxY = p.y; any = true; continue; }
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
        }
        if (!any) return;
        // 가로 화면이라 화면 세로는 월드 x, 가로는 월드 y. 위아래의 단추 자리만큼 여유를 둔다.
        float size = Mathf.Clamp(Mathf.Max((maxX - minX) * 0.5f + 5f, ((maxY - minY) * 0.5f + 5f) / view.aspect), 9f, 22f);
        float ease = 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime);
        var at = view.transform.position;
        view.transform.position = Vector3.Lerp(at, new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, at.z), ease);
        view.orthographicSize = Mathf.Lerp(view.orthographicSize, size, ease);
    }
}

// 모든 유닛의 차례가 끝나면 '때린 쪽' 표시를 지운다.
[DefaultExecutionOrder(1000)]
public class LabActorEnd : MonoBehaviour
{
    private void Update() => Lab.Actor = null;
}
