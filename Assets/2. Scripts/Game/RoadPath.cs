using UnityEngine;

// 두 갈래 길: 본진(y=±LaneMap.END)에서 갈라져 x=±12를 지난다. 지상 유닛은 이 길을 따라 걷는다.
public static class RoadPath
{
    public static bool Enabled = true;
    private const float HALF_WIDTH = 3f, NEAR = 7f, END = LaneMap.END, BEND = LaneMap.BEND, STEP = 4f;

    public static float X(int side, float y) => side * LaneMap.LANE_X * Mathf.Clamp01((END - Mathf.Abs(y)) / (END - BEND));

    private static int SideOf(float x) => x < -LaneMap.CENTER ? -1 : x > LaneMap.CENTER ? 1 : 0;

    // 지상 유닛이 설 수 있는 곳: 길(가운데 선에서 EDGE 이내)과 거점 원 안. 그 밖은 풀밭이다.
    private const float EDGE = 2.7f, SPOT = 7f, HOME = 8f;
    private static readonly Vector2[] Path = { new Vector2(0f, -END), new Vector2(1f, -BEND), new Vector2(1f, BEND), new Vector2(0f, END) };

    // 길 밖의 지점은 가장 가까운 길 위(또는 거점 원 안)로 당긴다.
    public static Vector3 Clamp(Vector3 p)
    {
        if (!Enabled) return p;
        Vector2 at = p, best = at;
        float nearest = float.MaxValue;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i + 1 < Path.Length; i++)
            {
                Vector2 a = new Vector2(Path[i].x * side * LaneMap.LANE_X, Path[i].y), b = new Vector2(Path[i + 1].x * side * LaneMap.LANE_X, Path[i + 1].y);
                Vector2 d = b - a;
                float t = Mathf.Clamp01(((at.x - a.x) * d.x + (at.y - a.y) * d.y) / (d.x * d.x + d.y * d.y));
                if (Within(at, a + d * t, EDGE, ref best, ref nearest)) return p;
            }
            for (int y = -1; y <= 1; y++)
                if (Within(at, new Vector2(side * LaneMap.LANE_X, y * BEND), SPOT, ref best, ref nearest)) return p;
            if (Within(at, new Vector2(0f, side * END), HOME, ref best, ref nearest)) return p;
        }
        return new Vector3(best.x, best.y, p.z);
    }

    private static bool Within(Vector2 at, Vector2 center, float radius, ref Vector2 best, ref float nearest)
    {
        float dx = at.x - center.x, dy = at.y - center.y, distance = Mathf.Sqrt(dx * dx + dy * dy);
        if (distance <= radius) return true;
        float over = distance - radius;
        if (over < nearest)
        {
            nearest = over;
            best = new Vector2(center.x + dx / distance * radius, center.y + dy / distance * radius);
        }
        return false;
    }

    // from에서 to로 갈 때 지금 향해야 할 지점. preferred는 어느 갈래도 아닐 때 고를 쪽(-1, 1).
    public static Vector3 Next(Vector3 from, Vector3 to, int preferred)
    {
        if (!Enabled || (to - from).sqrMagnitude <= NEAR * NEAR) return to;
        int fromSide = SideOf(from.x), toSide = SideOf(to.x);
        // 갈래를 바꾸려면 본진 쪽 갈림목까지 돌아간다.
        if (fromSide != 0 && toSide != 0 && fromSide != toSide)
        {
            toSide = fromSide;
            to = new Vector3(0f, from.y + to.y >= 0f ? END : -END, to.z);
        }
        int side = toSide != 0 ? toSide : fromSide != 0 ? fromSide : preferred;
        float dy = to.y - from.y;
        if (Mathf.Abs(dy) < 2f) return to;

        float off = from.x - X(side, from.y);
        if (Mathf.Abs(off) > HALF_WIDTH + 1f) // 길 밖이면 먼저 길로
        {
            float near = from.y + Mathf.Clamp(dy, -2f, 2f);
            return new Vector3(X(side, near), near, from.z);
        }
        float y = from.y + Mathf.Clamp(dy, -STEP, STEP);
        return new Vector3(X(side, y) + Mathf.Clamp(off, -2.5f, 2.5f), y, from.z);
    }
}
