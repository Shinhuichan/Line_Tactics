using System.Collections.Generic;
using UnityEngine;

// 상대·관전 화면의 전장: 받은 상태대로 거점과 유닛을 놓고, 받은 사이의 움직임을 부드럽게 잇는다.
public static class NetMirror
{
    private class Shown
    {
        public UnitController unit;
        public Vector3 from, to;
        public float angle, turn, passed;
        public BaseController inside;
        public bool here;
    }

    private const float LEAP = 6f, OVERRUN = 1.25f; // 이보다 멀면 순간 이동이다. 다음 것이 늦으면 조금 더 나아간다

    private static readonly Dictionary<int, Shown> units = new Dictionary<int, Shown>();
    private static readonly List<int> gone = new List<int>();
    private static float interval = NetSnapshot.EVERY, since;
    private static bool started;

    // 용암과 검기. 그림만 있고 피해는 주지 않는다(계산은 호스트가 한다).
    private class Effect { public Transform at; public Vector3 from, to; public bool here; }
    private static readonly Dictionary<int, Effect> props = new Dictionary<int, Effect>();
    private static GameObject lavaLook, waveLook;

    public static int Count => units.Count;

    public static void Reset()
    {
        units.Clear();
        props.Clear();
        interval = Versus.Watching ? NetSnapshot.EVERY * 2f : NetSnapshot.EVERY;
        since = 0f;
        started = false;
    }

    public static void Clock(float seconds)
    {
        SpawnManager.I.MirrorClock(seconds);
        if (GameManager.I != null) GameManager.I.MirrorClock(seconds);
        // 받는 간격을 재어 그만큼에 걸쳐 옮긴다. 전송이 들쭉날쭉해도 끊겨 보이지 않는다.
        if (started) interval = Mathf.Clamp(Mathf.Lerp(interval, since, 0.2f), NetSnapshot.EVERY * 0.8f, 0.6f);
        started = true;
        since = 0f;
        Versus.Heard();
    }

    // ───────── 거점 ─────────
    public static BaseController Base(int place, string team, bool castle)
    {
        var b = NetPlace.Base(place);
        if (b != null && b.CompareTag(team) && b.isOutpost != castle) return b;
        if (b != null) Raze(b); // 무너진 자리에 상대가 새로 지었다
        if (LaneMap.Team && castle && (place / 2 == 0 || place / 2 == 4)) return ConstructionManager.I.MirrorCastle(team, place % 2);
        var spot = NetPlace.Spot(place);
        return spot != null ? ConstructionManager.I.MirrorOutpost(spot, team) : null;
    }

    // 받은 목록에 없는 거점은 무너진 것이다.
    public static void Fallen(HashSet<int> standing)
    {
        foreach (var b in BaseController.activeBases.ToArray())
            if (b != null && !standing.Contains(NetPlace.Of(b.transform.position))) Raze(b);
    }

    private static void Raze(BaseController b)
    {
        foreach (var pair in units)
            if (pair.Value.inside == b) { b.MirrorLeave(pair.Value.unit); pair.Value.inside = null; }
        b.MirrorRaze();
    }

