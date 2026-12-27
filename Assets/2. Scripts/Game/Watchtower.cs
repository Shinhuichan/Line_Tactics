using UnityEngine;

// 감시탑: 위아래 중앙 거점을 잇는 연결 길 한가운데에 처음부터 서 있는 중립 지점.
// 병력이 머물거나 지나가면 차지하고 둘레 18칸을 본다. 짓는 비용과 공격은 없다.
public static class Watchtower
{
    public const float SIGHT = 27f, RADIUS = 3f, CAPTURE = 5f; // CAPTURE = 병사 한 명이 머무는 초
    private const int MAX_HELPERS = 5;
    public const int COUNT = 1, NONE = -1;

    public static readonly int[] Owner = { NONE };
    private static readonly int[] claimant = { NONE };
    private static readonly float[] progress = new float[COUNT];

    public static Vector3 At(int index) => Vector3.zero;

    // 0~1. 차지하는 중이 아니면 0
    public static float Progress(int index) => progress[index] / CAPTURE;
    public static int Claimant(int index) => claimant[index];

    // 보급: 탑을 쥐고 SUPPLY_EVERY초를 지킬 때마다 받는다. 편마다 처음이 가장 크고 점점 줄며, 다시 차지해도 처음으로 돌아가지 않는다.
    // 첫 보급은 다 지은 거점 하나가 60초에 버는 양의 절반쯤이다.
    public const float SUPPLY_EVERY = 60f;
    private static readonly (int iron, int oil)[] SUPPLY = { (200, 40), (140, 28), (100, 20), (60, 12) };
    private static readonly float[] held = new float[2];
    public static readonly int[] Supplied = new int[2]; // 편마다 받은 횟수
    public static int FirstOwner { get; private set; } = NONE; // 처음 차지한 편(모의 측정용)
    public static float SupplyIn(int side) => Mathf.Max(0f, SUPPLY_EVERY - held[side]);

    private static void Supply(int side)
    {
        var now = SUPPLY[Mathf.Min(Supplied[side], SUPPLY.Length - 1)];
        Supplied[side]++;
        var next = SUPPLY[Mathf.Min(Supplied[side], SUPPLY.Length - 1)];
        string team = side == 0 ? "Player" : "Enemy";
        int iron = now.iron, oil = now.oil;
        var mate = TeamMate.Of(team); // 팀전은 둘이 나눠 받고, 탈락한 쪽의 몫은 남은 쪽이 받는다.
        if (mate != null && !TeamOut.Mate(team))
        {
            int half = TeamOut.Main(team) ? iron : iron / 2, halfOil = TeamOut.Main(team) ? oil : oil / 2;
            mate.Deposit(half, halfOil);
            iron -= half;
            oil -= halfOil;
        }
        if (side == 0) { if (ResourceManager.I != null) ResourceManager.I.AddResource(iron, oil); }
        else if (EnemyResourceManager.I != null) EnemyResourceManager.I.AddResource(iron, oil);
        if (!Spectator.Active) Versus.Toast(team, $"감시탑 보급: 철 {now.iron}, 기름 {now.oil} (다음 철 {next.iron}, 기름 {next.oil})");
    }

    public static void Reset()
    {
        for (int i = 0; i < 2; i++) { held[i] = 0f; Supplied[i] = 0; }
        FirstOwner = NONE;
        for (int i = 0; i < COUNT; i++) { Owner[i] = claimant[i] = NONE; progress[i] = 0f; }
    }

    // 상대 PC와 관전 화면: 호스트가 센 것을 그대로 보여 준다.
    public static void Mirror(int owner, int claiming, float share)
    {
        Owner[0] = owner < 0 ? NONE : owner;
        claimant[0] = claiming < 0 ? NONE : claiming;
        progress[0] = share * CAPTURE;
    }

    public static void Tick(float passed)
    {
        for (int i = 0; i < COUNT; i++)
        {
            Vector3 at = At(i);
            int holder = Owner[i];
            if (holder != NONE && (held[holder] += passed) >= SUPPLY_EVERY) { held[holder] -= SUPPLY_EVERY; Supply(holder); }
            int mine = 0, theirs = 0;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || u.isDecoy || u.IsStaticUnit || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWorker(u.unitType)) continue;
                if (((Vector2)(u.transform.position - at)).sqrMagnitude > RADIUS * RADIUS) continue;
                // "나를 지켜라!"는 길이 탑 자리를 지나므로, 중앙 거점이 없으면 지나가도 차지하지 못한다.
                if (Protect.Active && !u.CompareTag("Enemy") && !RoadPath.CrossOpen("Player")) continue;
                if (u.CompareTag("Enemy")) theirs++; else mine++;
            }
            if (mine > 0 && theirs > 0) continue; // 다투는 동안은 그대로
            int side = mine > 0 ? 0 : theirs > 0 ? 1 : NONE;
            if (side == NONE || side == Owner[i])
            {
                progress[i] = Mathf.Max(0f, progress[i] - passed);
                continue;
            }
            if (claimant[i] != side) { claimant[i] = side; progress[i] = 0f; }
            progress[i] += passed * Mathf.Min(MAX_HELPERS, mine + theirs);
            if (progress[i] < CAPTURE) continue;
            if (Owner[i] != NONE) held[Owner[i]] = 0f; // 빼앗기면 모으던 시간은 사라진다(받은 횟수는 남는다)
            held[side] = 0f;
            if (FirstOwner == NONE) FirstOwner = side;
            Owner[i] = side;
            progress[i] = 0f;
        }
    }
}
