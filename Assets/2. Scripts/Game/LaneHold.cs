using System.Collections.Generic;
using UnityEngine;

// 거점별 버티기. 아군 거점(본진 포함)마다 따로 켜고 끈다. 양 팀이 같은 목록을 쓴다.
// 켠 거점 둘레의 병력만 그 안으로 들어간다.
public static class LaneHold
{
    private static readonly HashSet<BaseController> held = new HashSet<BaseController>();
    public const float STATION = 10f; // 거점 원과 그 앞 길목까지

    public static void Reset() => held.Clear();
    public static bool IsHeld(BaseController b) => b != null && held.Contains(b);
    // 그 갈래 맨 앞 거점이 버티는 중인지
    public static bool IsHeld(int lane) => lane >= 0 && lane < 2 && IsHeld(Front(lane));
    public static bool Both(string team) => IsHeld(Front(LaneMap.LEFT, team)) && IsHeld(Front(LaneMap.RIGHT, team));

    // 그 갈래에서 적에게 가장 가까운 완성된 아군 거점. 없으면 본진.
    public static BaseController Front(int lane, string team = "Player")
    {
        float forward = team == "Enemy" ? -1f : 1f;
        BaseController home = null, best = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team)) continue;
            if (!b.isOutpost) { home = b; continue; }
            if (!b.isConstructed || LaneMap.LaneOf(b.transform.position.x) != lane) continue;
            if (best == null || b.transform.position.y * forward > best.transform.position.y * forward) best = b;
        }
        return best != null ? best : home;
    }

    public static bool Toggle(BaseController b)
    {
        if (b == null || !b.isConstructed) return false;
        if (b.CompareTag("Player") && Versus.Relay(NetCommand.Kind.Hold, NetPlace.Of(b.transform.position))) return false;
        held.RemoveWhere(x => x == null);
        if (!held.Remove(b)) held.Add(b);
        Versus.Cue(b.tag, held.Contains(b) ? Signals.Kind.Hold : Signals.Kind.Command, b.transform.position);
        return true;
    }

    public static void Set(BaseController b, bool on)
    {
        if (b == null) return;
        if (on) held.Add(b); else held.Remove(b);
    }

    // 그 편의 모든 거점을 한꺼번에 버티게 하거나 푼다.
    public static void SetAll(string team, bool on)
    {
        if (team == "Player" && Versus.Relay(NetCommand.Kind.HoldSet, on ? 1 : 0)) return;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isConstructed && b.CompareTag(team) && !TeamMate.Owns(b)) Set(b, on); // 팀원의 거점은 팀원이 정한다
    }

    public static bool Stationed(UnitController u, BaseController b) =>
        (u.transform.position - b.transform.position).sqrMagnitude <= STATION * STATION;

    // 이 병력이 들어갈 버티는 거점. 한번 정하면 풀릴 때까지 유지한다.
    public static BaseController ShelterFor(UnitController u, BaseController current)
    {
        if (current != null && held.Contains(current) && current.CompareTag(u.tag)) return current;
        BaseController best = null;
        float near = STATION * STATION;
        foreach (var b in held)
        {
            if (b == null || !b.CompareTag(u.tag)) continue;
            float d = (u.transform.position - b.transform.position).sqrMagnitude;
            if (d <= near) { near = d; best = b; }
        }
        return best;
    }
}
