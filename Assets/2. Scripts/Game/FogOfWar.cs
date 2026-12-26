using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 전장의 안개: 각 편은 자기 유닛과 거점 둘레만 본다.
// 편 번호는 0 = 내 편(Player), 1 = 적(Enemy). 봇도 본 것과 최근에 본 것만 안다.
public static class FogOfWar
{
    public static bool Enabled = true;

    // 거점 시야는 이웃한 거점 자리까지 거리(18)의 절반이다. 유닛 시야는 그보다 작다.
    public const float BASE_SIGHT = 9f, BUILDING_SIGHT = 6f, MEMORY = 60f;
    private const float MIN_X = -40f, MIN_Y = -60f, STEP = 0.15f;
    public const int WIDTH = 80, HEIGHT = 120; // 칸 한 변은 1

    private static readonly bool[][] seen = { new bool[WIDTH * HEIGHT], new bool[WIDTH * HEIGHT] };
    private static readonly Dictionary<UnitController, float>[] memory =
        { new Dictionary<UnitController, float>(), new Dictionary<UnitController, float>() };
    private static readonly HashSet<BaseController>[] known = { new HashSet<BaseController>(), new HashSet<BaseController>() };
    private static float last = -1f;
    public static int Version { get; private set; }

    public static Vector2 Min => new Vector2(MIN_X, MIN_Y);
    public static int Team(string tag) => tag == "Enemy" ? 1 : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode) => Reset();

    public static void Reset()
    {
        last = -1f;
        Watchtower.Reset();
        for (int t = 0; t < 2; t++)
        {
            System.Array.Clear(seen[t], 0, seen[t].Length);
            memory[t].Clear();
            known[t].Clear();
        }
    }

    public static float Sight(UnitController u) =>
        u.isFlyingUnit ? 9f : UnitKinds.IsWorker(u.unitType) ? 5f :
        u.isRangedUnit ? Mathf.Max(7f, u.attackRange + 1f) : Mathf.Max(6f, u.attackRange + 1f);

    // 그 편이 지금 이 자리를 보고 있는가
    public static bool Sees(int team, Vector3 position)
    {
        if (!Enabled) return true;
        Refresh();
        int x = Mathf.Clamp(Mathf.FloorToInt(position.x - MIN_X), 0, WIDTH - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(position.y - MIN_Y), 0, HEIGHT - 1);
        // 관전의 "두 편 합침"(FogView.BOTH)으로 물으면 어느 한 편이라도 보면 보이는 것이다.
        int cell = y * WIDTH + x;
        return team == FogView.BOTH ? seen[0][cell] || seen[1][cell] : seen[team][cell];
    }

    public static bool Sees(string tag, Vector3 position) => Sees(Team(tag), position);

    public static bool Cell(int team, int index) => seen[team][index];

    // 지금 보이거나 1분 안에 본 상대 유닛
    public static bool Remembers(int team, UnitController u)
    {
        if (!Enabled) return true;
        Refresh();
        return u != null && memory[team].TryGetValue(u, out float at) && Time.time - at <= MEMORY;
    }

    // 본진 자리는 처음부터 안다. 확장 거점은 한 번이라도 본 것만 안다.
    public static bool Knows(int team, BaseController b)
    {
        if (!Enabled) return true;
        if (b == null) return false;
        if (!b.isOutpost || Team(b.tag) == team) return true;
        Refresh();
        return known[team].Contains(b);
    }

    public static void Refresh()
    {
        if (last >= 0f && Time.time >= last && Time.time - last < STEP) return;
        if (Time.time < last) Reset();
        float passed = last >= 0f ? Time.time - last : 0f;
        last = Time.time;
        if (!Versus.Puppet && !Lab.Active) Watchtower.Tick(passed);
        Version++;
        for (int t = 0; t < 2; t++) System.Array.Clear(seen[t], 0, seen[t].Length);

        for (int i = 0; i < Watchtower.COUNT; i++)
            if (Watchtower.Owner[i] != Watchtower.NONE) Light(Watchtower.Owner[i], Watchtower.At(i), Watchtower.SIGHT * (Expedition.Event == Expedition.NIGHT && Expedition.Active ? 1.4f : 1f));
        if (Expedition.Has(Expedition.WATCH))
            for (int i = 0; i < Watchtower.COUNT; i++) Light(0, Watchtower.At(i), Watchtower.SIGHT);
        foreach (var b in BaseController.activeBases)
            if (b != null) Light(Team(b.tag), b.transform.position, (b.isConstructed || !b.isOutpost ? BASE_SIGHT : BUILDING_SIGHT) * Expedition.SightScale(b.tag));
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead) Light(Team(u.tag), u.transform.position, Sight(u) * Expedition.SightScale(u.tag));

        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.isStealthed) continue;
            int other = 1 - Team(u.tag);
            if (Sees(other, u.transform.position)) memory[other][u] = Time.time;
        }
        foreach (var b in BaseController.activeBases)
            if (b != null && Sees(1 - Team(b.tag), b.transform.position)) known[1 - Team(b.tag)].Add(b);
    }

    private static void Light(int team, Vector3 at, float radius)
    {
        var cells = seen[team];
        float cx = at.x - MIN_X - 0.5f, cy = at.y - MIN_Y - 0.5f;
        int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius)), y1 = Mathf.Min(HEIGHT - 1, Mathf.FloorToInt(cy + radius) + 1);
        for (int y = y0; y <= y1; y++)
        {
            float dy = y - cy, span = radius * radius - dy * dy;
            if (span < 0f) continue;
            float half = Mathf.Sqrt(span) + 0.5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - half) + 1), x1 = Mathf.Min(WIDTH - 1, Mathf.FloorToInt(cx + half));
            for (int x = x0; x <= x1; x++) cells[y * WIDTH + x] = true;
        }
    }
}
