using UnityEngine;

// 분대 명령에 따른 이동
public partial class UnitController
{
    [System.NonSerialized] public int squadSlot = -1;

    [System.NonSerialized] public BaseController holdBase;
    [System.NonSerialized] public bool holding;           // 버티기에 묶인 병력
    [System.NonSerialized] public int botLane = -1;   // 적 봇이 공격할 때 지나는 갈래

    // 버티기: 분대 명령이면 정해 둔 거점으로, 갈래 버티기면 가장 가까운 아군 거점으로 가서 들어간다.
    private bool CheckLaneHold()
    {
        if (BotMate) return false;
        var order = SquadOrder();
        BaseController shelter = null;
        if (order != null && order.order == ArmySquads.Order.Hold) shelter = order.target;
        else
        {
            bool fighter = Soldier || (BotLed && !isDead && !IsStaticUnit && !UnitKinds.IsWorker(unitType));
            holdBase = fighter ? LaneHold.ShelterFor(this, holdBase) : null;
            holding = holdBase != null;
            shelter = holdBase;
        }
        if (shelter == null) return false;
        if (shelter.Sallying)
        {
            // 이길 만한 적: 사거리 안이면 평소처럼 싸우고, 아니면 다가간다.
            var foe = shelter.NearestInvader(this);
            if (foe == null || unitType == UnitType.Healer || Vector3.Distance(foe.transform.position, transform.position) <= attackRange) return false;
            RotateTowards(foe.transform.position);
            MoveToPosition(foe.transform.position);
            return true;
        }
        isAttackMoving = false;
        if (!TryEnterGarrison(shelter.transform.position, shelter.transform))
            MoveToHideInPoint(shelter.transform.position);
        return true;
    }

    // 전진 명령을 받은 병력인가. 사람은 분대·전체의 전진 명령, BOT은 분대 공격(총공격) 명령이 같은 뜻이다.
    public bool Advancing
    {
        get
        {
            if (isDead || IsStaticUnit || UnitKinds.IsWorker(unitType)) return false;
            var slot = SquadOrder();
            if (slot != null) return slot.order == ArmySquads.Order.Advance;
            var command = Commander;
            if (command != null)
                return !Rallying() && !command.retreating && !command.watching &&
                       (command.advancing && command.currentState != TacticalState.Siege || command.currentState == TacticalState.Attack);
            if (isAttackMoving) return true;
            if (!BotLed) return false;
            if (botSquad >= 0)
            {
                var task = BotSquads.Get(CompareTag("Enemy") ? 1 : 0, botSquad).task;
                if (task != BotSquads.Task.None) return task == BotSquads.Task.Attack;
            }
            return TeamBot.StateOf(tag) == TacticalState.Attack;
        }
    }

    // 이 유닛을 지휘하는 사람의 전체 명령. 봇이 지휘하는 적이면 null
    private TacticalCommandManager Commander =>
        mate ? MySeat?.command : CompareTag("Player") ? PlayerBot.AutoPlaying ? null : TacticalCommandManager.I : Versus.RivalHuman && CompareTag("Enemy") ? TacticalCommandManager.Of("Enemy") : null;

    // 전체 명령 대신 편의 봇이 움직이는 병력인가. 두 편이 같은 길을 탄다.
    private bool BotLed => CompareTag("Enemy") || CompareTag("Player") && PlayerBot.AutoPlaying;

    // 사람이 지휘하는 병력인가 (일꾼, 성채 유닛, 소환물 제외)
    private bool Soldier => mate ? !isDead && !isDecoy && !IsStaticUnit && !UnitKinds.IsDrone(unitType) && unitType != UnitType.Skeleton && !UnitKinds.IsWorker(unitType) && MySeat != null
        : ArmySquads.IsArmy(this) || Versus.RivalHuman && ArmySquads.IsArmy(this, "Enemy");

    public ProductionRally.Point MyRally => MySeat?.rally ?? ProductionRally.Of(CompareTag("Enemy") ? "Enemy" : "Player");
    public TacticalCommandManager CommandOf => mate && MySeat != null ? MySeat.command : TacticalCommandManager.Of(tag);
    public bool HeldByOrder => SquadOrder() is { order: ArmySquads.Order.Hold };

    // 이 유닛이 속한 분대 자리(명령이 없어도)
    private ArmySquads.Slot SquadData
    {
        get
        {
            if (squadSlot < 0 || squadSlot >= ArmySquads.COUNT) return null;
            if (mate) return MySeat?.slots[squadSlot];
            return CompareTag("Player") ? ArmySquads.Get(squadSlot) : Versus.RivalHuman ? ArmySquads.Get(squadSlot, "Enemy") : null;
        }
    }

    private ArmySquads.Slot SquadOrder()
    {
        var slot = SquadData;
        if (slot == null || slot.order == ArmySquads.Order.None) return null;
        // 버티던 거점이 부서졌으면 명령을 거둔다.
        if (slot.order == ArmySquads.Order.Hold && slot.target == null) { slot.order = ArmySquads.Order.None; return null; }
        return slot;
    }

