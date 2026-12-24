using System.Collections.Generic;
using UnityEngine;

// 플레이어가 직접 편성하는 분대 4개. 편성하지 않은 병력은 아래 전술 창의 전체 명령을 따른다.
// 분대 명령은 전진, 후퇴, 버티기 셋이다. 전진과 후퇴는 갈래의 거점 자리를 한 칸씩 옮겨 가는 이동이고,
// 싸움은 범위 안에 들어온 적에게 유닛이 알아서 한다.
public static class ArmySquads
{
    public const int COUNT = 4;
    public enum Order { None, Advance, Retreat, Hold, Watch }

    // 거점 자리: 0 = 내 본진, 1~3 = 갈래의 거점, 4 = 적 본진
    public const int LAST_STEP = 4;
    private static readonly float[] STEP_Y = { -LaneMap.END, -LaneMap.BEND, 0f, LaneMap.BEND, LaneMap.END };

    public static Vector3 Point(int lane, int step) =>
        new Vector3(step <= 0 || step >= LAST_STEP ? 0f : (lane == LaneMap.LEFT ? -1f : 1f) * LaneMap.LANE_X, STEP_Y[Mathf.Clamp(step, 0, LAST_STEP)], 0f);

    public static string PointName(int lane, int step) =>
        step <= 0 ? "본진" : step >= LAST_STEP ? "적 본진" : $"{LaneMap.Name(lane)} {(step == 1 ? "왼쪽" : step == 2 ? "중앙" : "오른쪽")}";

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

    private static Slot[] slots = NewSlots();

    private static Slot[] NewSlots()
    {
        var made = new Slot[COUNT];
        for (int i = 0; i < COUNT; i++) made[i] = new Slot();
        return made;
    }

    public static void Reset() => slots = NewSlots();

    public static Slot Get(int index) => index >= 0 && index < COUNT ? slots[index] : null;

    public static bool IsArmy(UnitController u)
    {
        return u != null && !u.isDead && !u.isDecoy && u.CompareTag("Player") && !u.IsStaticUnit && !UnitKinds.IsDrone(u.unitType) &&
               !UnitKinds.IsWorker(u.unitType);
    }

