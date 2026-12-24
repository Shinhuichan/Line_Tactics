using UnityEngine;

// 감시탑: 갈래마다 하나씩 있는 중립 지점. 병력이 머물거나 지나가면 차지하고 둘레 12칸을 본다.
// 짓는 비용과 공격은 없다. 두 탑은 본진에서 보면 서로 대칭이라 양쪽이 하나씩 가깝다.
public static class Watchtower
{
    public const float SIGHT = 12f, RADIUS = 3f, CAPTURE = 5f; // CAPTURE = 병사 한 명이 머무는 초
    private const int MAX_HELPERS = 5;
    public const int COUNT = 2, NONE = -1;

    public static readonly int[] Owner = { NONE, NONE };
    private static readonly int[] claimant = { NONE, NONE };
    private static readonly float[] progress = new float[COUNT];

    public static Vector3 At(int index)
    {
        int side = index == 0 ? -1 : 1;
        float y = index == 0 ? -9f : 9f;
        return new Vector3(RoadPath.X(side, y) - side * 1.5f, y, 0f);
    }

    // 0~1. 차지하는 중이 아니면 0
    public static float Progress(int index) => progress[index] / CAPTURE;
    public static int Claimant(int index) => claimant[index];

    public static void Reset()
    {
        for (int i = 0; i < COUNT; i++) { Owner[i] = claimant[i] = NONE; progress[i] = 0f; }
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