    // 후퇴 명령을 받고 돌아가는 중인가(연구 효과용). BOT의 분대 후퇴도 사람의 후퇴 명령과 같다.
    private bool RetreatOrdered
    {
        get
        {
            if (IsRetreating()) return true;
            if (!BotLed || botSquad < 0 || SquadOrder() != null) return false;
            var squad = BotSquads.Get(CompareTag("Enemy") ? 1 : 0, botSquad);
            return squad.task == BotSquads.Task.Retreat && squad.target != null &&
                   Vector3.Distance(transform.position, squad.target.transform.position) > ArriveRange(squad.target.transform.position);
        }
    }

    // 후퇴 중에는 목적지에 거의 다 올 때까지 싸우지 않는다.
    private bool IsRetreating()
    {
        var slot = SquadOrder();
        if (slot != null) return slot.order == ArmySquads.Order.Retreat && Vector3.Distance(transform.position, slot.point) > ArriveRange(slot.point);
        var command = Commander;
        // "나를 지켜라!"에서 시작 자리까지의 후퇴는 호위로 돌아가라는 뜻이라, 싸움을 막지 않는다.
        return command != null && command.retreating && Soldier && !Rallying() && command.currentRallyPoint != null &&
               !(Protect.Active && command.currentRallyIndex == 0) &&
               Vector3.Distance(transform.position, command.currentRallyPoint.position) > ArriveRange(command.currentRallyPoint.position);
    }

    // 집결지가 정해지면 대기 병력은 전체 명령 대신 거기서 기다린다.
    private bool Rallying() => squadSlot < 0 && (MyRally.Target != null || MyRally.AtTower && CrossOpen) && Soldier;

    private bool DriveSquad()
    {
        if (Rallying())
        {
            if (MyRally.AtTower) MoveToTower(); else Guard(MyRally.Target);
            return true;
        }
        var slot = SquadOrder();
        if (slot == null) return false;

        // 거점에 거의 다 오면 진형을 풀고 각자 자리를 잡는다.
        // 연결 길이 닫히면(중앙 거점을 잃으면) 감시탑 명령은 거둔다.
        if (slot.order == ArmySquads.Order.Watch && !CrossOpen) { slot.order = ArmySquads.Order.None; return false; }
        if (!UnitKinds.IsWorker(unitType) && MarchInFormation(slot.point, slot.order)) return true;
        if (slot.order == ArmySquads.Order.Watch) { MoveToTower(); return true; }
        if (slot.order == ArmySquads.Order.Advance && !Obeying && EngageNearby()) return true;
        if (!IsRetreating() && !Obeying && DefendPost(slot.point)) return true;
        MoveToPost(slot.point);
        return true;
    }

    private BaseController OwnBaseAt(Vector3 point) =>
        BaseController.activeBases.Find(b => b != null && b.CompareTag(tag) && (b.transform.position - point).sqrMagnitude < 9f);

    // 도착으로 보는 거리. 아군 거점은 건물 둘레의 설 자리가 6보다 멀 수 있어 넉넉히 본다.
    // 6으로만 보면 제자리에 선 병력이 계속 "후퇴 중"이라 싸우지 않았다.
    private float ArriveRange(Vector3 point)
    {
        var post = OwnBaseAt(point);
        return post == null ? CommandPriority.ARRIVE : post.isOutpost ? 8f : 10f;
    }

    // 지키는 거점을 적이 치고 있으면 감지 범위 밖(건물 반대편)이라도 다가가 싸운다.
    private bool DefendPost(Vector3 point)
    {
        if (unitType == UnitType.Healer || UnitKinds.CannotAttack(unitType)) return false;
        var post = OwnBaseAt(point);
        if (post == null) return false;
        float reach = post.isOutpost ? 9f : 12f, near = float.MaxValue;
        UnitController best = null;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || u.CompareTag(tag) || u.isStealthed || u.IsStaticUnit || !CanHit(u) ||
                (u.transform.position - post.transform.position).sqrMagnitude > reach * reach || Walled(u.transform.position)) continue;
            float d = (u.transform.position - transform.position).sqrMagnitude;
            if (d < near) { near = d; best = u; }
        }
        if (best == null) return false;
        RotateTowards(best.transform.position);
        MoveToPosition(best.transform.position);
        return true;
    }

    // 감지 범위 안의 적에게 다가간다.
    private bool EngageNearby()
    {
        var target = FindEnemyInDetectRange();
        if (target == null) return false;
        RotateTowards(target.transform.position);
        MoveToPosition(target.transform.position);
        return true;
    }

    // 거점 자리에서 각자 설 곳. 아군 거점이면 수비 위치, 빈 자리나 적 거점이면 그 앞이다.
    private void MoveToPost(Vector3 point)
    {
        var post = BaseController.activeBases.Find(b => b != null && b.CompareTag(tag) && (b.transform.position - point).sqrMagnitude < 9f);
        if (post != null) { MoveToRallyPoint(post.transform); return; }
        Vector3 spot = point + new Vector3(randomOffsetX, (CompareTag("Player") ? -1f : 1f) * (isRangedUnit ? 3f : 1.5f), 0f);
        if ((spot - transform.position).sqrMagnitude <= 0.25f) StopMoving();
        else MoveToPosition(spot);
    }

    // 거점에서 대기하며 가까이 온 적만 상대한다.
    private void Guard(BaseController post)
    {
        if (Obeying || !EngageNearby() && !DefendPost(post.transform.position)) MoveToRallyPoint(post.transform);
    }
}