    // x, y = 자리, z = 남은 양. 없는 자리는 다 캔 것이다.
    public static void Nodes(List<Vector3> left)
    {
        foreach (var node in Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
        {
            int best = -1;
            float near = 0.5f;
            for (int i = 0; i < left.Count; i++)
            {
                float d = Vector2.Distance(node.transform.position, left[i]);
                if (d < near) { near = d; best = i; }
            }
            if (best >= 0) node.currentAmount = (int)left[best].z;
            else Object.Destroy(node.gameObject);
        }
    }

    // ───────── 유닛 ─────────
    public static void BeginUnits()
    {
        foreach (var s in units.Values) s.here = false;
    }

    public static UnitController Unit(int id, UnitType type, string team, Vector3 at, float angle, int inside)
    {
        if (units.TryGetValue(id, out var s) && (s.unit == null || s.unit.unitType != type || !s.unit.CompareTag(team)))
        {
            if (s.unit != null) Remove(s, false);
            units.Remove(id);
            s = null;
        }
        if (s == null)
        {
            var data = UnitKinds.IsWork(type) ? RoadWorks.DataByType(type) : type == UnitType.ArkWing ? Angelic.Wing : SpawnManager.I.GetUnitDataByType(type);
            var go = data != null && PoolManager.I != null ? PoolManager.I.Get(type) : null;
            var made = go != null ? go.GetComponent<UnitController>() : null;
            if (made == null) return null;
            go.transform.position = at;
            made.Initialize(data, team);
            made.netId = id;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            units[id] = s = new Shown { unit = made, from = at, to = at, angle = angle, turn = angle };
        }
        s.here = true;
        var home = inside >= 0 ? NetPlace.Base(inside) : null;
        if (home != s.inside)
        {
            if (s.inside != null) s.inside.MirrorLeave(s.unit);
            s.inside = home;
            if (home != null) home.GarrisonUnit(s.unit);
            s.from = s.to = at;
        }
        Vector3 now = s.unit.transform.position;
        s.from = (at - now).sqrMagnitude > LEAP * LEAP ? at : now;
        s.to = at;
        s.angle = s.unit.transform.rotation.eulerAngles.z;
        s.turn = angle;
        s.passed = 0f;
        return s.unit;
    }

    public static void BeginProps()
    {
        foreach (var p in props.Values) p.here = false;
    }

    public static void Prop(int id, bool lava, Vector3 at, float angle, Vector3 size)
    {
        if (!props.TryGetValue(id, out var p) || p.at == null)
        {
            var look = Look(lava);
            if (look == null) return;
            var made = Object.Instantiate(look, at, Quaternion.identity);
            foreach (var part in made.GetComponentsInChildren<MonoBehaviour>())
                if (part is LavaZoneController || part is ShockwaveProjectile) Object.Destroy(part);
            foreach (var body in made.GetComponentsInChildren<Collider2D>()) body.enabled = false;
            props[id] = p = new Effect { at = made.transform, from = at };
        }
        else p.from = p.at.position;
        p.here = true;
        p.to = at;
        p.at.rotation = Quaternion.Euler(0f, 0f, angle);
        p.at.localScale = size;
    }

    public static void EndProps()
    {
        gone.Clear();
        foreach (var pair in props)
            if (!pair.Value.here) gone.Add(pair.Key);
        foreach (int id in gone)
        {
            if (props[id].at != null) Object.Destroy(props[id].at.gameObject);
            props.Remove(id);
        }
    }

    // 같은 모양을 마법사와 창병의 프리팹에서 가져온다.
    private static GameObject Look(bool lava)
    {
        if (lava && lavaLook == null) lavaLook = Object.FindFirstObjectByType<MageAbility>(FindObjectsInactive.Include)?.lavaPrefab;
        if (!lava && waveLook == null) waveLook = Object.FindFirstObjectByType<SpearmanAbility>(FindObjectsInactive.Include)?.shockwavePrefab;
        return lava ? lavaLook : waveLook;
    }

    public static void EndUnits(HashSet<int> fallen)
    {
        gone.Clear();
        foreach (var pair in units)
            if (!pair.Value.here) gone.Add(pair.Key);
        foreach (int id in gone)
        {
            if (units[id].unit != null) Remove(units[id], fallen.Contains(id));
            units.Remove(id);
        }
        if (Versus.Watching) Squads();
    }

    private static void Remove(Shown s, bool fell)
    {
        if (s.inside != null) s.inside.garrisonedUnits.Remove(s.unit);
        s.unit.MirrorGone(fell);
    }

    // 관전 정보판에는 봇의 분대 세 자리가 있다. 사람의 분대 넷과 대기 병력 가운데 큰 셋을 번호 순서로 보여 주고, 나머지는 한 줄로 적는다.
    private static readonly int[,] rows = new int[2, BotSquads.COUNT];
    private static readonly string[] rest = { "", "" };
    private const int GROUPS = ArmySquads.COUNT + 1;

    private static string GroupName(int group) => group == ArmySquads.COUNT ? "대기 병력" : $"분대 {group + 1}";
    public static string SquadName(int team, int row) => GroupName(rows[team, row]);
    public static string Rest(int team) => rest[team];

    private static void Squads()
    {
        for (int t = 0; t < 2; t++)
        {
            string team = t == 1 ? "Enemy" : "Player";
            var sizes = new int[GROUPS];
            foreach (var u in UnitController.activeUnits)
                if (ArmySquads.IsArmy(u, team)) sizes[u.squadSlot < 0 ? ArmySquads.COUNT : u.squadSlot]++;
            var order = new List<int>();
            for (int i = 0; i < GROUPS; i++) order.Add(i);
            order.Sort((a, b) => sizes[a] != sizes[b] ? sizes[b].CompareTo(sizes[a]) : a.CompareTo(b));
            var shownGroups = order.GetRange(0, BotSquads.COUNT);
            shownGroups.Sort();
            rest[t] = "";
            foreach (int g in order)
                if (!shownGroups.Contains(g) && sizes[g] > 0) rest[t] += (rest[t].Length > 0 ? ", " : "") + $"{GroupName(g)} {sizes[g]}기";
            for (int row = 0; row < BotSquads.COUNT; row++)
            {
                int g = rows[t, row] = shownGroups[row];
                var shown = BotSquads.Get(t, row);
                shown.size = sizes[g];
                var slot = g < ArmySquads.COUNT ? ArmySquads.Get(g, team) : null;
                shown.lane = slot != null ? slot.lane : 0;
                var task = slot != null ? slot.order : ArmySquads.Order.None;
                shown.task = task == ArmySquads.Order.Advance ? BotSquads.Task.Attack : task == ArmySquads.Order.Retreat ? BotSquads.Task.Retreat
                           : task == ArmySquads.Order.Hold ? BotSquads.Task.Hold : task == ArmySquads.Order.Watch ? BotSquads.Task.Watch : BotSquads.Task.None;
                shown.target = slot == null || task == ArmySquads.Order.None ? null : task == ArmySquads.Order.Hold ? slot.target
                             : BaseController.activeBases.Find(b => b != null && Vector2.Distance(b.transform.position, slot.point) < 4f);
            }
            foreach (var u in UnitController.activeUnits)
                if (ArmySquads.IsArmy(u, team)) u.botSquad = shownGroups.IndexOf(u.squadSlot < 0 ? ArmySquads.COUNT : u.squadSlot);
        }
    }

    public static void Frame(float dt)
    {
        since += dt;
        float share = Mathf.Min(since / interval, OVERRUN);
        foreach (var p in props.Values)
            if (p.at != null) p.at.position = p.from + (p.to - p.from) * share;
        foreach (var s in units.Values)
        {
            if (s.unit == null || s.inside != null || s.unit.isDead) continue;
            s.passed += dt;
            float t = Mathf.Min(s.passed / interval, OVERRUN);
            s.unit.transform.position = s.from + (s.to - s.from) * t;
            s.unit.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(s.angle, s.turn, Mathf.Min(1f, t)));
        }
    }
}
