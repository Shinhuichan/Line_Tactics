using System.Collections.Generic;
using UnityEngine;

// 두 갈래 맵. 씬의 가운데 한 줄에 있던 거점 자리 3곳을 좌우로 나눠 6곳으로 만든다.
// 씬 파일은 고치지 않고 시작할 때 옮긴다. 거점마다 겹쳐 있던 자원 두 묶음을 좌우에 하나씩 나눠
// 맵 전체 매장량은 그대로다.
public static class LaneMap
{
    // 원의 반경은 유지하고 가장자리 사이의 거리만 늘린다.
    public const float SPOT_RADIUS = 7f, HOME_RADIUS = 8f;
#if LT_BALANCE && LT_SHORT
    public const float ROAD_SCALE = 1f;
#elif LT_BALANCE && LT_LONG
    public const float ROAD_SCALE = 2f;
#else
    public const float ROAD_SCALE = 1.5f;
#endif
    private const float OLD_X = 12f, OLD_BEND = 21f, OLD_RISE = 39.4f - OLD_BEND;
    public const float LANE_X = SPOT_RADIUS + (OLD_X - SPOT_RADIUS) * ROAD_SCALE;
    public const float TEAM_X = HOME_RADIUS + (OLD_X - HOME_RADIUS) * ROAD_SCALE;
    public const float BEND = 2f * SPOT_RADIUS + (OLD_BEND - 2f * SPOT_RADIUS) * ROAD_SCALE;
    private static float EndFor(float oldX, float newX)
    {
        float radii = HOME_RADIUS + SPOT_RADIUS;
        float length = radii + (Mathf.Sqrt(OLD_RISE * OLD_RISE + oldX * oldX) - radii) * ROAD_SCALE;
        return BEND + Mathf.Sqrt(length * length - newX * newX);
    }
    public static readonly float SOLO_END = EndFor(OLD_X, LANE_X);
    private static readonly float TeamEnd = EndFor(0f, LANE_X - TEAM_X);
    public static float END => Team ? TeamEnd : SOLO_END;
    public static float HomeOffset => Team ? TEAM_X : 0f;
    private static readonly float[] SoloRows = { -SOLO_END, -BEND, 0f, BEND, SOLO_END };
    private static readonly float[] TeamRows = { -TeamEnd, -BEND, 0f, BEND, TeamEnd };
    public static System.ReadOnlySpan<float> Rows => Team ? TeamRows : SoloRows;
    private const float SCENE_BEND = 18f, SCENE_END = 36f; // 씬 파일에 놓인 값
    public const float CENTER = 3f;     // 이 안쪽은 어느 갈래도 아니다(본진 앞)
    public const int LEFT = 0, RIGHT = 1;

    // 2대2 팀전 맵: 편마다 왕성이 둘이고 한 갈래씩 맡는다. 길은 거의 곧게 뻗고, 두 왕성 사이를 뒷길이 잇는다.
    public static bool Team;

    // 팀전에서 편마다 본진(플레이어·기존 BOT)이 맡는 갈래. 판마다 무작위이고 팀원은 반대쪽이다.
    // 멀티 대전은 호스트가 정한 값을 병력이 나오기 전에 넣어 맞춘다.
    public static int PlayerMain = LEFT, EnemyMain = LEFT;
    public static int MainLane(string tag) => tag == "Enemy" ? EnemyMain : PlayerMain;
    public static int MateLane(string tag) => MainLane(tag) == LEFT ? RIGHT : LEFT;
    // 그 자리가 가로 화면의 위쪽 갈래인가. 선택 창·대전 연출·전장이 모두 이 순서를 따른다.
    public static bool Top(string tag, bool mate) => (mate ? MateLane(tag) : MainLane(tag)) == LEFT;

