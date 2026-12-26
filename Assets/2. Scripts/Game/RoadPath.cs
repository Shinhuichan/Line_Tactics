using UnityEngine;

// 두 갈래 길: 본진(y=±LaneMap.END)에서 갈라져 x=±12를 지난다. 지상 유닛은 이 길을 따라 걷는다.
public static class RoadPath
{
    public static bool Enabled = true;
    private const float HALF_WIDTH = 3f, NEAR = 7f, END = LaneMap.END, BEND = LaneMap.BEND, STEP = 4f;

    public static float X(int side, float y) => side * LaneMap.LANE_X * (LaneMap.Team ? 1f : Mathf.Clamp01((END - Mathf.Abs(y)) / (END - BEND)));

    private static int SideOf(float x) => x < -LaneMap.CENTER ? -1 : x > LaneMap.CENTER ? 1 : 0;

    // 지상 유닛이 설 수 있는 곳: 길(가운데 선에서 EDGE 이내)과 거점 원 안. 그 밖은 풀밭이다.
    private const float EDGE = 2.7f, SPOT = 7f, HOME = 8f;
    private static readonly Vector2[] Path = { new Vector2(0f, -END), new Vector2(1f, -BEND), new Vector2(1f, BEND), new Vector2(0f, END) };

    // 길 밖의 지점은 가장 가까운 길 위(또는 거점 원 안)로 당긴다.
    public static Vector3 Clamp(Vector3 p, bool cross = false)
    {
        if (!Enabled) return p;
        if (Lab.Active) return Lab.Clamp(p);
        if (Protect.Active) return ProtectMap.Clamp(p);
        Vector2 at = p, best = at;
        float nearest = float.MaxValue;
        if (cross && Within(at, new Vector2(Mathf.Clamp(at.x, -LaneMap.LANE_X, LaneMap.LANE_X), 0f), EDGE, ref best, ref nearest)) return p;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i + 1 < Path.Length; i++)
            {
                Vector2 a = new Vector2((LaneMap.Team ? 1f : Path[i].x) * side * LaneMap.LANE_X, Path[i].y), b = new Vector2((LaneMap.Team ? 1f : Path[i + 1].x) * side * LaneMap.LANE_X, Path[i + 1].y);
                Vector2 d = b - a;
                float t = Mathf.Clamp01(((at.x - a.x) * d.x + (at.y - a.y) * d.y) / (d.x * d.x + d.y * d.y));
                if (Within(at, a + d * t, EDGE, ref best, ref nearest)) return p;
            }
            for (int y = -1; y <= 1; y++)
                if (Within(at, new Vector2(side * LaneMap.LANE_X, y * BEND), SPOT, ref best, ref nearest)) return p;
            if (!LaneMap.Team)
            {
                if (Within(at, new Vector2(0f, side * END), HOME, ref best, ref nearest)) return p;
                continue;
            }
            // 팀전: 갈래 끝의 두 왕성 터와, 같은 편 왕성을 잇는 뒷길
            for (int end = -1; end <= 1; end += 2)
                if (Within(at, new Vector2(side * LaneMap.LANE_X, end * END), HOME, ref best, ref nearest)) return p;
            if (Within(at, new Vector2(Mathf.Clamp(at.x, -LaneMap.LANE_X, LaneMap.LANE_X), side * END), EDGE, ref best, ref nearest)) return p;
        }
        return new Vector3(best.x, best.y, p.z);
    }

    // 가운데 연결 길: 위아래 중앙 거점 사이를 잇고 한가운데에 감시탑이 있다.
    // 중앙 거점을 하나라도 다 지은 편만 들어설 수 있다.
    public static bool CrossOpen(string tag)
    {
        // "나를 지켜라!"의 침공군은 늘 지나다닌다. 지키는 편은 일반 경기처럼 중앙 거점(C, D)을 지어야 감시탑을 쓴다.
        if (Protect.Active && tag != "Player") return true;
        if (LaneMap.Team) return true; // 팀전은 서로 돕기 쉽도록 처음부터 열려 있다.
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.isConstructed && b.CompareTag(tag) && ConstructionManager.IsCenter(b.transform.position)) return true;
        return false;
    }

    // 중앙 거점 원 바깥의 연결 길 위인가(갈래와 겹치지 않는 부분)
    public static bool InCross(Vector3 p) => !Protect.Active && !Lab.Active && Mathf.Abs(p.x) < LaneMap.LANE_X - SPOT && Mathf.Abs(p.y) <= HALF_WIDTH;

    private static bool InHomeLink(Vector3 p) => Mathf.Abs(p.x) < LaneMap.LANE_X - HALF_WIDTH && Mathf.Abs(Mathf.Abs(p.y) - END) <= HALF_WIDTH;

    private static Vector3 Along(Vector3 from, float goalX, float roadY) =>
        new Vector3(Mathf.MoveTowards(from.x, goalX, STEP), Mathf.MoveTowards(from.y, roadY, 2f), from.z);

    // 연결 길을 따라 goalX 쪽으로 한 걸음. 가는 동안 길 가운데로 모인다.
    private static Vector3 Across(Vector3 from, float goalX) =>
        new Vector3(Mathf.MoveTowards(from.x, goalX, STEP), Mathf.MoveTowards(from.y, 0f, 2f), from.z);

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
    public static Vector3 Next(Vector3 from, Vector3 to, int preferred, bool cross = false)
    {
        if (Lab.Active) return to;
        if (Enabled && Protect.Active) return ProtectMap.Next(from, to);
        if (!Enabled || (to - from).sqrMagnitude <= NEAR * NEAR) return to;
        int fromSide = SideOf(from.x), toSide = SideOf(to.x);
        if (LaneMap.Team && InHomeLink(from)) // 뒷길 위: 가려는 갈래 쪽으로 빠져나간다.
        {
            if (InHomeLink(to) && from.y * to.y > 0f) return to;
            int exit = toSide != 0 ? toSide : preferred;
            return Along(from, exit * LaneMap.LANE_X, from.y >= 0f ? END : -END);
        }
        if (cross && InCross(to)) // 감시탑 쪽으로: 중앙 거점 줄까지 간 뒤 연결 길로 꺾는다.
        {
            if (InCross(from)) return to;
            int lane = fromSide != 0 ? fromSide : preferred;
            return Mathf.Abs(from.y) <= HALF_WIDTH ? Across(from, to.x) : Next(from, new Vector3(lane * LaneMap.LANE_X, 0f, to.z), lane);
        }
        if (InCross(from)) // 연결 길에서 나갈 때. 길이 닫혔으면 가까운 쪽으로 빠진다.
        {
            int exit = cross ? (toSide != 0 ? toSide : preferred) : from.x > 0f ? 1 : from.x < 0f ? -1 : preferred;
            return Across(from, exit * LaneMap.LANE_X);
        }
        // 갈래를 바꿀 때 연결 길이 본진으로 돌아가는 것보다 짧으면 그리로 간다.
        if (cross && fromSide != 0 && toSide != 0 && fromSide != toSide)
        {
            float home = from.y + to.y >= 0f ? END : -END;
            if (Mathf.Abs(from.y) + Mathf.Abs(to.y) + 2f * LaneMap.LANE_X < Mathf.Abs(home - from.y) + Mathf.Abs(home - to.y) + 8f)
                return Mathf.Abs(from.y) <= HALF_WIDTH ? Across(from, toSide * LaneMap.LANE_X)
                    : Next(from, new Vector3(fromSide * LaneMap.LANE_X, 0f, to.z), fromSide);
        }
        // 갈래를 바꾸려면 본진 쪽 갈림목까지 돌아간다.
        if (fromSide != 0 && toSide != 0 && fromSide != toSide)
        {
            if (LaneMap.Team) // 팀전은 뒷길로 건넌다.
            {
                float back = from.y + to.y >= 0f ? END : -END;
                return Mathf.Abs(from.y - back) <= HALF_WIDTH ? Along(from, toSide * LaneMap.LANE_X, back)
                    : Next(from, new Vector3(fromSide * LaneMap.LANE_X, back, to.z), fromSide);
            }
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
