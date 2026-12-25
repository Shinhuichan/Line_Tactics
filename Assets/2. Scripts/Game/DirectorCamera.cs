using System.Collections.Generic;
using UnityEngine;

// 관전 자동 카메라의 판단: 지금 어디를 얼마나 크게 보여 줄지 고른다. 화면을 움직이는 일은 Spectator가 한다.
// 시각은 모두 실제 시간(초)이라 배속해도 화면이 어지럽게 바뀌지 않는다.
public class DirectorCamera
{
    public const float MIN_SHOT = 5f;   // 한 장면을 적어도 이만큼 보여 준다
    public const float QUIET_SHOT = 9f; // 싸움이 없을 때 장면을 바꾸는 간격
    public const float MIN = 10f, MAX = 26f, WHOLE = 38f; // 화면 높이의 절반
    private const float NEAR = 9f, URGENT = 100f, CLASH = 24f;

    public enum Kind { Whole, Battle, Siege, Event, Tower, Build, March, Clash }

    public struct Shot
    {
        public Kind kind;
        public Vector2 at;
        public float size, score;
        public int side; // March: 어느 편의 병력인가
    }

    private struct Moment { public Vector2 at; public float score, until; }
    private readonly List<Moment> moments = new List<Moment>();
    private readonly List<Shot> found = new List<Shot>();
    private readonly List<UnitController> hot = new List<UnitController>();
    private float since = -100f;
    public float MinShot = MIN_SHOT, QuietShot = QUIET_SHOT;
    private int lastSide = 1;
    private Vector2 leftAt;               // 방금 떠난 싸움터
    private float leftTime = -100f;
    private const float BACK_WAIT = 6f;   // 이 시간 안에는 떠난 곳으로 되돌아가기를 꺼린다(두 싸움 사이를 오락가락하지 않게)
    private int towerOwner = Watchtower.NONE;

    public Shot Current { get; private set; }
    public float Since => since; // 지금 장면을 고른 시각
    private bool started;
    public bool Flying;                   // 화면이 아직 지금 장면으로 가는 중인가
    private float seen = -100f;           // 지금 장면이 마지막으로 이어진 시각
    private const float LINGER = 1.5f;    // 싸움이 끝난 뒤의 여운

    public void Reset()
    {
        moments.Clear();
        started = false;
        since = leftTime = seen = -100f;
        Flying = false;
        towerOwner = Watchtower.NONE;
    }

    // 거점이 부서지는 것처럼 놓치면 안 되는 일
    public void Notice(Vector2 at, float now) => moments.Add(new Moment { at = at, score = URGENT + 50f, until = now + 4f });

    // aspect: 정보창에 가리지 않는 화면의 가로/세로 비
    public Shot Choose(float now, float aspect)
    {
        Collect(now, Mathf.Max(0.5f, aspect));

        if (now - leftTime < BACK_WAIT)
            for (int i = 0; i < found.Count; i++)
            {
                var old = found[i];
                if (old.kind != Kind.Battle || old.score >= URGENT || (old.at - leftAt).sqrMagnitude > NEAR * NEAR) continue;
                old.score *= 0.7f;
                found[i] = old;
            }

        Shot best = found[0];
        foreach (var shot in found)
            if (shot.score > best.score) best = shot;

        float shown = now - since;
        if (!started) return Cut(best, now);

        // 지금 장면이 이어지고 있으면 따라가며, 훨씬 큰 일이 생길 때만 넘어간다.
        int same = -1;
        float closest = NEAR * NEAR * 2.25f;
        for (int i = 0; i < found.Count; i++)
        {
            if (found[i].kind != Current.kind || found[i].side != Current.side) continue;
            float d = (found[i].at - Current.at).sqrMagnitude;
            if (d < closest) { closest = d; same = i; }
        }

        if (same >= 0) seen = now;
        else if (Current.kind == Kind.Battle && now - seen < LINGER && best.score < URGENT) return Current;

        if (same < 0) return shown >= 2f || best.score >= URGENT ? Cut(best, now) : Current;

        var kept = found[same];
        bool quiet = kept.kind == Kind.March || kept.kind == Kind.Whole || kept.kind == Kind.Clash;
        if (quiet && shown >= QuietShot)
        {
            // 조용할 때는 두 편의 병력과 전체 지도를 번갈아 보여 준다.
            var other = kept;
            float top = -1f;
            foreach (var shot in found)
            {
                bool fresh = shot.kind != kept.kind || shot.side != kept.side;
                if (fresh && shot.score > top) { top = shot.score; other = shot; }
            }
            if (top >= 0f) return Cut(other, now);
        }
        bool urgent = best.score >= URGENT && kept.score < URGENT && shown >= 1.5f;
        bool bigger = best.score > kept.score * 1.5f && shown >= (quiet ? 1.5f : MinShot);
        if (urgent || bigger) return Cut(best, now);
        Current = kept;
        return Current;
    }

    private Shot Cut(Shot shot, float now)
    {
        if (started && Flying && shot.score < URGENT) return Current;
        seen = now;
        if (started && Current.kind == Kind.Battle && (shot.at - Current.at).sqrMagnitude > NEAR * NEAR) { leftAt = Current.at; leftTime = now; }
        started = true;
        since = now;
        if (shot.kind == Kind.March) lastSide = shot.side;
        Current = shot;
        return shot;
    }

    private static float Weight(UnitController u) => 1f + u.maxHP / 150f;

    private static bool Counts(UnitController u) =>
        u != null && !u.isDead && !u.IsStaticUnit && !UnitKinds.IsDrone(u.unitType);

