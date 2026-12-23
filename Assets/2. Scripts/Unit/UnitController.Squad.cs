using UnityEngine;

// 분대 명령에 따른 이동
public partial class UnitController
{
    [System.NonSerialized] public int squadSlot = -1;

    [System.NonSerialized] public int holdLane = -1;
    [System.NonSerialized] public int botLane = -1;   // 적 봇이 공격할 때 지나는 갈래

    // 방향별 버티기: 가장 가까운 아군 거점으로 가서 들어간다.
    private bool CheckLaneHold()
    {
        if (ArmySquads.IsArmy(this)) holdLane = LaneHold.Resolve(holdLane, transform.position.x);
        else if (CompareTag("Enemy") && !isDead && !IsStaticUnit && !UnitKinds.IsWorker(unitType))
            holdLane = StrategyDirector.Resolve(holdLane, transform.position.x);
        else return false;
        if (holdLane < 0) return false;
        BaseController shelter = FindNearestBase();
        if (shelter == null) return false;
        isAttackMoving = false;
        if (!TryEnterGarrison(shelter.transform.position, shelter.transform))
            MoveToHideInPoint(shelter.transform.position);
        return true;
    }

    private ArmySquads.Slot SquadOrder()
    {
        var slot = squadSlot >= 0 && CompareTag("Player") ? ArmySquads.Get(squadSlot) : null;
        if (slot == null || slot.order == ArmySquads.Order.None) return null;
        // 목적지 거점이 부서졌으면 명령을 거둔다.
        if (slot.order != ArmySquads.Order.Attack && slot.target == null) { slot.order = ArmySquads.Order.None; return null; }
        return slot;
    }

    // 후퇴 중에는 목적지에 거의 다 올 때까지 싸우지 않는다.
    private bool IsRetreating()
    {
        var slot = SquadOrder();
        return slot != null && slot.order == ArmySquads.Order.Retreat &&
               Vector3.Distance(transform.position, slot.target.transform.position) > 6f;
    }

    // 집결지가 정해지면 대기 병력은 전체 명령 대신 거기서 기다린다.
    private bool Rallying() => squadSlot < 0 && ProductionRally.Target != null && ArmySquads.IsArmy(this);

    private bool DriveSquad()
    {
        if (Rallying()) { Guard(ProductionRally.Target); return true; }
        var slot = SquadOrder();
        if (slot == null) return false;

        if (slot.order == ArmySquads.Order.Attack)
        {
            var target = NearestForSquad();
            if (target == null || !MarchInFormation(target.transform.position, slot.order)) MoveToEnemy();
            return true;
        }

        // 거점에 거의 다 오면 진형을 풀고 각자 자리를 잡는다.
        bool far = Vector3.Distance(transform.position, slot.target.transform.position) > 8f;
        if (slot.order == ArmySquads.Order.Move)
        {
            if (!far || !MarchInFormation(slot.target.transform.position, slot.order)) Guard(slot.target);
            return true;
        }

        if (!far || !MarchInFormation(slot.target.transform.position, slot.order)) MoveToRallyPoint(slot.target.transform);
        return true;
    }

    // 분대 전체가 같은 목표를 향하도록, 분대의 중심에서 가장 가까운 적을 고른다.
    private GameObject NearestForSquad()
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var u in activeUnits)
            if (u.squadSlot == squadSlot && ArmySquads.IsArmy(u)) { sum += u.transform.position; n++; }
        Vector3 center = n > 0 ? sum / n : transform.position;
        GameObject best = null;
        float bestDistance = float.MaxValue;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(enemyTag) || u.isStealthed || !CanHit(u)) continue;
            float d = (u.transform.position - center).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = u.gameObject; }
        }
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(targetBaseTag)) continue;
            float d = (b.transform.position - center).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = b.gameObject; }
        }
        return best;
    }

    // 거점에서 대기하며 가까이 온 적만 상대한다.
    private void Guard(BaseController post)
    {
        if (HasEnemyInDetectRange())
        {
            GameObject target = FindEnemyInDetectRange();
            if (target != null)
            {
                RotateTowards(target.transform.position);
                transform.Translate(Vector3.up * moveSpeed * Time.deltaTime);
            }
            return;
        }

        MoveToRallyPoint(post.transform);
    }
}
