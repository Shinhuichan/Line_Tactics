using System.Collections.Generic;
using UnityEngine;

// 사람이 직접 편성하는 분대 4개. 멀티 대전에서는 상대 편도 자기 분대 4개를 따로 가진다(team). 편성하지 않은 병력은 아래 전술 창의 전체 명령을 따른다.
// 분대 명령은 전진, 후퇴, 버티기 셋이다. 전진과 후퇴는 갈래의 거점 자리를 한 칸씩 옮겨 가는 이동이고,
// 싸움은 범위 안에 들어온 적에게 유닛이 알아서 한다.
public static class ArmySquads
{
    public const int COUNT = 4;
    public enum Order { None, Advance, Retreat, Hold, Watch }

    // 거점 자리: 0 = 내 본진, 1~3 = 갈래의 거점, 4 = 적 본진
    public const int LAST_STEP = 4;
    private static readonly float[] STEP_Y = { -LaneMap.END, -LaneMap.BEND, 0f, LaneMap.BEND, LaneMap.END };

    // 그 편에서 본 자리. 상대 편은 앞뒤가 뒤집힌다.
    public static Vector3 Point(int lane, int step, string team = "Player") =>
        new Vector3(step <= 0 || step >= LAST_STEP ? LaneMap.HomeX(lane) : (lane == LaneMap.LEFT ? -1f : 1f) * LaneMap.LANE_X, Forward(team) * STEP_Y[Mathf.Clamp(step, 0, LAST_STEP)], 0f);

    private static float Forward(string team) => team == "Enemy" ? -1f : 1f;

    public static string PointName(int lane, int step) =>
        step <= 0 ? "본진" : step >= LAST_STEP ? Sides.Color(1) + " 본진" : $"{LaneMap.Name(lane)} {(step == 1 ? "왼쪽" : step == 2 ? "중앙" : "오른쪽")}";

    public class Slot
    {
        public Order order;
        public BaseController target; // Hold로 들어갈 거점
        public Vector3 point;         // Advance, Retreat의 목적지
        public int lane, step;
        public int choice = -1;       // 이 분대만의 갈래(-1이면 G 키로 고른 갈래를 따른다)
        public bool viaHome;          // 갈래를 바꾸려고 본진 갈림목으로 돌아가는 중
        public float issued = -100f;  // 명령을 내린 시각
    }

    private static Slot[] slots = NewSlots(), rivals = NewSlots();
    private static Slot[] Slots(string team) => team == "Enemy" ? rivals : slots;

    public static Slot[] NewSlots()
    {
        var made = new Slot[COUNT];
        for (int i = 0; i < COUNT; i++) made[i] = new Slot();
        return made;
    }

    public static void Reset() { slots = NewSlots(); rivals = NewSlots(); }

    // 사람 팀원의 명령을 처리하는 동안 분대를 바꿔 끼운다(Seats).
    public static void Swap(string team, ref Slot[] other)
    {
        if (team == "Enemy") (rivals, other) = (other, rivals);
        else (slots, other) = (other, slots);
    }

    public static Slot Get(int index, string team = "Player") => index >= 0 && index < COUNT ? Slots(team)[index] : null;

    public static bool IsArmy(UnitController u, string team = "Player")
    {
        return u != null && !u.isDead && !u.isDecoy && u.CompareTag(team) && !u.mate && !u.monarch && !u.royal && !u.IsStaticUnit && !UnitKinds.IsDrone(u.unitType) &&
               u.unitType != UnitType.Skeleton && // 해골병은 대기열과 분대에 들어오지 않는다
               !UnitKinds.IsWorker(u.unitType);
    }

    // 분대에 들어갈 수 있는 일꾼
    public static bool IsHand(UnitController u, string team = "Player") =>
        u != null && !u.isDead && u.CompareTag(team) && !u.mate && UnitKinds.IsWorker(u.unitType);

    // 분대의 인원: 병사와 분대에 넣은 일꾼
    public static bool IsMember(UnitController u, string team = "Player") => IsArmy(u, team) || IsHand(u, team);