    // 전장에 있는 병력과 거점 안에 들어가 있는 병력. 버티는 중에도 분대 인원은 그대로다.
    public static IEnumerable<UnitController> All()
    {
        foreach (var u in UnitController.activeUnits) yield return u;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag("Player"))
                foreach (var u in b.garrisonedUnits) yield return u;
    }

    // 분대(-1이면 대기 병력)에 있는 종류별 인원
    public static void CountByType(int index, SortedDictionary<UnitType, int> result)
    {
        result.Clear();
        foreach (var u in All())
        {
            if (!IsArmy(u) || u.squadSlot != index) continue;
            result.TryGetValue(u.unitType, out int n);
            result[u.unitType] = n + 1;
        }
    }

    // 대기 병력에서 그 종류를 전부 분대에 넣는다.
    public static int Assign(int index, UnitType type)
    {
        int moved = 0;
        foreach (var u in All())
            if (IsArmy(u) && u.squadSlot < 0 && u.unitType == type) { u.squadSlot = index; moved++; }
        return moved;
    }

    // 분대에서 한 명을 대기 병력으로 뺀다.
    public static void RemoveOne(int index, UnitType type)
    {
        foreach (var u in All())
            if (IsArmy(u) && u.squadSlot == index && u.unitType == type) { u.squadSlot = -1; return; }
    }

    // lane은 분대가 본진 앞(가운데)에 있을 때 나갈 갈래
    public static void SetOrder(int index, Order order, int lane = -1)
    {
        var slot = Get(index);
        if (slot == null) return;
        slot.viaHome = false;
        slot.issued = Time.time;
        if (slot.order == Order.Hold && order != Order.Hold) Release(index);
        if (order == Order.None) { slot.order = order; slot.target = null; return; }
        if (!Center(index, out var center)) return;

        if (order == Order.Watch)
        {
            if (!RoadPath.CrossOpen("Player")) return;
            slot.order = order;
            slot.point = Watchtower.At(0);
            slot.target = null;
            Announce(index, center, slot.point);
            return;
        }

        if (order == Order.Hold)
        {
            float best = float.MaxValue;
            slot.target = null;
            foreach (var b in BaseController.activeBases)
            {
                if (b == null || !b.CompareTag("Player") || !b.isConstructed && b.isOutpost) continue;
                float d = (b.transform.position - center).sqrMagnitude;
                if (d < best) { best = d; slot.target = b; }
            }
            if (slot.target == null) return;
            slot.order = order;
            Announce(index, center, slot.target.transform.position);
            return;
        }

        bool moving = slot.order == Order.Advance || slot.order == Order.Retreat;
        int side = LaneMap.LaneOf(center.x);
        if (side < 0) side = slot.choice >= 0 ? slot.choice : lane >= 0 ? lane : moving ? slot.lane : TacticalCommandManager.I != null ? TacticalCommandManager.I.currentLane : 0;
        // 다른 갈래로 전진하라면 길을 따라 본진 갈림목까지 돌아간 뒤 그쪽으로 나간다.
        else if (order == Order.Advance && slot.choice >= 0 && side != slot.choice && center.y > -LaneMap.END + 8f && !RoadPath.CrossOpen("Player"))
        {
            slot.order = Order.Retreat;
            slot.viaHome = true;
            slot.lane = slot.choice;
            slot.step = 0;
            slot.point = Point(slot.choice, 0);
            slot.target = null;
            Announce(index, center, slot.point);
            return;
        }
        else if (order == Order.Advance && slot.choice >= 0) side = slot.choice;
        int step;
        if (order == Order.Advance)
        {
            step = 0;
            if (moving) step = slot.step + 1;
            else while (step < LAST_STEP && STEP_Y[step] <= center.y + 4f) step++;
        }
        else
        {
            step = LAST_STEP;
            if (moving) step = slot.step - 1;
            else while (step > 0 && STEP_Y[step] >= center.y - 4f) step--;
        }
        slot.order = order;
        slot.lane = side;
        slot.step = Mathf.Clamp(step, 0, LAST_STEP);
        slot.point = Point(side, slot.step);
        slot.target = null;
        Announce(index, center, slot.point);
    }

    public static int Lane(int index)
    {
        var slot = Get(index);
        return slot != null && slot.choice >= 0 ? slot.choice : TacticalCommandManager.I != null ? TacticalCommandManager.I.currentLane : 0;
    }

    // 이 분대의 갈래를 바꾼다. 전진하던 중이면 바로 새 갈래로 향한다.
    public static void SwitchLane(int index)
    {
        var slot = Get(index);
        if (slot == null) return;
        slot.choice = 1 - Lane(index);
        if (slot.order == Order.Advance || slot.viaHome) SetOrder(index, Order.Advance);
    }

    // 본진 갈림목에 대부분 모였으면 새 갈래로 전진시킨다.
    public static void Tick()
    {
        for (int i = 0; i < COUNT; i++)
        {
            var slot = slots[i];
            if (!slot.viaHome) continue;
            int total = 0, home = 0;
            foreach (var u in All())
                if (IsArmy(u) && u.squadSlot == i)
                {
                    total++;
                    if (u.transform.position.y < -LaneMap.END + 9f) home++;
                }
            if (total == 0) slot.viaHome = false;
            else if (home * 10 >= total * 6) SetOrder(i, Order.Advance);
        }
    }

    private static bool Center(int index, out Vector3 center)
    {
        center = Vector3.zero;
        int n = 0;
        foreach (var u in All())
            if (IsArmy(u) && u.squadSlot == index) { center += u.transform.position; n++; }
        if (n > 0) center /= n;
        return n > 0;
    }

    // 버티기를 풀면 그 분대만 거점에서 나온다.
    private static void Release(int index)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag("Player")) b.ReleaseWhere(u => u.squadSlot == index);
    }

    // 명령이 받아들여졌다는 소리와 깃발, 분대에서 목적지까지의 화살표
    private static void Announce(int index, Vector3 from, Vector3 to) =>
        Signals.Raise(slots[index].order == Order.Retreat ? Signals.Kind.Retreat : Signals.Kind.Command, to, from);
}
