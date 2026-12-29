using UnityEngine;

// "나를 지켜라!"의 길: 지금 맵의 두 갈래와 연결 길에 병력이 걸어 들어오는 길과 적 길목을 더한 그물.
// 좌표는 월드 기준이다(화면에서는 +y가 오른쪽, -x가 위).
public static class ProtectMap
{
    public const int GATE = 0, A = 1, B = 2, C = 3, D = 4, E = 5, F = 6, TOWER = 7, FRONT = 8,
                     J4 = 9, J5 = 10, G1 = 11, G3 = 12, G4 = 13, G5 = 14, ENTRY = 15;

    private static readonly float X = LaneMap.LANE_X, Y = LaneMap.BEND, END = LaneMap.SOLO_END;
    private const float SIDE = LaneMap.LANE_X + 9f, MID = -10f * (LaneMap.BEND / 21f), EDGE = 2.7f;

    public static readonly Vector2[] Nodes =
    {
        new Vector2(0f, -END), new Vector2(-X, -Y), new Vector2(X, -Y), new Vector2(-X, 0f), new Vector2(X, 0f),
        new Vector2(-X, Y), new Vector2(X, Y), new Vector2(0f, 0f), new Vector2(0f, END),
        new Vector2(-X, MID), new Vector2(X, MID), new Vector2(-SIDE, Y), new Vector2(SIDE, Y), new Vector2(-SIDE, -Y), new Vector2(SIDE, -Y), new Vector2(0f, -END - 12f),
    };

    private static readonly int[,] Edges =
    {
        { GATE, A }, { A, J4 }, { J4, C }, { C, E }, { E, FRONT },
        { ENTRY, GATE }, { GATE, B }, { B, J5 }, { J5, D }, { D, F }, { F, FRONT },
        { C, TOWER }, { TOWER, D },
        { E, G1 }, { F, G3 }, { A, G4 }, { B, G5 },
    };

    // 지금 맵에는 없어서 새로 깔아야 하는 길
    public static readonly int[,] NewRoads = { { ENTRY, GATE }, { E, G1 }, { F, G3 }, { A, G4 }, { B, G5 } };

    // 적이 나오는 길목: ① ② ③ ④ ⑤
    public static readonly int[] Gates = { G1, FRONT, G3, G4, G5 };
    public static readonly float[] GateOpens = { 0f, 0f, 300f, 900f, 900f };

    public static string SpotName(int node) =>
        node == GATE ? "시작 거점" : node == TOWER ? "감시탑" : node >= A && node <= F ? "거점 " + "ABCDEF"[node - A] : "길";

    private static float Radius(int node) => node == GATE || node == FRONT ? 8f : node >= A && node <= F ? 7f : node >= G1 ? 4f : node == TOWER ? 4f : 0f;

    private static float[,] far;
    private static int[,] hop;

    private static void Build()
    {
        if (far != null) return;
        int n = Nodes.Length;
        far = new float[n, n];
        hop = new int[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) { far[i, j] = i == j ? 0f : 100000f; hop[i, j] = j; }
        for (int e = 0; e < Edges.GetLength(0); e++)
        {
            int a = Edges[e, 0], b = Edges[e, 1];
            far[a, b] = far[b, a] = Vector2.Distance(Nodes[a], Nodes[b]);
        }
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (far[i, k] + far[k, j] < far[i, j]) { far[i, j] = far[i, k] + far[k, j]; hop[i, j] = hop[i, k]; }
    }

    private static int Nearest(Vector2 at, out Vector2 on)
    {
        int best = 0;
        float near = float.MaxValue;
        on = at;
        for (int e = 0; e < Edges.GetLength(0); e++)
        {
            Vector2 a = Nodes[Edges[e, 0]], d = Nodes[Edges[e, 1]] - a;
            float t = Mathf.Clamp01(((at.x - a.x) * d.x + (at.y - a.y) * d.y) / (d.x * d.x + d.y * d.y));
            Vector2 p = a + d * t;
            float dist = (p - at).sqrMagnitude;
            if (dist < near) { near = dist; best = e; on = p; }
        }
        return best;
    }

    // 길 밖의 지점은 가장 가까운 길 위(또는 거점 원 안)로 당긴다.
    public static Vector3 Clamp(Vector3 p)
    {
        Vector2 at = p;
        for (int i = 0; i < Nodes.Length; i++)
            if ((at - Nodes[i]).sqrMagnitude <= Radius(i) * Radius(i)) return p;
        Nearest(at, out var on);
        Vector2 off = at - on;
        if (off.sqrMagnitude <= EDGE * EDGE) return p;
        Vector2 best = on + off.normalized * EDGE;
        return new Vector3(best.x, best.y, p.z);
    }

    // from에서 to로 갈 때 지금 향해야 할 지점
    public static Vector3 Next(Vector3 from, Vector3 to)
    {
        if ((to - from).sqrMagnitude <= 49f) return to;
        Build();
        int e1 = Nearest(from, out var p), e2 = Nearest(to, out var q);
        Vector2 way = q;
        if (e1 != e2)
        {
            int x = 0, y = 0;
            float best = float.MaxValue;
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    int a = Edges[e1, i], b = Edges[e2, j];
                    float length = Vector2.Distance(p, Nodes[a]) + far[a, b] + Vector2.Distance(q, Nodes[b]);
                    if (length < best) { best = length; x = a; y = b; }
                }
            way = Nodes[x];
            if (((Vector2)from - way).sqrMagnitude < 6f) way = x == y ? q : Nodes[hop[x, y]];
        }
        Vector2 step = way - (Vector2)from;
        if (step.sqrMagnitude > 16f) step = step.normalized * 4f;
        return new Vector3(from.x + step.x, from.y + step.y, from.z);
    }
}
