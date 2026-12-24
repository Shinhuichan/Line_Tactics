using UnityEngine;

// 거점 자리와 길목을 두 PC가 똑같이 부르는 번호. 늘 명령한 사람 쪽에서 센다.
// 줄 0 = 자기 본진, 1~3 = 갈래의 거점 자리, 4 = 상대 본진. 번호 = 줄 * 2 + 갈래. 팀전은 본진도 갈래마다 하나다.
public static class NetPlace
{
    public const int NONE = -1, COUNT = 10;
    private static readonly float[] ROWS = { -LaneMap.END, -LaneMap.BEND, 0f, LaneMap.BEND, LaneMap.END };
    private const float NEAR = 5f; // 본진은 장면 값(±36)과 늘인 값(±39.4) 어느 쪽에 있어도 찾는다

    private static float Forward(string team) => team == "Enemy" ? -1f : 1f;

    public static int Of(Vector3 at, string team = "Player")
    {
        int row = 0;
        float y = at.y * Forward(team);
        for (int i = 1; i < ROWS.Length; i++)
            if (Mathf.Abs(y - ROWS[i]) < Mathf.Abs(y - ROWS[row])) row = i;
        bool home = row == 0 || row == ROWS.Length - 1;
        return row * 2 + ((!home || LaneMap.Team) && at.x > 0f ? 1 : 0);
    }

    public static bool Valid(int code) => code >= 0 && code < COUNT;

    private static Vector3 At(int code, string team)
    {
        int row = code / 2;
        bool home = row == 0 || row == ROWS.Length - 1;
        return new Vector3(home ? LaneMap.HomeX(code % 2) : code % 2 == 0 ? -LaneMap.LANE_X : LaneMap.LANE_X, ROWS[row] * Forward(team), 0f);
    }

    // 그 자리에 있는 거점(어느 편이든). 없으면 null
    public static BaseController Base(int code, string team = "Player")
    {
        if (!Valid(code)) return null;
        Vector2 at = At(code, team);
        return BaseController.activeBases.Find(b => b != null && Vector2.Distance(b.transform.position, at) < NEAR);
    }

    // 그 자리에 있는 자기 거점
    public static BaseController Own(int code, string team)
    {
        var found = Base(code, team);
        return found != null && found.CompareTag(team) ? found : null;
    }

    public static ConstructionSpot Spot(int code, string team = "Player")
    {
        if (!Valid(code) || ConstructionManager.I == null) return null;
        Vector2 at = At(code, team);
        return ConstructionManager.I.constructionSpots.Find(s => s != null && Vector2.Distance(s.transform.position, at) < NEAR);
    }

    // 길목 번호: 갈래 * 4 + 자기 본진에서 센 차례
    public static int Road(int index, string team = "Player") =>
        team == "Enemy" ? index / 4 * 4 + (3 - index % 4) : index;

    public static RoadWorks.Segment Segment(int code, string team)
    {
        var all = RoadWorks.Segments;
        return code >= 0 && code < all.Count ? all[Road(code, team)] : null;
    }
}
