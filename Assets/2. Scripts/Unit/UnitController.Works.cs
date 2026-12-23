using UnityEngine;

// 길목 건물의 동작과 목책에 막히는 이동
public partial class UnitController
{
    [System.NonSerialized] public RoadWorks.Segment roadWork;
    private float workAge;
    private UnitController blocker;
    private float blockedAt;
    private Vector3 barrierFrom;
    private bool hasBarrierFrom;

    public bool UnderConstruction => roadWork != null && workAge < RoadWorks.BUILD_SECONDS;

    public void BeginWork(RoadWorks.Segment seg)
    {
        roadWork = seg;
        workAge = 0f;
        currentHP = maxHP * 0.3f;
    }

    private void ResetWork()
    {
        roadWork = null;
        blocker = null;
        hasBarrierFrom = false;
    }

    private void TickWork()
    {
        if (UnderConstruction)
        {
            workAge += Time.deltaTime;
            currentHP = Mathf.Min(maxHP, currentHP + maxHP * 0.7f / RoadWorks.BUILD_SECONDS * Time.deltaTime);
            return;
        }
        if (currentHP < maxHP && Time.time - lastDamageTime > 8f) currentHP = Mathf.Min(maxHP, currentHP + maxHP * 0.01f * Time.deltaTime);
        if (unitType == UnitType.Turret)
        {
            var target = FindBestTarget();
            if (target != null) AttemptAttack(target);
        }
        else if (unitType == UnitType.Shrine)
        {
            foreach (var u in activeUnits)
                if (u != null && !u.isDead && u.unitRace == UnitRace.Angelic && !u.IsStaticUnit && u.CompareTag(tag) && u.currentShield < u.maxShield &&
                    Vector3.Distance(u.transform.position, transform.position) <= RoadWorks.SHRINE_RADIUS)
                    u.currentShield = Mathf.Min(u.maxShield, u.currentShield + RoadWorks.SHRINE_RATE * Time.deltaTime);
        }
    }

    // 적 목책이 있는 길목은 지상 유닛이 건너가지 못한다.
    private void Barrier()
    {
        if (isFlyingUnit || IsStaticUnit) return;
        Vector3 p = transform.position;
        if (hasBarrierFrom)
            foreach (var seg in RoadWorks.Segments)
            {
                if (!seg.Occupied) continue;
                var wall = seg.work;
                if (wall.unitType != UnitType.Palisade || wall.UnderConstruction || wall.CompareTag(tag)) continue;
                Vector3 rel = p - seg.at, was = barrierFrom - seg.at;
                float s = rel.x * seg.along.x + rel.y * seg.along.y;
                float before = was.x * seg.along.x + was.y * seg.along.y;
                float ax = rel.x - seg.along.x * s, ay = rel.y - seg.along.y * s;
                if (ax * ax + ay * ay > 25f || Mathf.Abs(before) > 4f) continue;
                float side = before >= 0f ? 1f : -1f;
                if (s * side >= 0.59f) continue;
                p += seg.along * (side * 0.6f - s);
                transform.position = p;
                blocker = wall;
                blockedAt = Time.time;
            }
        barrierFrom = p;
        hasBarrierFrom = true;
    }

    // 막혔으면 사거리의 적을, 없으면 목책을 친다.
    private bool BreakBarrier()
    {
        if (blocker == null || blocker.isDead || Time.time - blockedAt > 0.3f) return false;
        StopMoving();
        var foe = FindBestTarget();
        var target = foe != null ? foe : blocker.gameObject;
        RotateTowards(target.transform.position);
        AttemptAttack(target);
        return true;
    }
}
