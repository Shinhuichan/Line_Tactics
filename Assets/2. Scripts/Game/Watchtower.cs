using UnityEngine;

// 감시탑: 위아래 중앙 거점을 잇는 연결 길 한가운데에 처음부터 서 있는 중립 지점.
// 병력이 머물거나 지나가면 차지하고 둘레 18칸을 본다. 짓는 비용과 공격은 없다.
public static class Watchtower
{
    public const float SIGHT = 18f, RADIUS = 3f, CAPTURE = 5f; // CAPTURE = 병사 한 명이 머무는 초
    private const int MAX_HELPERS = 5;
    public const int COUNT = 1, NONE = -1;

    public static readonly int[] Owner = { NONE };
    private static readonly int[] claimant = { NONE };
    private static readonly float[] progress = new float[COUNT];

    public static Vector3 At(int index) => Vector3.zero;

    // 0~1. 차지하는 중이 아니면 0
    public static float Progress(int index) => progress[index] / CAPTURE;
    public static int Claimant(int index) => claimant[index];

    public static void Reset()
    {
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
            Owner[i] = side;
            progress[i] = 0f;
        }
    }
}