    private void Collect(float now, float aspect)
    {
        found.Clear();
        found.Add(new Shot { kind = Kind.Whole, at = Vector2.zero, size = WHOLE, score = 1f });

        moments.RemoveAll(m => m.until < now);
        foreach (var m in moments)
            found.Add(new Shot { kind = Kind.Event, at = m.at, size = 14f, score = m.score });

        // 싸움: 최근에 맞은 유닛이 모인 곳. 두 편이 섞여 있으면 더 볼 만하다.
        hot.Clear();
        foreach (var u in UnitController.activeUnits)
            if (Counts(u) && u.RecentlyHit) hot.Add(u);
        while (hot.Count > 0)
        {
            int seed = 0, most = -1;
            for (int i = 0; i < hot.Count; i++)
            {
                int near = 0;
                foreach (var other in hot)
                    if (((Vector2)(other.transform.position - hot[i].transform.position)).sqrMagnitude <= NEAR * NEAR) near++;
                if (near > most) { most = near; seed = i; }
            }
            Vector2 center = hot[seed].transform.position;
            var box = new Box(center);
            float score = 0f;
            bool mine = false, theirs = false;
            foreach (var u in UnitController.activeUnits)
            {
                if (!Counts(u) || ((Vector2)u.transform.position - center).sqrMagnitude > NEAR * NEAR) continue;
                box.Add(u.transform.position);
                score += Weight(u);
                if (u.CompareTag("Enemy")) theirs = true; else mine = true;
            }
            score *= mine && theirs ? 1.6f : 1f;
            found.Add(new Shot { kind = Kind.Battle, at = box.Center, size = box.Size(aspect), score = 4f + score });
            hot.RemoveAll(u => ((Vector2)u.transform.position - center).sqrMagnitude <= NEAR * NEAR);
        }

        // 거점 공격과 건설
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            Vector2 at = b.transform.position;
            float attackers = 0f;
            var box = new Box(at);
            foreach (var u in UnitController.activeUnits)
            {
                if (!Counts(u) || u.CompareTag(b.tag) || UnitKinds.IsWorker(u.unitType) ||
                    ((Vector2)u.transform.position - at).sqrMagnitude > 100f) continue;
                attackers += Weight(u);
                box.Add(u.transform.position);
            }
            if (attackers > 0f)
                found.Add(new Shot { kind = Kind.Siege, at = box.Center, size = box.Size(aspect),
                                     score = 6f + attackers * (b.isOutpost ? 1.8f : 3.5f) });
            else if (!b.isConstructed)
                found.Add(new Shot { kind = Kind.Build, at = at, size = 13f, score = 5f });
        }

        // 감시탑 주인이 바뀌면 잠깐 보여 준다.
        if (Watchtower.Owner[0] != towerOwner)
        {
            towerOwner = Watchtower.Owner[0];
            if (towerOwner != Watchtower.NONE)
                moments.Add(new Moment { at = Watchtower.At(0), score = 25f, until = now + 3f });
        }

        bool mineOut = March(0, aspect, out var oneSide);
        bool theirsOut = March(1, aspect, out var otherSide);
        // 두 편의 병력이 마주 다가오면 부딪히기 전부터 둘을 한 화면에 담아 둔다.
        if (mineOut && theirsOut)
        {
            float apart = (oneSide - otherSide).magnitude;
            if (apart > NEAR && apart <= CLASH)
            {
                var pair = new Box(oneSide);
                pair.Add(otherSide);
                found.Add(new Shot { kind = Kind.Clash, at = pair.Center, size = pair.Size(aspect), score = 3.4f });
            }
        }
    }

    // 한 편에서 본진 밖으로 가장 많이 몰려 있는 병력
    private bool March(int side, float aspect, out Vector2 center)
    {
        center = Vector2.zero;
        string tag = side == 0 ? "Player" : "Enemy";
        Vector2 where = Vector2.zero;
        float most = 0f;
        foreach (var a in UnitController.activeUnits)
        {
            if (!Counts(a) || !a.CompareTag(tag) || UnitKinds.IsWorker(a.unitType)) continue;
            float sum = 0f;
            foreach (var b in UnitController.activeUnits)
                if (Counts(b) && b.CompareTag(tag) && !UnitKinds.IsWorker(b.unitType) &&
                    ((Vector2)(b.transform.position - a.transform.position)).sqrMagnitude <= 36f) sum += Weight(b);
            if (sum > most) { most = sum; where = a.transform.position; }
        }
        if (most < 6f) return false;
        var box = new Box(where);
        foreach (var u in UnitController.activeUnits)
            if (Counts(u) && u.CompareTag(tag) && !UnitKinds.IsWorker(u.unitType) &&
                ((Vector2)u.transform.position - where).sqrMagnitude <= NEAR * NEAR) box.Add(u.transform.position);
        // 방금 보여 준 편보다 다른 편을 조금 더 높게 친다.
        found.Add(new Shot { kind = Kind.March, side = side, at = box.Center, size = box.Size(aspect), score = side == lastSide ? 2f : 2.5f });
        center = box.Center;
        return true;
    }

    // 화면을 90도 돌려 보므로 화면 가로는 월드 y, 세로는 월드 x다.
    private struct Box
    {
        private Vector2 min, max;
        public Box(Vector2 p) { min = max = p; }
        public void Add(Vector2 p)
        {
            min = new Vector2(Mathf.Min(min.x, p.x), Mathf.Min(min.y, p.y));
            max = new Vector2(Mathf.Max(max.x, p.x), Mathf.Max(max.y, p.y));
        }
        public Vector2 Center => (min + max) * 0.5f;
        public float Size(float aspect) =>
            Mathf.Clamp(Mathf.Max((max.x - min.x) * 0.5f + 4f, ((max.y - min.y) * 0.5f + 5f) / aspect), MIN, MAX);
    }
}
