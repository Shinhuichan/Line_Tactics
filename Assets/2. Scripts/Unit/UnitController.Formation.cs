using System.Collections.Generic;
using UnityEngine;

// 분대 진형: 유닛 종류마다 설 줄이 정해져 있고(방패 - 근접 - 원거리 - 지원), 적에게 붙기 전까지는
// 가장 느린 유닛에 맞춘 한 속도로 함께 간다. 뒤처진 유닛만 제 속도로 따라붙고, 앞선 유닛은 기다린다.
public partial class UnitController
{
    private const float COLUMN_GAP = 1.1f, ROW_GAP = 1.3f, FREE_FIGHT_RANGE = 7f, ARRIVE_DISTANCE = 6f, STRAGGLER = 12f;
    private const int COLUMNS = 5;

    private class March
    {
        public int frame = -1, lastFrame = -1;
        public Vector3 anchor, forward, goal;
        public float pace, speed;
        public bool engaged, started;
        public int joining;
        public ArmySquads.Order order;
        public readonly Dictionary<UnitController, Vector2> offsets = new Dictionary<UnitController, Vector2>();
    }

    private static readonly March[] marches = NewMarches();
    private static readonly List<UnitController> members = new List<UnitController>();
    private static int joinCount;
    private int joinOrder;          // 같은 줄 안의 자리는 분대에 들어온 순서로 정해 바뀌지 않는다.
    private int marchedFrame = -10;

    // 진형을 지키며 걷는 중인가. 이때는 돌진 같은 개인 행동을 하지 않는다.
    public bool IsMarching => Time.frameCount - marchedFrame <= 1 || Obeying;

    // 플레이어 분대에서 본대에 아직 합류하지 못한 인원(걷는 중이 아니면 0)
    public static int Joining(int squad) => Time.frameCount - marches[squad].lastFrame <= 10 ? marches[squad].joining : 0;

    private const int RIVAL_SQUAD = 12, MATE_SQUAD = RIVAL_SQUAD + ArmySquads.COUNT, MARCHES = MATE_SQUAD + 2 * ArmySquads.COUNT;

    private static March[] NewMarches()
    {
        var made = new March[MARCHES]; // 플레이어 분대 4개, 두 봇의 분대 3개씩과 감시탑 분견대 1개씩, 멀티 대전 상대와 사람 팀원의 분대 4개씩
        for (int i = 0; i < made.Length; i++) made[i] = new March();
        return made;
    }

    private int MarchKey() => squadSlot >= 0 && mate && MySeat != null ? MATE_SQUAD + (CompareTag("Enemy") ? ArmySquads.COUNT : 0) + squadSlot
        : squadSlot >= 0 && !mate && CompareTag("Player") ? squadSlot
        : squadSlot >= 0 && !mate && Versus.RivalHuman ? RIVAL_SQUAD + squadSlot
        : botTower && !scoutPoint.HasValue ? 10 + (CompareTag("Enemy") ? 1 : 0)
        : botSquad >= 0 && !scoutPoint.HasValue ? 4 + (CompareTag("Enemy") ? BotSquads.COUNT : 0) + botSquad : -1;

    // 줄: 0 방패, 1 근접, 2 원거리, 3 지원
    private int FormationRow()
    {
        switch (unitType)
        {
            case UnitType.Shielder: case UnitType.Warden: case UnitType.Bulwark: case UnitType.Guardian:
            case UnitType.Gluttony: case UnitType.Giant: case UnitType.Corpse: case UnitType.Skeleton:
                return 0;
            case UnitType.Healer: case UnitType.FlagBearer: case UnitType.Trumpeter: case UnitType.Choir:
                return 3;
            default:
                return isRangedUnit ? 2 : 1;
        }
    }

