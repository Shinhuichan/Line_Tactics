using System.Collections.Generic;
using UnityEngine;

// 분대 진형: 적에게 붙기 전까지는 가장 느린 유닛의 속도에 맞춰 근접이 앞, 원거리가 뒤에 서서 함께 간다.
public partial class UnitController
{
    private const float COLUMN_GAP = 1.1f, ROW_GAP = 1.3f, FREE_FIGHT_RANGE = 7f, WAIT_DISTANCE = 2.5f;
    private const int COLUMNS = 5;

    private class March
    {
        public int frame = -1, lastFrame = -1;
        public Vector3 anchor, forward;
        public float pace;
        public bool engaged, started;
        public ArmySquads.Order order;
        public Vector3 assigned;
        public readonly Dictionary<UnitController, int> ranks = new Dictionary<UnitController, int>();
        public readonly Dictionary<UnitController, Vector2> offsets = new Dictionary<UnitController, Vector2>();
    }

    private static readonly March[] marches = NewMarches();
    private static readonly List<UnitController> members = new List<UnitController>();

    private static March[] NewMarches()
    {
        var made = new March[10]; // 플레이어 분대 4개, 두 봇의 분대 3개씩
        for (int i = 0; i < made.Length; i++) made[i] = new March();
        return made;
    }

    private int MarchKey() => squadSlot >= 0 && CompareTag("Player") ? squadSlot
        : botSquad >= 0 && !scoutPoint.HasValue ? 4 + (CompareTag("Enemy") ? BotSquads.COUNT : 0) + botSquad : -1;

    private bool Marches() => unitType != UnitType.Healer && unitType != UnitType.FlagBearer &&
                              unitType != UnitType.Trumpeter && unitType != UnitType.Choir;

    // 진형을 갖춰 goal로 간다. 적과 붙었으면 false를 돌려 각자 싸우게 한다.
    private bool MarchInFormation(Vector3 goal, ArmySquads.Order order)
    {
        int key = MarchKey();
        if (!Marches() || key < 0) return false;
        var march = marches[key];
        if (march.frame != Time.frameCount) Plan(march, key, goal, order);
        if (march.engaged || !march.offsets.TryGetValue(this, out var offset)) return false;

        Vector3 side = new Vector3(march.forward.y, -march.forward.x, 0f);
        Vector3 place = march.anchor + side * offset.x - march.forward * offset.y;
        if (!isFlyingUnit) place = RoadPath.Clamp(place);
        Vector3 gap = place - transform.position;
        float ahead = -Vector3.Dot(gap, march.forward);
        // 앞서 나간 유닛은 되돌아가지 않고 기다린다.
        if (gap.magnitude <= 0.3f || (ahead > 0.4f && ahead < 6f)) { StopMoving(); RotateTowards(transform.position + march.forward); return true; }

        float speed = gap.magnitude > 1f ? moveSpeed : Mathf.Min(moveSpeed, march.pace * 1.15f);
        rb.linearVelocity = (Vector2)gap.normalized * speed * DoctrineSpeed();
        RotateTowards(place);
        return true;
    }

    private static void Plan(March march, int key, Vector3 goal, ArmySquads.Order order)
    {
        march.frame = Time.frameCount;
        members.Clear();
        Vector3 sum = Vector3.zero;
        march.pace = float.MaxValue;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || u.IsStaticUnit || UnitKinds.IsWorker(u.unitType) || !u.Marches() || u.MarchKey() != key) continue;
            members.Add(u);
            sum += u.transform.position;
            if (u.moveSpeed > 0.1f) march.pace = Mathf.Min(march.pace, u.moveSpeed);
        }
        if (members.Count == 0) return;
        Vector3 center = sum / members.Count;
        if (march.pace == float.MaxValue) march.pace = 1f;

        // 명령이 바뀌었거나 흩어진 지 오래면 지금 위치에서 다시 모인다.
        if (!march.started || march.order != order || Time.frameCount - march.lastFrame > 10 || Vector3.Distance(march.anchor, center) > 10f)
            march.anchor = center;
        march.started = true;
        march.order = order;
        march.lastFrame = march.frame;

        // 진형 전체도 길을 따라간다.
        int side0 = key >= 4 && members[0].botLane == LaneMap.RIGHT ? 1 : -1;
        if (key < 4 && TacticalCommandManager.I != null) side0 = TacticalCommandManager.I.currentLane == LaneMap.RIGHT ? 1 : -1;
        if (members.Exists(u => !u.isFlyingUnit)) goal = RoadPath.Next(march.anchor, goal, side0);
        Vector3 to = goal - march.anchor;
        to.z = 0f;
        march.forward = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.up;

        // 자리 배정: 근접이 앞줄, 원거리가 뒷줄
        // 매번 지금 위치로 다시 줄을 세우면 겹친 유닛들이 자리를 맞바꾸며 떨기 때문에,
        // 구성원이 바뀌거나 진행 방향이 크게 꺾일 때만 새로 배정한다.
        bool keep = march.ranks.Count == members.Count && Vector3.Dot(march.forward, march.assigned) > 0.5f &&
                    members.TrueForAll(march.ranks.ContainsKey);
        if (keep) members.Sort((a, b) => march.ranks[a].CompareTo(march.ranks[b]));
        else
        {
            Vector3 across = new Vector3(march.forward.y, -march.forward.x, 0f);
            members.Sort((a, b) => a.isRangedUnit != b.isRangedUnit ? a.isRangedUnit.CompareTo(b.isRangedUnit)
                : Vector3.Dot(a.transform.position, across).CompareTo(Vector3.Dot(b.transform.position, across)));
            march.ranks.Clear();
            for (int i = 0; i < members.Count; i++) march.ranks[members[i]] = i;
            march.assigned = march.forward;
        }
        int melee = 0;
        while (melee < members.Count && !members[melee].isRangedUnit) melee++;
        march.offsets.Clear();
        int row = 0;
        for (int start = 0; start < members.Count;)
        {
            int limit = start < melee ? melee : members.Count;
            int count = Mathf.Min(COLUMNS, limit - start);
            for (int i = 0; i < count; i++)
                march.offsets[members[start + i]] = new Vector2((i - (count - 1) * 0.5f) * COLUMN_GAP, row * ROW_GAP);
            start += count;
            row++;
        }
        float depth = (row - 1) * ROW_GAP * 0.5f;

        // 적이 가까우면 진형을 풀고 싸운다. 후퇴할 때는 끝까지 함께 간다.
        march.engaged = false;
        float lag = 0f;
        Vector3 side = new Vector3(march.forward.y, -march.forward.x, 0f);
        foreach (var u in members)
        {
            var o = march.offsets[u];
            o.y -= depth;
            march.offsets[u] = o;
            lag += Vector3.Distance(u.transform.position, march.anchor + side * o.x - march.forward * o.y);
            if (order != ArmySquads.Order.Retreat && !march.engaged)
            {
                var near = u.FindEnemyInDetectRange();
                if (near != null && Vector3.Distance(u.transform.position, near.transform.position) <= FREE_FIGHT_RANGE) march.engaged = true;
            }
        }
        // 뒤처진 유닛이 많으면 선두가 천천히 간다.
        float wait = order != ArmySquads.Order.Retreat && lag / members.Count > WAIT_DISTANCE ? 0.25f : 1f;
        march.anchor = Vector3.MoveTowards(march.anchor, goal, march.pace * wait * Time.deltaTime);
    }
}
