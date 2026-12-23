using UnityEngine;

// 봇 분대의 명령에 따른 이동, 그리고 길 따라 걷기
public partial class UnitController
{
    [System.NonSerialized] public int botSquad = -1;
    [System.NonSerialized] public Vector3? scoutPoint; // 안개 속을 살피러 가는 곳
    [System.NonSerialized] public float scoutUntil;

    // 지상 유닛이 target으로 갈 때 지금 향할 지점
    private Vector3 Route(Vector3 target)
    {
        if (isFlyingUnit) return target;
        target = RoadPath.Clamp(target); // 갈 수 없는 곳은 가장 가까운 길 끝까지만
        int lane = botLane;
        if (lane < 0 && CompareTag("Player") && TacticalCommandManager.I != null) lane = TacticalCommandManager.I.currentLane;
        return RoadPath.Next(transform.position, target, lane == LaneMap.RIGHT ? 1 : -1);
    }

    // 밀려나거나 지름길을 타도 지상 유닛은 길 밖에 서지 않는다.
    private void KeepOnRoad()
    {
        if (isFlyingUnit || IsStaticUnit) return;
        Vector3 at = transform.position, on = RoadPath.Clamp(at);
        if (on.x != at.x || on.y != at.y) transform.position = on;
    }

    private UnitController NearestWorker(float range)
    {
        UnitController best = null;
        float near = range * range;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(enemyTag) || !UnitKinds.IsWorker(u.unitType) || !CanHit(u)) continue;
            float d = (u.transform.position - transform.position).sqrMagnitude;
            if (d < near) { near = d; best = u; }
        }
        return best;
    }

    private bool DriveBotSquad()
    {
        if (botSquad < 0 || !BotSquads.Enabled) return false;
        if (scoutPoint.HasValue)
        {
            if (Time.time > scoutUntil || Vector2.Distance(transform.position, scoutPoint.Value) < 4f) scoutPoint = null;
            else { MoveToPosition(scoutPoint.Value); return true; }
        }
        var squad = BotSquads.Get(CompareTag("Enemy") ? 1 : 0, botSquad);
        if (squad.task == BotSquads.Task.None || squad.target == null) return false;
        if (isAttackMoving) CancelAttackMove();

        if (squad.hunting && squad.task == BotSquads.Task.Attack)
        {
            var prey = NearestWorker(10f);
            if (prey != null) { MoveToPosition(prey.transform.position); return true; }
        }

        Vector3 goal = squad.target.transform.position;
        bool far = Vector3.Distance(transform.position, goal) > 8f;
        var march = squad.task == BotSquads.Task.Retreat ? ArmySquads.Order.Retreat :
                    squad.task == BotSquads.Task.Attack ? ArmySquads.Order.Attack : ArmySquads.Order.Move;
        if (far && MarchInFormation(goal, march)) return true;

        if (squad.task == BotSquads.Task.Attack)
        {
            var near = FindEnemyInDetectRange();
            if (near != null) MoveToPosition(near.transform.position);
            else if (far) MoveToPosition(goal);
            else MoveToEnemy();
            return true;
        }
        if (squad.task == BotSquads.Task.Retreat) MoveToRallyPoint(squad.target.transform);
        else Guard(squad.target);
        return true;
    }
}