    // 지원 유닛도 이동 중에는 분대의 자기 자리를 지킨다.
    private bool FollowFormation()
    {
        var slot = SquadOrder();
        if (slot != null) return slot.order != ArmySquads.Order.Hold && MarchInFormation(slot.point, slot.order);
        if (botSquad < 0 || !BotSquads.Enabled || scoutPoint.HasValue) return false;
        var squad = BotSquads.Get(CompareTag("Enemy") ? 1 : 0, botSquad);
        if (botTower && RoadPath.CrossOpen(tag)) return MarchInFormation(Watchtower.At(0), ArmySquads.Order.Watch);
        if (squad.target == null || (squad.task != BotSquads.Task.Attack && squad.task != BotSquads.Task.Retreat)) return false;
        return MarchInFormation(squad.target.transform.position,
            squad.task == BotSquads.Task.Retreat ? ArmySquads.Order.Retreat : ArmySquads.Order.Advance);
    }

    // 진형을 갖춰 goal로 간다. 적과 붙었거나 목적지에 다 왔으면 false를 돌려 각자 움직이게 한다.
    private bool MarchInFormation(Vector3 goal, ArmySquads.Order order)
    {
        int key = MarchKey();
        if (key < 0) return false;
        var march = marches[key];
        if (march.frame != Time.frameCount) Plan(march, key, goal, order);
        if (march.engaged && !Obeying || !march.offsets.TryGetValue(this, out var offset)) return false;
        if (Vector2.Distance(march.anchor, march.goal) <= ARRIVE_DISTANCE && Vector2.Distance(transform.position, march.anchor) <= STRAGGLER)
            return false;
        // 본대에서 떨어진 유닛이 적을 보면 각자 싸운다. 합류하러 걷기와 적에게 가기를 매 순간 번갈아 해
        // 제자리에서 떠는 일이 있었다.
        if (order != ArmySquads.Order.Retreat && !Obeying && Vector2.Distance(transform.position, march.anchor) > STRAGGLER - 2f &&
            FindEnemyInDetectRange() != null)
            return false;
        marchedFrame = Time.frameCount;

        Vector3 side = new Vector3(march.forward.y, -march.forward.x, 0f);
        Vector3 place = march.anchor + side * offset.x - march.forward * offset.y;
        if (!isFlyingUnit) place = RoadPath.Clamp(place, CrossOpen);
        Vector3 gap = place - transform.position;
        gap.z = 0f;
        // 멀리 떨어진 유닛은 길을 따라 제 속도로 합류한다.
        if (gap.magnitude > 3f) { MoveToPosition(place); return true; }

        float own = moveSpeed * DoctrineSpeed();
        float along = Vector3.Dot(gap, march.forward);
        Vector3 across = gap - march.forward * along;
        // 앞선 만큼 늦추고(되돌아가지는 않는다), 뒤처진 만큼만 빨리 간다.
        float ahead = Mathf.Max(0f, march.speed + along * 2f);
        Vector3 velocity = march.forward * ahead + across * 2f;
        float limit = along > 0.5f ? own : Mathf.Min(own, march.pace * 1.05f);
        if (velocity.magnitude > limit) velocity = velocity.normalized * limit;
        if (velocity.sqrMagnitude < 0.01f) StopMoving();
        else rb.linearVelocity = (Vector2)velocity;
        RotateTowards(transform.position + march.forward);
        return true;
    }

