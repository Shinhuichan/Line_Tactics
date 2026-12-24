using UnityEngine;

// 2대2 팀원 BOT의 병력. 플레이어나 기존 BOT의 명령을 받지 않고 팀원의 목적지를 따른다.
public partial class UnitController
{
    [System.NonSerialized] public bool mate;

    // 사람이 맡은 팀원 자리의 것(방장 PC). BOT이 맡았거나 대표의 유닛이면 null
    private Seats.State MySeat => mate ? Seats.Mate(tag) : null;
    private bool BotMate => mate && Seats.Mate(tag) == null;

    private bool MateBehave()
    {
        if (!BotMate || IsStaticUnit || UnitKinds.IsWorker(unitType)) return false;
        var owner = TeamMate.Of(tag);
        if (owner == null) return false;
        if (isAttackMoving) CancelAttackMove();
        bool support = unitType == UnitType.Healer || unitType == UnitType.FlagBearer || unitType == UnitType.Trumpeter || unitType == UnitType.Choir;
        if (!support)
        {
            var target = FindBestTarget();
            if (target != null)
            {
                RotateTowards(target.transform.position);
                Aim(target);
                AttemptAttack(target);
                StopMoving();
                return true;
            }
            var near = FindEnemyInDetectRange();
            if (near != null && !Walled(near.transform.position)) { MoveToPosition(near.transform.position); return true; }
        }
        Vector3 spot = owner.Goal + new Vector3(Mathf.Clamp(randomOffsetX, -2f, 2f), siegeRandomY * 3f, 0f);
        if ((spot - transform.position).sqrMagnitude <= 4f) StopMoving();
        else MoveToPosition(spot);
        return true;
    }
}
