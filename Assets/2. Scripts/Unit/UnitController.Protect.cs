using UnityEngine;

// "나를 지켜라!"에서 유닛이 따르는 것: 군주, 적 부대의 목표, 호위.
public partial class UnitController
{
    [System.NonSerialized] public bool monarch;
    [System.NonSerialized] public int protectRole = -1;   // 적 부대: Protect.CHASE, HARASS, ASSASSIN, BOSS
    [System.NonSerialized] public float protectPower = 1f; // 적의 체력과 공격 배수
    [System.NonSerialized] public float shelterBan;        // 이때까지 건물에 다시 숨지 못한다
    private bool protectScaled;

    private void ResetProtect()
    {
        if (protectScaled) { transform.localScale = Vector3.one; protectScaled = false; }
        monarch = false;
        protectRole = -1;
        protectPower = 1f;
        shelterBan = 0f;
    }

    // 군주와 대장은 크게 그려 알아보게 한다.
    public void Enlarge(float scale)
    {
        protectScaled = true;
        transform.localScale = Vector3.one * scale;
    }

    // 전진이나 버티기 명령이 없는 내 병력은 군주를 따라다닌다.
    private bool Escorting()
    {
        if (!Protect.Active || !CompareTag("Player") || !ArmySquads.IsArmy(this) || SquadOrder() != null || Rallying()) return false;
        var command = Commander;
        return command == null || command.currentState != TacticalState.Attack && command.currentState != TacticalState.Siege && !command.watching;
    }

    // 군주는 명령을 받지 않고 정해진 곳으로 걷는다. 가는 길에 닿는 적은 친다.
    private void TickMonarch()
    {
        if (!Protect.Active) return;
        Vector3 goal = Protect.MonarchGoal;
        var target = FindBestTarget();
        if (target != null) { Aim(target); AttemptAttack(target); }
        if (((Vector2)(goal - transform.position)).sqrMagnitude > 1f) MoveToPosition(goal);
        else
        {
            if (target != null) RotateTowards(target.transform.position);
            StopMoving();
        }
    }
}
