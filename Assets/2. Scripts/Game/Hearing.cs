using System.Collections.Generic;
using UnityEngine;

// 봇의 귀: 제 유닛이나 건물 가까이에서 난, 눈에는 안 보이는 싸움·공사 소리의 자리를 1분 동안 기억한다.
// 소리만으로는 규모와 종류를 모른다. 플레이어가 듣는 거리(RANGE)와 같다.
public static class Hearing
{
    public const float RANGE = 18f; // 이웃 거점까지
    private const float MEMORY = 60f, SAME = 6f;

    private struct Spot { public Vector2 at; public float time; public bool visited; }
    private static readonly List<Spot>[] spots = { new List<Spot>(), new List<Spot>() };

    public static void Reset()
    {
        spots[0].Clear();
        spots[1].Clear();
    }

    public static void Listen(int team)
    {
        if (!FogOfWar.Enabled) return;
        string tag = team == 1 ? "Enemy" : "Player";
        // 오래됐거나 이제 눈으로 보는 자리는 잊는다.
        spots[team].RemoveAll(s => Time.time - s.time > MEMORY || s.time > Time.time || FogOfWar.Sees(team, s.at));
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.CompareTag(tag) && !u.isStealthed && (u.RecentlyHit || u.BeingBuilt))
                Hear(team, tag, u.transform.position);
        foreach (var b in BaseController.activeBases)
            if (b != null && !b.CompareTag(tag) && b.isOutpost && !b.isConstructed)
                Hear(team, tag, b.transform.position);
    }

    private static void Hear(int team, string tag, Vector2 at)
    {
        if (FogOfWar.Sees(team, at) || !Near(tag, at)) return;
        var list = spots[team];
        for (int i = 0; i < list.Count; i++)
            if ((list[i].at - at).sqrMagnitude < SAME * SAME)
            {
                var old = list[i];
                old.time = Time.time;
                list[i] = old;
                return;
            }
        list.Add(new Spot { at = at, time = Time.time });
    }

    private static bool Near(string tag, Vector2 at)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(tag) && ((Vector2)b.transform.position - at).sqrMagnitude <= RANGE * RANGE) return true;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.CompareTag(tag) && ((Vector2)u.transform.position - at).sqrMagnitude <= RANGE * RANGE) return true;
        return false;
    }

    // 그 갈래에서 들은 곳의 수
    public static int Count(int team, int lane)
    {
        int count = 0;
        foreach (var s in spots[team])
            if (LaneMap.LaneOf(s.at.x) == lane) count++;
        return count;
    }

    // 아직 살피러 가지 않은 가장 최근 소리
    public static bool Investigate(int team, out Vector2 at)
    {
        at = default;
        int best = -1;
        var list = spots[team];
        for (int i = 0; i < list.Count; i++)
            if (!list[i].visited && (best < 0 || list[i].time > list[best].time)) best = i;
        if (best < 0) return false;
        var spot = list[best];
        spot.visited = true;
        list[best] = spot;
        at = spot.at;
        return true;
    }
}