    // 팀전에서 생산된 병력이 나올 왕성. 1대1은 null.
    public static Transform CastleOf(string tag, int lane)
    {
        if (!Team) return null;
        var castle = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.isConstructed && !b.IsDestroyed &&
                                                          b.CompareTag(tag) && LaneOf(b.transform.position.x) == lane);
        return castle != null ? castle.transform : null;
    }

    // 팀전에서 플레이어와 기존 BOT의 본진이 무너진 상태인가. 1대1은 왕성이 무너지면 끝난다.
    // 본진이 없으면 연구가 멈춘다. 본진 자리가 탈락한 편은 남은 팀원이 연구를 잇는다.
    public static bool ResearchBlocked(string tag) => MainCastleDown(tag) && !TeamOut.Main(tag);
    public static bool MainCastleDown(string tag) => Team && CastleOf(tag, MainLane(tag)) == null;

    public static Vector3 HomeOf(string tag, int lane) => new Vector3(HomeX(lane), tag == "Player" ? -END : END, 0f);
    public static float HomeX(int lane) => lane == LEFT ? -HomeOffset : HomeOffset;

    public static int LaneOf(float x) => x < -CENTER ? LEFT : x > CENTER ? RIGHT : -1;
    public static string Name(int lane) => lane == LEFT ? "위쪽" : "아래쪽"; // 가로 화면 기준

    public static void Apply(List<ConstructionSpot> spots)
    {
        if (spots == null) return;
#if LT_BALANCE && !UNITY_EDITOR
        PlayerMain = Team ? BalanceTrial.Lane(false) : LEFT;
        EnemyMain = Team ? BalanceTrial.Lane(true) : LEFT;
#else
        PlayerMain = Team ? Random.Range(0, 2) : LEFT;
        EnemyMain = Team ? Random.Range(0, 2) : LEFT;
#endif
        var centers = spots.FindAll(s => s != null && Mathf.Abs(s.transform.position.x) <= CENTER);
        if (centers.Count == 0) return;
        var nodes = Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None);
        Stretch(centers, nodes);
        MirrorHomes(nodes);
        if (Team) SplitHomes(nodes);

        foreach (var spot in centers)
        {
            Vector3 at = spot.transform.position;

            var groups = new List<Transform>();
            foreach (var node in nodes)
            {
                var group = node.transform.parent;
                if (group != null && !groups.Contains(group) &&
                    Vector3.Distance(node.transform.position, at) < 8f) groups.Add(group);
            }

            var right = Object.Instantiate(spot.gameObject, at + Vector3.right * LANE_X, spot.transform.rotation).GetComponent<ConstructionSpot>();
            right.name = spot.name + "_R";
            spot.name += "_L";
            spot.transform.position = at + Vector3.left * LANE_X;
            spots.Add(right);

            if (groups.Count == 0) continue;
            var other = groups.Count > 1 ? groups[1] : Object.Instantiate(groups[0].gameObject).transform;
            Move(groups[0], -LANE_X, false, at.x);
            Move(other, LANE_X, true, at.x);
            // 가운데 거점은 대규모 자원지다. 씬의 매장량이 이미 다른 거점의 두 배라서 크게 보이게만 한다.
            if (Mathf.Abs(at.y) < 3f) { Enrich(groups[0]); Enrich(other); }
        }
        if (Team) Multiply(TEAM_RESOURCES);
    }

    // 본진, 거점 자리, 그 자원을 늘어난 길이만큼 바깥으로 옮긴다.
    private static void Stretch(List<ConstructionSpot> spots, ResourceNode[] nodes)
    {
        foreach (var node in nodes)
        {
            Vector3 p = node.transform.position;
            float shift = Mathf.Abs(p.y) > (SCENE_BEND + SCENE_END) / 2f ? END - SCENE_END
                        : Mathf.Abs(p.y) > SCENE_BEND / 2f ? BEND - SCENE_BEND : 0f;
            if (shift > 0f) node.transform.position = new Vector3(p.x, p.y + (p.y < 0f ? -1f : 1f) * shift, p.z);
        }
        foreach (var spot in spots)
        {
            Vector3 p = spot.transform.position;
            if (Mathf.Abs(p.y) > SCENE_BEND / 2f) spot.transform.position = new Vector3(p.x, (p.y < 0f ? -1f : 1f) * BEND, p.z);
        }
        // 맵은 ConstructionManager.Awake에서 만든다. 왕성의 Awake가 아직이면 activeBases가 비어 있어 장면에서 직접 찾는다.
        foreach (var b in Object.FindObjectsByType<BaseController>(FindObjectsSortMode.None))
        {
            if (b.isOutpost) continue;
            Vector3 p = b.transform.position;
            if (Mathf.Abs(p.y) > SCENE_BEND) b.transform.position = new Vector3(p.x, (p.y < 0f ? -1f : 1f) * END, p.z);
        }
    }

    // 아래 본진의 자원 자리를 위 본진과 거울처럼 맞춘다. 씬에서는 위쪽 철광이 더 가까워 위쪽이 10%쯤 더 벌었다.
    private static void MirrorHomes(ResourceNode[] nodes)
    {
        var top = new List<ResourceNode>();
        var bottom = new List<ResourceNode>();
        foreach (var node in nodes)
        {
            Vector3 p = node.transform.position;
            if (Mathf.Abs(p.x) > 8f || Mathf.Abs(p.y) < END - 8f) continue;
            (p.y > 0f ? top : bottom).Add(node);
        }
        if (top.Count != bottom.Count) return;
        System.Comparison<ResourceNode> order = (a, b) =>
        {
            int kind = a.resourceType.CompareTo(b.resourceType);
            if (kind != 0) return kind;
            int side = a.transform.position.x.CompareTo(b.transform.position.x);
            return side != 0 ? side : Mathf.Abs(a.transform.position.y).CompareTo(Mathf.Abs(b.transform.position.y));
        };
        top.Sort(order);
        bottom.Sort(order);
        for (int i = 0; i < top.Count; i++)
            if (top[i].resourceType != bottom[i].resourceType) return;
        for (int i = 0; i < top.Count; i++)
        {
            Vector3 p = top[i].transform.position;
            bottom[i].transform.position = new Vector3(p.x, -p.y, bottom[i].transform.position.z);
        }
    }

    // 왕성과 둘레의 자원 배치를 그대로 왼쪽 갈래로 옮기고, 똑같은 한 벌을 오른쪽 갈래에 만든다.
    // (씬의 자원 묶음은 회전해 놓여 있어 왕성 양옆에 있다. 좌우를 뒤집지 않고 함께 옮긴다.)
    private static void SplitHomes(ResourceNode[] nodes)
    {
        foreach (var node in nodes)
        {
            Vector3 p = node.transform.position;
            if (Mathf.Abs(p.x) > 8f || Mathf.Abs(p.y) < END - 8f) continue;
            var other = Object.Instantiate(node.gameObject, new Vector3(p.x + TEAM_X, p.y, p.z), node.transform.rotation, node.transform.parent);
            other.name = node.name + "_R";
            node.transform.position = new Vector3(p.x - TEAM_X, p.y, p.z);
        }
        foreach (var castle in Object.FindObjectsByType<BaseController>(FindObjectsSortMode.None))
        {
            if (castle.isOutpost) continue;
            Vector3 p = castle.transform.position;
            var other = Object.Instantiate(castle.gameObject, new Vector3(TEAM_X, p.y, p.z), castle.transform.rotation);
            other.name = castle.name + "_R";
            castle.transform.position = new Vector3(-TEAM_X, p.y, p.z);
        }
    }

    private const int TEAM_RESOURCES = 2; // 팀전의 모든 자원 매장량 배수

    private static void Multiply(int times)
    {
        foreach (var node in Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
        {
            node.maxAmount *= times;
            node.currentAmount = node.maxAmount;
        }
    }

    private static void Enrich(Transform group)
    {
        foreach (var node in group.GetComponentsInChildren<ResourceNode>())
        {
            node.transform.localScale *= 1.3f;
        }
    }

    // 오른쪽 자원은 거점의 바깥쪽에 오도록 좌우를 뒤집는다.
    private static void Move(Transform group, float offset, bool mirror, float centerX)
    {
        foreach (Transform node in group)
        {
            Vector3 p = node.position;
            float local = p.x - centerX;
            node.position = new Vector3(centerX + offset + (mirror ? -local : local), p.y, p.z);
        }
    }
}