    // 전장에 있는 병력과 거점 안에 들어가 있는 병력. 버티는 중에도 분대 인원은 그대로다.
    public static IEnumerable<UnitController> All(string team = "Player")
    {
        foreach (var u in UnitController.activeUnits) yield return u;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(team))
                foreach (var u in b.garrisonedUnits) yield return u;
    }

    // 분대(-1이면 대기 병력)에 있는 종류별 인원
    public static void CountByType(int index, SortedDictionary<UnitType, int> result)
    {
        result.Clear();
        foreach (var u in All())
        {
            if (!IsMember(u) || u.squadSlot != index) continue;
            // 대기 칸의 일꾼은 배정받은 거점이 없는 일꾼만 센다.
            if (index < 0 && IsHand(u) && !WorkerPost.Waiting(u.GetComponent<WorkerAbility>())) continue;
            result.TryGetValue(u.unitType, out int n);
            result[u.unitType] = n + 1;
        }
    }

    // 대기 병력에서 그 종류를 전부 분대에 넣는다.
    public static int Assign(int index, UnitType type, string team = "Player")
    {
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadAssign, index, (int)type)) return 0;
        int moved = 0;
        foreach (var u in All(team))
            if (IsArmy(u, team) && u.squadSlot < 0 && u.unitType == type) { u.squadSlot = index; moved++; }
        return moved;
    }

    // 대기 병력을 모두 분대에 넣는다.
    public static void AssignAll(int index, string team = "Player")
    {
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadAll, index)) return;
        foreach (var u in All(team))
            if (IsArmy(u, team) && u.squadSlot < 0) u.squadSlot = index;
    }

    // 분대에서 한 명을 대기 병력으로 뺀다.
    public static void RemoveOne(int index, UnitType type, string team = "Player")
    {
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadRemove, index, (int)type)) return;
        foreach (var u in All(team))
            if (IsMember(u, team) && u.squadSlot == index && u.unitType == type)
            {
                if (IsHand(u, team)) WorkerPost.Dismiss(u); else u.squadSlot = -1;
                return;
            }
    }

    // 끌어 옮기기: 한 명(all이면 그 종류 전부)을 분대에서 분대로. -1은 대기 병력.
    public static int Move(int from, int to, UnitType type, bool all, string team = "Player")
    {
        if (from == to) return 0;
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadMove, from + 1, (int)type * 32 + (to + 1) * 2 + (all ? 1 : 0))) return 0;
        var picked = new List<UnitController>();
        foreach (var u in All(team))
            if (IsMember(u, team) && u.squadSlot == from && u.unitType == type &&
                (from >= 0 || !IsHand(u, team) || WorkerPost.Waiting(u.GetComponent<WorkerAbility>())))
            {
                picked.Add(u);
                if (!all) break;
            }
        foreach (var u in picked)
        {
            if (IsHand(u, team) && to < 0) { WorkerPost.Dismiss(u); continue; }
            if (IsHand(u, team)) u.GetComponent<WorkerAbility>()?.StopRepair();
            u.squadSlot = to;
            // 옛 분대의 버티기로 거점에 들어가 있었으면 나와서 새 분대를 따른다.
            foreach (var b in BaseController.activeBases)
                if (b != null && b.CompareTag(team)) b.ReleaseWhere(x => x == u);
        }
        return picked.Count;
    }

    // 분대를 풀어 모두 대기 병력으로 돌린다.
    public static void Disband(int index, string team = "Player")
    {
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadDisband, index)) return;
        foreach (var u in UnitController.activeUnits)
            if (IsMember(u, team) && u.squadSlot == index)
                if (IsHand(u, team)) WorkerPost.Dismiss(u); else u.squadSlot = -1;
        SetOrder(index, Order.None, -1, team);
        Get(index, team).choice = -1;
    }

    // lane은 분대가 본진 앞(가운데)에 있을 때 나갈 갈래
    public static void SetOrder(int index, Order order, int lane = -1, string team = "Player")
    {
        var slot = Get(index, team);
        if (slot == null) return;
        if (team == "Player" && order == Order.Advance) FirstGuide.Advanced = true; // 분대 칸의 전진 단추도
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadOrder, index, (int)order)) return;
        float forward = Forward(team);
        slot.viaHome = false;
        slot.issued = Time.time;
        // 수리하던 분대 일꾼은 새 명령을 따른다.
        foreach (var u in All(team))
            if (IsHand(u, team) && u.squadSlot == index) u.GetComponent<WorkerAbility>()?.StopRepair();
        if (slot.order == Order.Hold && order != Order.Hold) Release(index, team);
        if (order == Order.None) { slot.order = order; slot.target = null; return; }
        if (!Center(index, out var center, team)) return;

        if (order == Order.Watch)
        {
            if (!RoadPath.CrossOpen(team)) return;
            slot.order = order;
            slot.point = Watchtower.At(0);
            slot.target = null;
            Announce(slot, center, slot.point, team);
            return;
        }

        if (order == Order.Hold)
        {
            float best = float.MaxValue;
            slot.target = null;
            foreach (var b in BaseController.activeBases)
            {
                if (b == null || !b.CompareTag(team) || !b.isConstructed && b.isOutpost) continue;
                float d = (b.transform.position - center).sqrMagnitude;
                if (d < best) { best = d; slot.target = b; }
            }
            if (slot.target == null) return;
            slot.order = order;
            Announce(slot, center, slot.target.transform.position, team);
            return;
        }

        bool moving = slot.order == Order.Advance || slot.order == Order.Retreat;
        int side = LaneMap.LaneOf(center.x);
        if (side < 0) side = slot.choice >= 0 ? slot.choice : lane >= 0 ? lane : moving ? slot.lane : CommonLane(team);
        // 다른 갈래로 전진하라면 길을 따라 본진 갈림목까지 돌아간 뒤 그쪽으로 나간다.
        else if (order == Order.Advance && slot.choice >= 0 && side != slot.choice && center.y * forward > -LaneMap.END + 8f && !RoadPath.CrossOpen(team))
        {
            slot.order = Order.Retreat;
            slot.viaHome = true;
            slot.lane = slot.choice;
            slot.step = 0;
            slot.point = Point(slot.choice, 0, team);
            slot.target = null;
            Announce(slot, center, slot.point, team);
            return;
        }
        else if (order == Order.Advance && slot.choice >= 0) side = slot.choice;
        int step;
        if (order == Order.Advance)
        {
            step = 0;
            if (moving) step = slot.step + 1;
            else while (step < LAST_STEP && STEP_Y[step] <= center.y * forward + 4f) step++;
        }
        else
        {
            step = LAST_STEP;
            if (moving) step = slot.step - 1;
            else while (step > 0 && STEP_Y[step] >= center.y * forward - 4f) step--;
        }
        slot.order = order;
        slot.lane = side;
        slot.step = Mathf.Clamp(step, 0, LAST_STEP);
        slot.point = Point(side, slot.step, team);
        slot.target = null;
        Announce(slot, center, slot.point, team);
    }

    // 전체 명령이 고른 갈래
    private static int CommonLane(string team)
    {
        var command = TacticalCommandManager.Of(team);
        return command != null ? command.currentLane : 0;
    }

    public static int Lane(int index, string team = "Player")
    {
        var slot = Get(index, team);
        return slot != null && slot.choice >= 0 ? slot.choice : CommonLane(team);
    }

    // 이 분대의 갈래를 바꾼다. 전진하던 중이면 바로 새 갈래로 향한다.
    public static void SwitchLane(int index, string team = "Player")
    {
        var slot = Get(index, team);
        if (slot == null) return;
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadLane, index)) return;
        slot.choice = 1 - Lane(index, team);
        if (slot.order == Order.Advance || slot.viaHome) SetOrder(index, Order.Advance, -1, team);
    }

    // 본진 갈림목에 대부분 모였으면 새 갈래로 전진시킨다.
    public static void Tick(string team = "Player")
    {
        if (Versus.Puppet) return;
        for (int i = 0; i < COUNT; i++)
        {
            var slot = Slots(team)[i];
            if (!slot.viaHome) continue;
            int total = 0, home = 0;
            foreach (var u in All(team))
                if (IsMember(u, team) && u.squadSlot == i)
                {
                    total++;
                    if (u.transform.position.y * Forward(team) < -LaneMap.END + 9f) home++;
                }
            if (total == 0) slot.viaHome = false;
            else if (home * 10 >= total * 6) SetOrder(i, Order.Advance, -1, team);
        }
    }

    // 전멸한 분대의 명령을 지운다. 그러지 않으면 새로 넣은 유닛이 옛 명령을 따라 나간다.
    public static void ClearEmpty(string team = "Player")
    {
        if (Versus.Puppet) return;
        for (int i = 0; i < COUNT; i++)
            if (Slots(team)[i].order != Order.None && !Center(i, out _, team)) SetOrder(i, Order.None, -1, team);
    }

    private static bool Center(int index, out Vector3 center, string team)
    {
        center = Vector3.zero;
        int n = 0;
        foreach (var u in All(team))
            if (IsMember(u, team) && u.squadSlot == index) { center += u.transform.position; n++; }
        if (n > 0) center /= n;
        return n > 0;
    }

    // 버티기를 풀면 그 분대만 거점에서 나온다.
    private static void Release(int index, string team)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(team)) b.ReleaseWhere(u => u.squadSlot == index && !u.mate);
    }

    // 명령이 받아들여졌다는 소리와 깃발, 분대에서 목적지까지의 화살표
    private static void Announce(Slot slot, Vector3 from, Vector3 to, string team) =>
        Versus.Cue(team, slot.order == Order.Retreat ? Signals.Kind.Retreat : Signals.Kind.Command, to, from);
}
