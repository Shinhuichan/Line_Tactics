using UnityEngine;

// 봇 분대의 명령에 따른 이동, 그리고 길 따라 걷기
public partial class UnitController
{
    [System.NonSerialized] public int botSquad = -1;
    [System.NonSerialized] public bool botTower; // 봇의 감시탑 분견대
    [System.NonSerialized] public Vector3? scoutPoint; // 안개 속을 살피러 가는 곳
    [System.NonSerialized] public float scoutUntil;

    // 지상 유닛이 target으로 갈 때 지금 향할 지점
    private Vector3 Route(Vector3 target)
    {
        if (isFlyingUnit) return target;
        bool cross = CrossOpen;
        target = RoadPath.Clamp(target, cross); // 갈 수 없는 곳은 가장 가까운 길 끝까지만
        int lane = botLane;
        var command = lane < 0 ? Commander : null;
        if (command != null) lane = command.currentLane;
        return RoadPath.Next(transform.position, target, lane == LaneMap.RIGHT ? 1 : -1, cross);
    }

    public bool CrossOpen => RoadPath.CrossOpen(tag);

    // 감시탑에 서는 자리. 길을 따라 옆으로 늘어선다.
    // 감시탑을 맡은 유닛은 탑 둘레에 들어온 적만 쫓는다. 그 밖의 적을 따라 다른 거점 쪽으로 가지 않는다.
    public const float TOWER_ZONE = 6f;

    private bool EngageAtTower()
    {
        var target = FindEnemyInDetectRange();
        if (target == null || ((Vector2)(target.transform.position - Watchtower.At(0))).sqrMagnitude > TOWER_ZONE * TOWER_ZONE) return false;
        RotateTowards(target.transform.position);
        MoveToPosition(target.transform.position);
        return true;
    }

    // 지금 감시탑에 있기로 한 유닛인가: 봇의 분견대, 감시탑 명령을 받은 분대, 감시탑 집결
    private bool OnTowerDuty()
    {
        if (!CrossOpen) return false;
        if (botTower) return true;
        var slot = SquadOrder();
        if (slot != null) return slot.order == ArmySquads.Order.Watch;
        var command = Commander;
        return Soldier && (Rallying() && MyRally.AtTower || command != null && command.watching && squadSlot < 0);
    }

    private bool StayAtTower()
    {
        if (!OnTowerDuty()) return false;
        MoveToTower();
        return true;
    }

    private void MoveToTower()
    {
        if (EngageAtTower()) return;
        // 거점처럼 정해진 자리에 선다. 연결 길은 위아래로 뚫려 있어 방패와 근접이 양 끝을, 원거리와 지원이 가운데를 맡는다.
        int row = FormationRow();
        float reach = row == 0 ? 2.8f : row == 1 ? 2.2f : row == 2 ? 1.2f : 0.4f;
        float end = Mathf.Abs(randomOffsetX * 7.3f) % 1f < 0.5f ? -1f : 1f;
        Vector3 spot = Watchtower.At(0) + new Vector3(end * reach, Mathf.Clamp(randomOffsetX, -1f, 1f), 0f);
        if ((spot - transform.position).sqrMagnitude <= 0.25f) StopMoving();
        else MoveToPosition(spot);
    }

    // 밀려나거나 지름길을 타도 지상 유닛은 길 밖에 서지 않는다.
    private void KeepOnRoad()
    {
        if (isFlyingUnit || IsStaticUnit) return;
        Vector3 at = transform.position;
        // 길이 닫혀도 이미 연결 길 위에 있는 유닛은 순간이동시키지 않고 걸어 나오게 한다.
        Vector3 on = RoadPath.Clamp(at, RoadPath.InCross(at) || CrossOpen);
        if (Protect.Active && CompareTag("Enemy")) on = Protect.KeepFromGate(on);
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

        // 감시탑 분견대는 일꾼 사냥에도 따라가지 않는다.
        if (botTower && RoadPath.CrossOpen(tag))
        {
            if (!MarchInFormation(Watchtower.At(0), ArmySquads.Order.Watch)) MoveToTower();
            return true;
        }

        if (squad.hunting && squad.task == BotSquads.Task.Attack)
        {
            var prey = NearestWorker(10f);
            if (prey != null) { MoveToPosition(prey.transform.position); return true; }
        }

        Vector3 goal = squad.target.transform.position;
        var march = squad.task == BotSquads.Task.Retreat ? ArmySquads.Order.Retreat :
                    squad.task == BotSquads.Task.Attack ? ArmySquads.Order.Advance : ArmySquads.Order.Hold;
        if (MarchInFormation(goal, march)) return true;

        if (squad.task == BotSquads.Task.Attack)
        {
            var near = FindEnemyInDetectRange();
            if (near != null) MoveToPosition(near.transform.position);
            else MoveToPosition(goal); // 정한 거점까지만 간다. 싸움은 범위 안의 적과.
            return true;
        }
        if (squad.task == BotSquads.Task.Retreat) MoveToRallyPoint(squad.target.transform);
        else Guard(squad.target);
        return true;
    }
}
