using System.Collections.Generic;
using UnityEngine;

// 정찰 수첩: 내 시야에 실제로 들어온 적만 적어 둔다. 본 적 없는 것은 한 줄도 나오지 않는다.
public static class Scouting
{
    public class Entry
    {
        public UnitData data;
        public UnitType type;
        public string name;
        public bool flying;
        public int most;      // 한 번에 가장 많이 본 수
        public float last;    // 마지막으로 본 시각(경기 시간)
        public Vector3 at;    // 마지막으로 본 자리
    }

    public static readonly List<Entry> Seen = new List<Entry>();
    private static readonly Dictionary<UnitType, int> now = new Dictionary<UnitType, int>();

    public static void Reset() => Seen.Clear();

    public static void Look(float time)
    {
        now.Clear();
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag("Enemy") || UnitKinds.IsWork(u.unitType) || UnitKinds.IsDrone(u.unitType) ||
                u.isStealthed || !FogOfWar.Sees(0, u.transform.position)) continue;
            now.TryGetValue(u.unitType, out int n);
            now[u.unitType] = ++n;
            var entry = Seen.Find(e => e.type == u.unitType);
            if (entry == null)
            {
                var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(u.unitType) : null;
                Seen.Add(entry = new Entry { type = u.unitType, data = data, name = data != null ? data.unitName : u.unitType.ToString() });
                entry.flying = u.isFlyingUnit;
            }
            entry.most = Mathf.Max(entry.most, n);
            entry.last = time;
            entry.at = u.transform.position;
        }
    }

    // 내 종족에서 공중을 공격할 수 있는 병사 이름
    public static string AntiAir(UnitRace race)
    {
        var names = new List<string>();
        var list = SpawnManager.I != null ? SpawnManager.I.UnitsOf(race) : null;
        if (list != null)
            foreach (var d in list)
            {
                if (d == null || UnitKinds.IsWorker(d.type) || d.type == UnitType.Skeleton) continue;
                string air = UnitKinds.AirText(d);
                if (air == "대공 가능" || air == "대공 전용") names.Add(d.unitName);
            }
        return string.Join(", ", names);
    }
}
