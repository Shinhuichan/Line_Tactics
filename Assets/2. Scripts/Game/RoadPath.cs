using UnityEngine;

// 두 갈래 길: 본진(y=-36, 36)에서 갈라져 x=±12를 지난다. 지상 유닛은 이 길을 따라 걷는다.
public static class RoadPath
{
    public static bool Enabled = true;
    private const float HALF_WIDTH = 3f, NEAR = 7f, END = 36f, BEND = 18f, STEP = 4f;

    public static float X(int side, float y) => side * LaneMap.LANE_X * Mathf.Clamp01((END - Mathf.Abs(y)) / (END - BEND));

    private static int SideOf(float x) => x < -LaneMap.CENTER ? -1 : x > LaneMap.CENTER ? 1 : 0;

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
