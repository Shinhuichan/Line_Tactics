using System.Collections.Generic;
using UnityEngine;

// 방향별 버티기. 그 갈래의 맨 앞 아군 거점을 눌러 켜고 끈다.
// 켜면 그 갈래의 분대와 대기 병력이 전부 각자 가장 가까운 아군 거점으로 들어간다. 일꾼은 계속 일한다.
public static class LaneHold
{
    private static readonly bool[] held = new bool[2];

    public static void Reset() { held[0] = held[1] = false; }
    public static bool IsHeld(int lane) => lane >= 0 && lane < 2 && held[lane];
    public static bool Any => held[0] || held[1];
    public static bool Both => held[0] && held[1];

    // 그 갈래에서 적에게 가장 가까운 완성된 아군 거점. 없으면 본진.
    public static BaseController Front(int lane)
    {
        BaseController home = null, best = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (!b.isConstructed || LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y > best.transform.position.y) best = b;
        }
        return best != null ? best : home;
    }

    public static bool IsFront(BaseController b) => b != null && (Front(LaneMap.LEFT) == b || Front(LaneMap.RIGHT) == b);

    // 누른 거점이 맨 앞인 갈래를 켜거나 끈다. 본진이 두 갈래 모두의 맨 앞이면 함께 바뀐다.
    public static bool Toggle(BaseController b)
    {
        bool left = b != null && Front(LaneMap.LEFT) == b, right = b != null && Front(LaneMap.RIGHT) == b;
        if (!left && !right) return false;
        bool on = !((!left || held[LaneMap.LEFT]) && (!right || held[LaneMap.RIGHT]));
        if (left) held[LaneMap.LEFT] = on;
        if (right) held[LaneMap.RIGHT] = on;
        Signals.Raise(Signals.Kind.Command, b.transform.position);
        return true;
    }

    public static void Set(int lane, bool on) { if (lane >= 0 && lane < 2) held[lane] = on; }

    // 이 병력이 지금 어느 갈래의 버티기에 속하는지. 아니면 -1.
    // 한번 들어가기 시작하면 본진으로 가느라 가운데로 와도 풀리지 않는다.
    public static int Resolve(int current, float x)
    {
        if (current >= 0) return held[current] ? current : -1;
        int side = LaneMap.LaneOf(x);
        if (side >= 0) return held[side] ? side : -1;
        for (int i = 0; i < 2; i++)
        {
            var front = held[i] ? Front(i) : null;
            if (front != null && !front.isOutpost) return i;
        }
        return -1;
    }
}
