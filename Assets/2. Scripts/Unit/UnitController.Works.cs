using UnityEngine;

// 길목 건물의 동작과 목책에 막히는 이동
public partial class UnitController
{
    [System.NonSerialized] public RoadWorks.Segment roadWork;
    [System.NonSerialized] public float mendedAt = -10f; // 일꾼이 마지막으로 고친 때 (완료 알림)
    private float workAge;
    private UnitController blocker;
    private float blockedAt;
    private Vector3 blockedAlong;
    private Vector3 barrierFrom;
    private bool hasBarrierFrom;

    private float callTimer;

    public bool UnderConstruction => roadWork != null && workAge < RoadWorks.BUILD_SECONDS;

    public int BuildPercent => Mathf.Clamp(Mathf.FloorToInt(100f * workAge / RoadWorks.BUILD_SECONDS), 0, 99);
    // 보낸 일꾼이 아직 일하는 중인지, 방금까지 자리에서 짓고 있었는지
    public bool HasBuilder => Versus.Puppet ? mirroredBuilder : roadWork != null && roadWork.builder != null && roadWork.builder.gameObject.activeInHierarchy && roadWork.builder.Builds(this);
    public bool BeingBuilt => Time.time - builtAt < 0.3f;
    private float builtAt = -1f;
    public bool RecentlyHit => lastDamageTime > 0f && Time.time - lastDamageTime < 2f;

    // 일꾼이 공사 자리에서 일한 시간만큼 지어진다.
    public void Construct(float seconds)
    {
        if (!UnderConstruction) return;
        if (Practice.Active) seconds *= GameRules.LESSON_BUILD_SPEED;
        workAge += seconds;
        builtAt = Time.time;
        currentHP = Mathf.Min(maxHP, currentHP + maxHP * 0.7f / RoadWorks.BUILD_SECONDS * seconds);
        if (!UnderConstruction && Versus.Human(tag)) Versus.Cue(tag, Signals.Kind.Build, transform.position);
    }

    public void BeginWork(RoadWorks.Segment seg)
    {
        roadWork = seg;
        workAge = 0f;
        mendedAt = -10f;
        callTimer = 1f;
        builtAt = -1f;
        currentHP = maxHP * 0.3f;
    }

    public void CompleteWork()
    {
        workAge = RoadWorks.BUILD_SECONDS;
        currentHP = maxHP;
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
            // 일꾼이 와서 지어야 올라간다. 보낸 일꾼이 죽거나 다른 일을 받으면 다른 일꾼을 부른다.
            callTimer -= Time.deltaTime;
            if (callTimer <= 0f)
            {
                callTimer = 1f;
                var builder = roadWork.builder;
                if (builder == null || !builder.gameObject.activeInHierarchy || !builder.Builds(this)) RoadWorks.Call(roadWork, tag);
            }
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
                if (wall.unitType != UnitType.Palisade || wall.CompareTag(tag)) continue; // 완공 전에도 막는다
                Vector3 rel = p - seg.at, was = barrierFrom - seg.at;
                float s = rel.x * seg.along.x + rel.y * seg.along.y;
                float before = was.x * seg.along.x + was.y * seg.along.y;
                float ax = rel.x - seg.along.x * s, ay = rel.y - seg.along.y * s;
                if (ax * ax + ay * ay > 25f || Mathf.Abs(before) > 4f) continue;
                float side = before >= 0f ? 1f : -1f;
                if (s * side >= 0.59f) continue;
                p += seg.along * (side * 0.6f - s);
                transform.position = p;
                if (rb != null) rb.position = p; // 물리 갱신이 되돌리지 않게
                blocker = wall;
                blockedAlong = seg.along;
                blockedAt = Time.time;
            }
        barrierFrom = p;
        hasBarrierFrom = true;
    }

    // 막혔으면 사거리의 적을, 없으면 목책을 친다. 때릴 수 없는 병력은 그 앞에서 기다린다.
    // 멈춘 동안에는 다시 밀리지 않으므로 목책 곁에 있으면 잠시 막힌 것으로 본다. 그 뒤 한 번 다시 걸어 본다(명령이 바뀌었을 수 있다).
    private const float STUCK_HOLD = 1.5f, STUCK_NEAR = 1.2f;

    private bool BreakBarrier()
    {
        if (isFlyingUnit || blocker == null || blocker.isDead || !blocker.gameObject.activeInHierarchy || Time.time - blockedAt > STUCK_HOLD) return false;
        Vector3 off = transform.position - blocker.transform.position;
        if (Mathf.Abs(off.x * blockedAlong.x + off.y * blockedAlong.y) > STUCK_NEAR) return false;
        StopMoving();
        var foe = FindBestTarget();
        var target = foe != null ? foe : blocker.gameObject;
        RotateTowards(target.transform.position);
        AttemptAttack(target);
        return true;
    }
}