    private static void Plan(March march, int key, Vector3 goal, ArmySquads.Order order)
    {
        march.frame = Time.frameCount;
        members.Clear();
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || u.IsStaticUnit || UnitKinds.IsWorker(u.unitType) || u.MarchKey() != key) continue;
            if (u.joinOrder == 0) u.joinOrder = ++joinCount;
            members.Add(u);
        }
        if (members.Count == 0) return;

        // 명령이 바뀌었거나 한동안 걷지 않았으면 가장 많이 모인 곳에서 다시 출발한다.
        // 새로 뽑혀 멀리 있는 유닛 때문에 진형이 뒤로 끌려가지 않게 한다.
        if (!march.started || march.order != order || march.goal != goal || Time.frameCount - march.lastFrame > 10 ||
            !members.Exists(u => Vector2.Distance(u.transform.position, march.anchor) <= STRAGGLER))
            march.anchor = Gathering();
        march.started = true;
        march.order = order;
        march.goal = goal;
        march.lastFrame = march.frame;

        // 진형 전체도 길을 따라간다.
        int side0 = key >= 4 && members[0].botLane == LaneMap.RIGHT ? 1 : -1;
        var squad = members[0].SquadData; // 분대마다 고른 갈래
        if (squad != null && (key < 4 || key >= RIVAL_SQUAD)) side0 = squad.lane == LaneMap.RIGHT ? 1 : -1;
        Vector3 next = members.Exists(u => !u.isFlyingUnit) ? RoadPath.Next(march.anchor, goal, side0, members[0].CrossOpen) : goal;
        Vector3 to = next - march.anchor;
        to.z = 0f;
        march.forward = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.up;

        // 자리 배정: 줄은 유닛 종류, 줄 안의 순서는 들어온 순서
        members.Sort((a, b) =>
        {
            int row0 = a.FormationRow().CompareTo(b.FormationRow());
            return row0 != 0 ? row0 : a.joinOrder.CompareTo(b.joinOrder);
        });
        march.offsets.Clear();
        // 분산이면 넓게, 집중이면 촘촘하게 선다.
        float wide = members[0].Spreading ? 1.6f : members[0].MyStance == Stance.Focus ? 0.85f : 1f;
        int row = 0;
        for (int start = 0; start < members.Count; row++)
        {
            int kind = members[start].FormationRow(), count = 1;
            while (count < COLUMNS && start + count < members.Count && members[start + count].FormationRow() == kind) count++;
            for (int i = 0; i < count; i++)
                march.offsets[members[start + i]] = new Vector2((i - (count - 1) * 0.5f) * COLUMN_GAP * wide, row * ROW_GAP * wide);
            start += count;
        }
        float depth = (row - 1) * ROW_GAP * wide * 0.5f;

        // 적이 가까우면 진형을 풀고 싸운다. 후퇴할 때는 끝까지 함께 간다.
        march.engaged = false;
        march.pace = float.MaxValue;
        march.joining = 0;
        float lag = 0f;
        Vector3 side = new Vector3(march.forward.y, -march.forward.x, 0f);
        foreach (var u in members)
        {
            var o = march.offsets[u];
            o.y -= depth;
            march.offsets[u] = o;
            if (Vector2.Distance(u.transform.position, march.anchor) > STRAGGLER) { march.joining++; continue; } // 합류 중인 유닛은 따지지 않는다.
            float own = u.moveSpeed * u.DoctrineSpeed();
            if (own > 0.1f) march.pace = Mathf.Min(march.pace, own);
            Vector3 behind = march.anchor + side * o.x - march.forward * o.y - u.transform.position;
            lag = Mathf.Max(lag, Vector3.Dot(behind, march.forward));
            if (order != ArmySquads.Order.Retreat && !march.engaged)
            {
                var near = u.FindEnemyInDetectRange();
                if (near != null && Vector3.Distance(u.transform.position, near.transform.position) <= FREE_FIGHT_RANGE) march.engaged = true;
            }
        }
        if (march.pace == float.MaxValue) march.pace = 1f;
        // 가장 느린 유닛도 따라잡을 수 있게 조금 낮춰 걷고, 뒤처지면 더 늦춘다.
        march.speed = march.pace * (order == ArmySquads.Order.Retreat || lag < 1.5f ? 0.92f : 0.4f);
        march.anchor = Vector3.MoveTowards(march.anchor, next, march.speed * Time.deltaTime);
    }

    // members 가운데 주변에 동료가 가장 많은 곳의 중심
    private static Vector3 Gathering()
    {
        Vector3 best = members[0].transform.position;
        int most = 0;
        foreach (var center in members)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (var u in members)
                if (Vector2.Distance(u.transform.position, center.transform.position) <= 8f) { sum += u.transform.position; count++; }
            if (count > most) { most = count; best = sum / count; }
        }
        return best;
    }
}
