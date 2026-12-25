using UnityEngine;

// 유닛 실험실의 행동: 명령도 거점도 없이 가장 가까운 적을 찾아 전멸시킬 때까지 싸운다.
public partial class UnitController
{
    private void TickLab()
    {
        if (myAbility != null)
        {
            myAbility.OnUpdate();
            if (myAbility.IsBusy) { StopMoving(); return; }
        }
        if (IsStaticUnit) return;
        if (Lab.Holding) // 진형을 갖춘 채 상대를 마주 본다
        {
            RotateTowards(transform.position + (CompareTag("Enemy") ? Vector3.down : Vector3.up));
            StopMoving();
            return;
        }

        // 능력이 이동을 맡은 동안(주술병의 거리 조절, 주인을 따르는 해골병)에는 끼어들지 않는다. 같이 움직이면 제자리에서 떤다.
        if (isManualMove)
        {
            StopMoving();
            var near = FindBestTarget();
            if (near != null)
            {
                RotateTowards(near.transform.position);
                Aim(near);
                AttemptAttack(near);
            }
            return;
        }
        // 방패병은 앞줄이고, 주술병은 해골병을 데리고 나간다.
        if (unitType == UnitType.Shielder || unitType == UnitType.Necromancer) { LabAdvance(); return; }

        // 치유와 지원 유닛은 앞줄을 따라간다.
        if (unitType == UnitType.Healer || UnitKinds.CannotAttack(unitType))
        {
            var hurt = unitType == UnitType.Healer ? FindBestHealTarget() : null;
            var friend = hurt != null ? hurt.transform : Front();
            if (friend == null) { LabAdvance(); return; }
            if ((friend.position - transform.position).sqrMagnitude > 4f) MoveToPosition(friend.position);
            else StopMoving();
            return;
        }

        var target = FindBestTarget();
        if (target != null)
        {
            RotateTowards(target.transform.position);
            Aim(target);
            AttemptAttack(target);
            StopMoving();
            return;
        }
        LabAdvance();
    }

    private void LabAdvance()
    {
        var foe = NearestFoe(transform.position, true);
        if (foe != null) MoveToPosition(foe.transform.position);
        else StopMoving();
    }

    private UnitController NearestFoe(Vector3 from, bool reachable)
    {
        UnitController best = null;
        float near = float.MaxValue;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || u.isStealthed || u.CompareTag(tag) || reachable && !UnitKinds.CannotAttack(unitType) && !CanHit(u)) continue;
            float d = (u.transform.position - from).sqrMagnitude;
            if (d < near) { near = d; best = u; }
        }
        return best;
    }

    // 싸우는 아군 가운데 적에게 가장 가까운 유닛
    private Transform Front()
    {
        Transform best = null;
        float near = float.MaxValue;
        foreach (var u in activeUnits)
        {
            if (u == null || u == this || u.isDead || !u.CompareTag(tag) || u.unitType == UnitType.Healer || UnitKinds.CannotAttack(u.unitType)) continue;
            var foe = NearestFoe(u.transform.position, false);
            if (foe == null) return u.transform;
            float d = (foe.transform.position - u.transform.position).sqrMagnitude;
            if (d < near) { near = d; best = u.transform; }
        }
        return best;
    }
}
