using System.Collections.Generic;
using UnityEngine;

// 플레이어가 직접 편성하는 분대 4개. 편성하지 않은 병력은 아래 전술 창의 전체 명령을 따른다.
// 분대에 명령을 내리면 그 분대만 따로 움직인다. 농성(버티기)은 지금처럼 모두에게 적용된다.
public static class ArmySquads
{
    public const int COUNT = 4;
    public enum Order { None, Move, Attack, Retreat }

    public class Slot
    {
        public Order order;
        public BaseController target; // Move, Retreat의 목적지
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
        return u != null && !u.isDead && u.CompareTag("Player") && !u.IsStaticUnit &&
               u.unitType != UnitType.Worker && u.unitType != UnitType.Slave;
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

    public static void SetOrder(int index, Order order, BaseController target = null)
    {
        var slot = Get(index);
        if (slot == null) return;
        if (order == Order.None) { slot.order = order; slot.target = null; return; }
        if (order == Order.Retreat) target = RetreatPoint(index);
        if ((order == Order.Move || order == Order.Retreat) && target == null) return;
        slot.order = order;
        slot.target = target;
        Announce(index, target);
    }

    // 명령이 받아들여졌다는 소리와 깃발, 분대에서 목적지까지의 화살표
    private static void Announce(int index, BaseController target)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var u in All())
            if (IsArmy(u) && u.squadSlot == index) { sum += u.transform.position; n++; }
        if (n == 0) return;
        Vector3 from = sum / n;
        if (target == null) // 공격: 가장 가까운 적 거점
        {
            float best = float.MaxValue;
            foreach (var b in BaseController.activeBases)
                if (b != null && b.CompareTag("Enemy") && Vector3.Distance(from, b.transform.position) < best)
                { best = Vector3.Distance(from, b.transform.position); target = b; }
        }
        if (target != null) Signals.Raise(Signals.Kind.Command, target.transform.position, from);
    }

    // 지나온 길(분대 아래쪽)에 있는 아군 거점 중 적에게 가장 가까운 곳. 없으면 본진.
    public static BaseController RetreatPoint(int index)
    {
        float sum = 0f, side = 0f;
        int n = 0;
        foreach (var u in UnitController.activeUnits)
            if (IsArmy(u) && u.squadSlot == index) { sum += u.transform.position.y; side += u.transform.position.x; n++; }

        BaseController home = null, behind = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            if (!b.isOutpost) home = b;
            // 다른 갈래의 거점으로는 돌아가지 않는다.
            int lane = LaneMap.LaneOf(b.transform.position.x);
            if (n > 0 && lane >= 0 && lane == (side < 0f ? LaneMap.LEFT : LaneMap.RIGHT) && b.transform.position.y < sum / n - 5f &&
                (behind == null || b.transform.position.y > behind.transform.position.y)) behind = b;
        }
        return behind != null ? behind : home;
    }
}
