using UnityEngine;

// 거점으로 물러나 회복하기.
// 척후병은 피가 적으면 명령을 모두 두고 가장 가까운 거점에 들어가 버티고, 회복하면 돌아온다.
// 다른 병력은 중독·화상처럼 계속 피해를 주는 상태에서 피가 깎였고 거점이 가까울 때 잠깐 들어가 상태를 푼다.
public partial class UnitController
{
    public const float FLEE_AT = 0.3f, FLEE_BACK = 0.9f, FLEE_SPEED = 1.5f;
    public const float AILING_AT = 0.6f, AILING_REACH = 12f;
    public static int FleeTeams = 3; // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적
    public static int Flights;       // 모의 시험에서 센다

    [System.NonSerialized] public bool recovering;
    private BaseController refuge;

    private bool Dotted => isPoisoned || isBurning;

    // 거점에서 다시 나와도 되는지
    public bool RecoveryDone => unitType == UnitType.Skirmisher ? currentHP >= maxHP * FLEE_BACK && !HasAilment : !HasAilment;

    public void EndRecovery()
    {
        if (!recovering) return;
        recovering = false;
        refuge = null;
        if (unitType == UnitType.Skirmisher) SetMultipliers(1f, 1f, 1f);
    }

    // 물러나는 중이면 true. 다른 행동은 하지 않는다.
    private bool TickRecovery()
    {
        bool skirmisher = unitType == UnitType.Skirmisher;
        if (recovering && RecoveryDone) EndRecovery();
        // 맞고 있는 본진 곁에서는 물러나지 않고 지킨다.
        if (HomeStruck()) { EndRecovery(); return false; }
        if (!recovering)
        {
            if ((FleeTeams & (CompareTag("Player") ? 1 : 2)) == 0 || royal || IsStaticUnit || UnitKinds.IsDrone(unitType) || UnitKinds.IsWorker(unitType) || isDecoy) return false;
            bool hurt = skirmisher ? currentHP <= maxHP * FLEE_AT : Dotted && currentHP <= maxHP * AILING_AT && !Obeying;
            if (!hurt) return false;
            refuge = Refuge(skirmisher ? float.MaxValue : AILING_REACH);
            if (refuge == null) return false;
            recovering = true;
            Flights++;
            if (skirmisher) SetMultipliers(1f, FLEE_SPEED, 1f);
        }
        if (refuge == null || !refuge.isConstructed || !refuge.CompareTag(tag) || !refuge.gameObject.activeInHierarchy)
        {
            refuge = Refuge(float.MaxValue);
            if (refuge == null) { EndRecovery(); return false; }
        }
        isAttackMoving = false;
        if (!TryEnterGarrison(refuge.transform.position, refuge.transform, true))
            MoveToPosition(refuge.transform.position);
        return true;
    }

    private bool HomeStruck()
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.Struck && b.CompareTag(tag) && (b.transform.position - transform.position).sqrMagnitude < 196f) return true;
        return false;
    }

    // 가장 가까운 아군 거점. 적 목책에 막히지 않은 곳을 먼저 고른다.
    private BaseController Refuge(float reach)
    {
        BaseController best = null;
        float near = float.MaxValue;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag(tag)) continue;
            float d = Vector2.Distance(transform.position, b.transform.position);
            if (d > reach) continue;
            if (Walled(b.transform.position)) d += 1000f;
            if (d < near) { near = d; best = b; }
        }
        return best;
    }
}
