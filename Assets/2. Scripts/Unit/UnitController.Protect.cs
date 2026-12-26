using UnityEngine;

// "나를 지켜라!"에서 유닛이 따르는 것: 군주, 적 부대의 목표, 호위.
public partial class UnitController
{
    [System.NonSerialized] public bool monarch;
    [System.NonSerialized] public int protectRole = -1;   // 적 부대: Protect.CHASE, HARASS, ASSASSIN, BOSS
    [System.NonSerialized] public int protectSquad;       // 침공 분대 번호(0이면 분대 없음)
    [System.NonSerialized] public float protectSince;     // 분대가 나온 때
    [System.NonSerialized] public bool bodyguard;         // 처음에 받은 호위병(해골 부름 포함)만 군주를 따라다닌다
    [System.NonSerialized] public bool royal;             // 처음에 받은 호위대: 플레이어가 조종하지 못하고 늘 군주를 따른다
    [System.NonSerialized] public float protectPower = 1f; // 적의 체력과 공격 배수
    [System.NonSerialized] public float shelterBan;        // 이때까지 건물에 다시 숨지 못한다
    [System.NonSerialized] public bool bonus;            // 도전 과제의 BOT 혜택으로 받은 병력: 인구에 세지 않는다
    private bool protectScaled;

    private void ResetProtect()
    {
        if (protectScaled) { transform.localScale = defaultScale; protectScaled = false; }
        monarch = false;
        bonus = false;
        protectRole = -1;
        bodyguard = false;
        royal = false;
        protectPower = 1f;
        shelterBan = 0f;
    }

    // 군주와 대장은 크게 그려 알아보게 한다.
    public void Enlarge(float scale)
    {
        protectScaled = true;
        transform.localScale = Vector3.one * scale;
    }

    // 호위대(royal)는 늘, 해골 부름(bodyguard)은 명령이 없으면 군주를 따라다닌다. 생산한 병력은 평소처럼 거점 명령을 따른다.
    private bool Escorting()
    {
        if (royal) return Protect.Active && CompareTag("Player");
        if (!Protect.Active || !bodyguard || !CompareTag("Player") || !ArmySquads.IsArmy(this) || SquadOrder() != null || Rallying()) return false;
        var command = Commander;
        // 전체 명령으로 앞의 지점에 보냈으면 그 명령이 먼저다. 시작 자리로 후퇴시키면 다시 호위한다.
        return command == null || command.currentState == TacticalState.Defend && !command.watching && command.currentRallyIndex == 0;
    }

    // 호위 중에 맞서 싸울 적: 눈에 들어온 적, 없으면 군주 곁까지 온 적.
    private GameObject EscortFoe()
    {
        var king = Protect.I != null ? Protect.I.Monarch : null;
        if (king == null) return null;
        Vector3 at = king.transform.position;
        var near = FindEnemyInDetectRange();
        // 군주에게서 너무 멀어지면서까지 쫓지는 않는다.
        if (near != null && !Walled(near.transform.position) &&
            (Flat(near.transform.position, at) <= ESCORT_LEASH || Flat(transform.position, at) > ESCORT_LEASH)) return near;

        GameObject found = null;
        float best = float.MaxValue;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(enemyTag) || u.isStealthed || !CanHit(u)) continue;
            if (Flat(u.transform.position, at) > ESCORT_GUARD || Walled(u.transform.position)) continue;
            float d = Flat(u.transform.position, transform.position);
            if (d < best) { best = d; found = u.gameObject; }
        }
        return found;
    }

    private static float Flat(Vector3 a, Vector3 b) => ((Vector2)(a - b)).magnitude;
    private const float ESCORT_LEASH = 14f, ESCORT_GUARD = 9f;

    private void Escort(bool canFight)
    {
        var foe = canFight ? EscortFoe() : null;
        if (foe == null) { MoveToPosition(Protect.EscortSpot(this)); return; }
        RotateTowards(foe.transform.position);
        MoveToPosition(foe.transform.position);
    }

    // 군주는 명령을 받지 않고 정해진 곳으로 걷는다. 가는 길에 닿는 적은 친다.
    private void TickMonarch()
    {
        if (!Protect.Active) return;
        Vector3 goal = Protect.MonarchGoal;
        var target = FindBestTarget();
        if (target != null) { Aim(target); AttemptAttack(target); }
        if (((Vector2)(goal - transform.position)).sqrMagnitude > 1f) MoveToPosition(goal);
        // 머무는 자리에서 사거리 밖의 적에게 맞고만 있지 않게, 바로 곁의 적에게는 다가선다.
        else if (target == null && FindEnemyInDetectRange() is { } foe && Flat(foe.transform.position, goal) <= 5f) MoveToPosition(foe.transform.position);
        else
        {
            if (target != null) RotateTowards(target.transform.position);
            StopMoving();
        }
    }
}
