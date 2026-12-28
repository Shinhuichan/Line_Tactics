using UnityEngine;

public enum WorkerState
{
    Idle,           
    MovingToResource, 
    Mining,         
    ReturningToBase,
    Attack,
    Building,
    Repairing
}

public class WorkerAbility : UnitAbility
{
    [Header("노동자 상태")]
    public WorkerState currentState = WorkerState.Idle;
    public ResourceType targetResourceType = ResourceType.Iron;

    [Header("소속 관리")]
    public BaseController assignedBase; 
    [System.NonSerialized] public int job; // 사람이 칸에 놓아 맡긴 일: 0 거점 명령대로, 1 철, 2 기름
    private BaseTask Order => job == 1 ? BaseTask.Iron : job == 2 ? BaseTask.Oil : assignedBase.currentTask;

    // 일꾼 창의 어느 칸에 세는가: 1 철, 2 기름, 3 수리
    public int Doing =>
        currentState == WorkerState.Repairing ? 3 :
        currentState == WorkerState.MovingToResource || currentState == WorkerState.Mining || currentState == WorkerState.ReturningToBase
            ? (targetResourceType == ResourceType.Oil ? 2 : 1)
            : assignedBase != null && Order == BaseTask.Oil ? 2 : 1;

    [Header("채집 설정")]
    public float miningDuration = 0.5f; 
    public int ironMiningPower = 5; 
    public int oilMiningPower = 3; 

    [Header("능력치")]
    public int currentMaxCapacity; 
    public float interactionRange = 1.5f; 

    [Header("상태 정보")]
    public int currentLoad = 0; 
    private float miningTimer = 0f;
    private Transform targetNodeTransform; 
    private ResourceNode targetNodeScript; 

    [SerializeField]
    private ResourceType heldResourceType; 
    
    private ResourceType? pendingResourceType = null;

    public BaseController targetConstructionSite;

    // 수리 관련
    private BaseController targetRepairBase;
    private float repairTimer = 0f;
    private const float REPAIR_DURATION = 0.5f; 
    private const float REPAIR_AMOUNT = 50f;

    // 상태 복구용
    private WorkerState savedStateBeforeSiege;      
    private ResourceType savedResourceBeforeSiege;  
    private bool wasSiegeMode = false;
    private WorkerState lastState = WorkerState.Idle;
    // 실제로 짓거나 고친 마지막 때. 현장으로 가는 도중에 잠깐 멈춰도 망치질로 보이지 않게 그림이 본다.
    private float workedAt = -10f;
    private Vector3 restedAt;
    private float restedFrom;
    public bool Hammering
    {
        get
        {
            if (!Versus.Puppet) return Time.time - workedAt < 0.25f;
            // 손님 화면에는 호스트의 공사 시각이 오지 않으므로, 한자리에 잠시 서 있으면 일하는 것으로 본다.
            if ((transform.position - restedAt).sqrMagnitude > 0.01f) { restedAt = transform.position; restedFrom = Time.time; }
            return Time.time - restedFrom > 0.6f;
        }
    }

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
        currentState = WorkerState.Idle;
        currentLoad = 0;
        job = 0;
        pendingResourceType = null;
        targetConstructionSite = null;
        EndRoadJob();
        shelter = defending = null;
        ordered = false;
        militiaUntil = militiaReady = 0f;
        currentMaxCapacity = 10; 

        FindAndJoinNearestBase();
    }

    void FindAndJoinNearestBase()
    {
        BaseController[] bases = FindObjectsByType<BaseController>(FindObjectsSortMode.None);
        BaseController bestBase = null;
        float minDst = Mathf.Infinity;

        foreach(var b in bases)
        {
            if (!b.CompareTag(owner.tag)) continue;
            if (!b.isConstructed) continue; 

            float d = Vector3.Distance(transform.position, b.transform.position);
            if(d < minDst)
            {
                minDst = d;
                bestBase = b;
            }
        }

        // 생산 집결지를 거점으로 정해 두었으면 새 일꾼은 그곳에서 일한다.
        var rally = owner.MyRally.Target;
        if (rally != null && rally.isConstructed && rally.CompareTag(owner.tag) &&
            (rally.HasIronNear || rally.HasOilNear))
            bestBase = rally;

        // 사람이 뽑은 일꾼은 대기 칸에서 기다린다. 생산 집결지를 거점으로 정해 두었으면 그곳에서 일한다.
        if (bestBase != rally && WorkerPost.StartsWaiting(owner)) bestBase = null;

        if (bestBase != null)
        {
            JoinBase(bestBase);
            // 초기 생성 시 기지 태세 따름
            AutoMineFromBaseTask(bestBase);
        }
        else
        {
            assignedBase = null;
            SetStateToIdle();
        }
        
        if (WorkerDashboardManager.I != null) 
            WorkerDashboardManager.I.RebuildSlotList(); 
    }

    // 🤖 [신규] 기지 명령에 따라 자동 채굴 시작
    void AutoMineFromBaseTask(BaseController baseCtrl)
    {
        switch (job == 1 ? BaseTask.Iron : job == 2 ? BaseTask.Oil : baseCtrl.currentTask)
        {
            case BaseTask.Iron: SetStateToMine(ResourceType.Iron); break;
            case BaseTask.Oil: SetStateToMine(ResourceType.Oil); break;
            default: SetStateToIdle(); break;
        }
    }

    void JoinBase(BaseController baseCtrl)
    {
        assignedBase = baseCtrl;
        if (!baseCtrl.assignedWorkers.Contains(this))
        {
            baseCtrl.assignedWorkers.Add(this);
        }
    }

    // 일꾼 목록. 화면을 그릴 때마다 전체를 다시 찾지 않으려고 둔다.
    public static readonly System.Collections.Generic.List<WorkerAbility> All = new System.Collections.Generic.List<WorkerAbility>();

    void OnEnable()
    {
        All.Add(this);
        if (UpgradeManager.I != null)
            UpgradeManager.I.OnUpgradeCompleted += OnWorkerUpgradeHandler;
    }

    void OnDisable()
    {
        All.Remove(this);
        if (UpgradeManager.I != null)
            UpgradeManager.I.OnUpgradeCompleted -= OnWorkerUpgradeHandler;
    }

    private void OnWorkerUpgradeHandler(string teamTag)
    {
        if (gameObject.CompareTag(teamTag)) RecalculateWorkerStats();
    }

    public override bool OnDie()
    {
        if (assignedBase != null)
        {
            if (assignedBase.assignedWorkers.Contains(this))
            {
                assignedBase.assignedWorkers.Remove(this);
            }
        }
        targetConstructionSite = null;
        EndRoadJob();
        currentState = WorkerState.Idle;
        return false; 
    }

    public void RecalculateWorkerStats()
    {
        if (UpgradeManager.I == null) return;

        int ironCap = 15;
        int oilCap = 5;
        string myTag = gameObject.tag;

        if (UpgradeManager.I.IsAbilityActive("MINING_2", myTag))
        {
            ironCap = 30;
            oilCap = 10;
        }
        else if (UpgradeManager.I.IsAbilityActive("MINING_1", myTag))
        {
            ironCap = 24;
            oilCap = 8;
        }

        UpdateCurrentCapacity(ironCap, oilCap);
    }

    void UpdateCurrentCapacity(int ironCap, int oilCap)
    {
        ResourceType typeToCheck = (currentLoad > 0) ? heldResourceType : targetResourceType;
        if (typeToCheck == ResourceType.Iron) currentMaxCapacity = ironCap;
        else currentMaxCapacity = oilCap;
    }

    // 버티기와 방어(Game/WorkerShelter.cs)
    [System.NonSerialized] public BaseController shelter, defending;
    private bool ordered, minedBefore; // 싸우는 중에 다른 명령을 받았는가, 싸우기 전에 캐고 있었는가

    // 밀리는 거점의 일꾼은 맞서 싸운다. 그사이에 받은 명령이 있으면 그 명령을 따르고 이번 싸움에는 다시 나서지 않는다.
    public void Defend(BaseController home)
    {
        if (ordered || owner.squadSlot >= 0) return;
        if (defending != null)
        {
            if (!StillDefending || assignedBase != defending) { ordered = true; defending = null; }
            return;
        }
        if (currentState == WorkerState.Repairing && !autoRepair) return; // 명령받은 수리
        StopRepair();
        minedBefore = currentState == WorkerState.MovingToResource || currentState == WorkerState.Mining || currentState == WorkerState.ReturningToBase;
        EndRoadJob();
        defending = home;
        pendingResourceType = null;
        currentState = WorkerState.Attack;
        owner.isManualMove = true;
        owner.StopMoving();
        if (Time.time >= militiaReady && UnitController.Researched("MILITIA", owner.tag))
        {
            militiaUntil = Time.time + 20f;
            militiaReady = Time.time + 60f;
            owner.Militia(true);
        }
    }

    private float militiaUntil, militiaReady;

    private bool StillDefending => currentState == WorkerState.Attack && owner.isManualMove && owner.squadSlot < 0;

    // 싸움이 끝나면 하던 일로 돌아간다. over 는 거점의 위험이 지나갔는가.
    public void StandDown(bool over)
    {
        if (over) ordered = false;
        if (defending == null) return;
        bool mine = StillDefending;
        defending = null;
        if (!mine) return;
        currentState = WorkerState.Idle;
        owner.StopMoving();
        if (minedBefore) SetStateToMine(targetResourceType);
    }

    private void Fight()
    {
        var foe = WorkerShelter.Foe(defending, owner);
        Vector3 goal = foe != null ? foe.transform.position : defending.transform.position;
        float stop = foe != null ? 0.8f : 4f;
        if ((transform.position - goal).sqrMagnitude > stop * stop) MoveTowards(goal);
    }

    // 들어갈 거점으로 걸어가서 안으로 숨는다. 나오면 하던 일을 다시 한다.
    private void ProcessShelter()
    {
        owner.isManualMove = true;
        if (Vector3.Distance(transform.position, shelter.transform.position) > 1.6f) { MoveTowards(shelter.transform.position); return; }
        currentState = WorkerState.Idle;
        shelter.GarrisonUnit(owner);
    }

    public override void OnUpdate()
    {
        if (militiaUntil > 0f && Time.time >= militiaUntil) { militiaUntil = 0f; owner.Militia(false); }
        if (shelter != null && currentState != WorkerState.Building) { ProcessShelter(); return; }
        switch (currentState)
        {
            case WorkerState.Idle:
                if (owner.squadSlot >= 0) { SetStateToAttack(); break; }
                if (WalkToPost()) break;
                ResumeWork();
                break;
            case WorkerState.MovingToResource:
                ProcessMoveToResource();
                break;
            case WorkerState.Mining:
                ProcessMining();
                break;
            case WorkerState.ReturningToBase:
                ProcessReturnToBase(); 
                break;
            case WorkerState.Building:
                ProcessBuilding();
                break;
            case WorkerState.Repairing:
                ProcessRepairing();
                break;
            case WorkerState.Attack:
                if (owner.squadSlot >= 0) WhileEnlisted();
                else if (defending != null && defending.gameObject.activeInHierarchy) Fight();
                break;
        }
    }

    private float resumeTimer, idleTimer;
    private Vector3 idleAt;

    // 배정받은 거점에 할 일이 없어도 거점까지는 간다. "나를 지켜라!"의 대기 일꾼은 시작 거점에 모인다.
    private bool WalkToPost()
    {
        if (owner.mate || !WorkerPost.Manual(owner.tag)) return false;
        Vector3 post;
        if (assignedBase != null) post = assignedBase.transform.position;
        else if (Protect.Active && Protect.Home(owner.tag) is { } home) post = home.transform.position;
        else return false;
        bool mines = assignedBase != null && Order != BaseTask.Idle &&
                     (assignedBase.HasIronNear || assignedBase.HasOilNear);
        if (mines || (transform.position - post).sqrMagnitude < 12f) return false;
        MoveTowards(post);
        return true;
    }

    // 분대의 일꾼: 잠시 한자리에 서 있으면 수리할 것을 찾는다.
    private void WhileEnlisted()
    {
        if ((transform.position - idleAt).sqrMagnitude > 0.04f) { idleAt = transform.position; idleTimer = 0f; return; }
        idleTimer += Time.deltaTime;
        if (idleTimer < 2f) return;
        idleTimer = 0f;
        WorkerPost.TryRepair(this);
    }

    // 사람이 다루는 일꾼인가. 사람 편의 BOT 팀원 일꾼은 아니다.
    private bool HandLed => WorkerPost.Manual(owner.tag) && (!owner.mate || Seats.Mate(owner.tag) != null);

    // 캐던 자원이 거점에서 바닥났는가.
    private bool RanOut(ResourceType type) =>
        defending == null && assignedBase != null && assignedBase.isConstructed &&
        SpawnManager.I != null && SpawnManager.I.MatchSeconds > 3f && assignedBase.Exhausted(type);

    // 거점의 자원이 바닥나면 같은 자원을 찾아간다. 어디에도 없으면 다른 자원을 캐고, 그것도 없으면 일을 놓는다.
    private void MoveOn(ResourceType type)
    {
        if (job == 0) job = type == ResourceType.Oil ? 2 : 1;
        if (Relocate(type)) return;
        var other = type == ResourceType.Iron ? ResourceType.Oil : ResourceType.Iron;
        if (!assignedBase.Exhausted(other)) { job = other == ResourceType.Oil ? 2 : 1; SetStateToMine(other); }
        else if (HandLed) LeavePost();
        else SetStateToIdle();
    }

    // 먼저 그 자원이 있는 다른 내 거점에서 새로 일하고, 없으면 지금 거점에 남아 가장 가까운 자원까지 가서 캐 온다.
    private bool Relocate(ResourceType type)
    {
        Vector3 from = assignedBase.transform.position;
        BaseController home = null;
        float near = float.MaxValue;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || b == assignedBase || !b.isConstructed || !b.CompareTag(owner.tag) || TeamMate.Owns(b) != owner.mate ||
                !b.gameObject.activeInHierarchy || b.GetAvailableResource(type) == null) continue;
            float d = (b.transform.position - from).sqrMagnitude;
            if (d < near) { near = d; home = b; }
        }
        if (home != null) { TransferBase(home); SetStateToMine(type); return true; }

        ResourceNode best = null;
        near = float.MaxValue;
        foreach (var node in FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
        {
            if (node.resourceType != type || node.currentAmount <= 0 || Hostile(node.transform.position)) continue;
            float d = (node.transform.position - from).sqrMagnitude;
            if (d < near) { near = d; best = node; }
        }
        if (best == null) return false;
        targetResourceType = type;
        SetTargetNode(best);
        currentState = WorkerState.MovingToResource;
        owner.isManualMove = true;
        RecalculateWorkerStats();
        return true;
    }

    // 적 거점이 끼고 있는 자원
    private bool Hostile(Vector3 at)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && !b.CompareTag(owner.tag) && (b.transform.position - at).sqrMagnitude < b.resourceScanRange * b.resourceScanRange) return true;
        return false;
    }

    // 대기열로 돌아간다.
    private void LeavePost()
    {
        assignedBase.assignedWorkers.Remove(this);
        assignedBase = null;
        job = 0;
        lent = false;
        pendingResourceType = null;
        SetStateToIdle();
    }

    // 소속 거점이 채굴 중인데 손을 놓고 있으면 다시 일하러 간다.
    private void ResumeWork()
    {
        resumeTimer += Time.deltaTime;
        if (resumeTimer < 1f) return;
        resumeTimer = 0f;
        if (assignedBase == null || !assignedBase.isConstructed || Order == BaseTask.Idle) return;

        ResourceType wanted = Order == BaseTask.Oil ? ResourceType.Oil : ResourceType.Iron;
        ResourceType other = wanted == ResourceType.Iron ? ResourceType.Oil : ResourceType.Iron;
        if (RanOut(wanted)) { MoveOn(wanted); return; }
        if (assignedBase.GetAvailableResource(wanted) != null) SetStateToMine(wanted);
        else if (assignedBase.GetAvailableResource(other) != null) SetStateToMine(other);
    }

    // 수리는 휴머닉만 한다. 데모닉 건물은 스스로 낫고, 엔젤릭은 보호막이 다시 찬다.
    public bool CanRepair => owner != null && owner.unitType == UnitKinds.Worker(UnitRace.Humanic);
    public BaseController RepairSite => currentState == WorkerState.Repairing && mendWork == null ? targetConstructionSite : null;
    public UnitController MendWork => currentState == WorkerState.Repairing ? mendWork : null;
    public BaseController RepairHome => currentState == WorkerState.Repairing ? repairHome : null;
    private BaseController repairHome; // 수리 명령을 받은 거점: 거점부터, 그다음 인접한 길목 건물
    [System.NonSerialized] public bool autoRepair; // 자동 수리로 보낸 일이면 위험할 때 스스로 물린다.
    private UnitController mendWork;

    public void StopRepair()
    {
        if (currentState != WorkerState.Repairing) return;
        targetConstructionSite = null;
        mendWork = null;
        repairHome = null;
        autoRepair = false;
        currentState = WorkerState.Idle;
        owner.isManualMove = false;
        if (owner.squadSlot >= 0) SetStateToAttack();
        else if (assignedBase != null) AutoMineFromBaseTask(assignedBase);
    }

    public void SetStateToRepair(BaseController baseTarget)
    {
        if (baseTarget == null || !CanRepair) return;

        EndRoadJob();
        mendWork = null;
        autoRepair = false;
        repairHome = baseTarget;
        targetConstructionSite = baseTarget.currentHP < baseTarget.maxHP ? baseTarget : null; 
        currentState = WorkerState.Repairing;
        owner.isManualMove = true; 
    }

    // 수리 명령은 거점을 먼저 고치고, 이어서 그 거점에 붙은 길목 건물을 적에게 가까운 것부터 고친다.
    void ProcessRepairing()
    {
        bool baseDone = targetConstructionSite == null || !targetConstructionSite.gameObject.activeInHierarchy ||
                        targetConstructionSite.currentHP >= targetConstructionSite.maxHP;
        bool wallDone = mendWork == null || mendWork.isDead || !mendWork.gameObject.activeSelf || mendWork.roadWork == null ||
                        mendWork.currentHP >= mendWork.maxHP;
        // 길목 건물을 고치는 중에 거점이 다시 상하면 거점으로 돌아간다.
        bool homeFirst = mendWork != null && repairHome != null && repairHome.gameObject.activeInHierarchy &&
                         repairHome.maxHP - repairHome.currentHP >= 50f && !repairHome.IsBeingRepaired;
        if ((baseDone && wallDone) || homeFirst)
        {
            if (!RepairCare.Next(repairHome, this, out var site, out var wall)) { StopRepair(); return; }
            targetConstructionSite = site;
            mendWork = wall;
        }

        if (mendWork != null)
        {
            if (Vector3.Distance(transform.position, mendWork.transform.position) > 1.8f) MoveTowards(mendWork.transform.position);
            else
            {
                owner.StopMoving();
                workedAt = Time.time;
                float had = mendWork.currentHP;
                mendWork.Heal(MEND_RATE * Time.deltaTime, false);
                mendWork.mendedAt = Time.time;
                MatchStats.Of(owner.tag).repaired += Mathf.Max(0f, mendWork.currentHP - had);
            }
            return;
        }

        if (targetConstructionSite == null) return;
        float dist = Vector3.Distance(transform.position, targetConstructionSite.transform.position);
        
        if (dist > interactionRange)
        {
            MoveTowards(targetConstructionSite.transform.position);
        }
        else
        {
            workedAt = Time.time;
            float repairAmount = 100f * Time.deltaTime;
            float before = targetConstructionSite.currentHP;
            targetConstructionSite.Repair(repairAmount);
            MatchStats.Of(owner.tag).repaired += Mathf.Max(0f, targetConstructionSite.currentHP - before);
            targetConstructionSite.workerRepairAt = Time.time;
        }
    }

    void ProcessMoveToResource()
    {
        if (targetNodeTransform == null)
        {
            if (assignedBase != null) FindResourceNearBase(assignedBase);
            else FindNearestResourceGlobal();

            if (targetNodeTransform == null)
            {
                // 🔄 [신규] 이동하려는데 자원이 없으면 여기서도 스마트 이주 체크 가능
                CheckSmartMigrationOrIdle(); 
                return;
            }
        }

        float distToEdge = GetDistanceToTargetEdge(targetNodeTransform);

        if (distToEdge <= interactionRange)
        {
            currentState = WorkerState.Mining;
            miningTimer = 0f;
        }
        else
        {
            MoveTowards(targetNodeTransform.position);
        }
    }

    // 🌟 [수정] 전역 검색 (fallback용)
    void FindNearestResourceGlobal()
    {
        ResourceNode[] allNodes = FindObjectsByType<ResourceNode>(FindObjectsSortMode.None);
        float closestDist = Mathf.Infinity;
        ResourceNode bestNode = null;

        foreach (var node in allNodes)
        {
            if (node.resourceType == targetResourceType && node.currentAmount > 0)
            {
                float d = Vector3.Distance(transform.position, node.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    bestNode = node;
                }
            }
        }
        SetTargetNode(bestNode);
    }

    void FindResourceNearBase(BaseController baseCtrl)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(baseCtrl.transform.position, baseCtrl.resourceScanRange);
        float closestDist = Mathf.Infinity;
        ResourceNode bestNode = null;

        foreach (var hit in hits)
        {
            ResourceNode node = hit.GetComponent<ResourceNode>();
            if (node != null && node.resourceType == targetResourceType && node.currentAmount > 0)
            {
                float d = Vector3.Distance(transform.position, node.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    bestNode = node;
                }
            }
        }
        SetTargetNode(bestNode);
    }

    void SetTargetNode(ResourceNode node)
    {
        if (node != null)
        {
            targetNodeTransform = node.transform;
            targetNodeScript = node;
        }
        else
        {
            targetNodeTransform = null;
            targetNodeScript = null;
        }
    }

    void ProcessReturnToBase()
    {
        BaseController targetBase = (assignedBase != null && assignedBase.isConstructed) ? assignedBase : FindNearestBase();

        if (targetBase == null) return;

        float dist = GetDistanceToTargetEdge(targetBase.transform);
        if (dist > interactionRange)
        {
            MoveTowards(targetBase.transform.position);
        }
        else
        {
            DepositResource();
        }
    }

    BaseController FindNearestBase()
    {
        BaseController[] bases = FindObjectsByType<BaseController>(FindObjectsSortMode.None);
        BaseController bestBase = null;
        float minDst = Mathf.Infinity;

        foreach (var b in bases)
        {
            if (!b.CompareTag(owner.gameObject.tag)) continue;
            if (!b.isConstructed) continue; 

            float dst = GetDistanceToTargetEdge(b.transform);
            if (dst < minDst)
            {
                minDst = dst;
                bestBase = b;
            }
        }
        return bestBase;
    }

    float GetDistanceToTargetEdge(Transform target)
    {
        if (target == null) return Mathf.Infinity;
        Collider2D targetCol = target.GetComponent<Collider2D>();
        if (targetCol != null)
        {
            Vector3 closestPoint = targetCol.ClosestPoint(transform.position);
            return Vector3.Distance(transform.position, closestPoint);
        }
        return Vector3.Distance(transform.position, target.position);
    }

    void ProcessMining()
    {
        // 자원이 고갈되거나 사라진 경우
        if (targetNodeScript == null || targetNodeScript.currentAmount <= 0) 
        {
            if (currentLoad > 0) 
            {
                currentState = WorkerState.ReturningToBase;
            }
            else 
            {
                // 🔄 [신규] 자원 고갈 시 스마트 이주 로직 호출
                AttemptFindNewResourceOrMigrate();
            }
            return;
        }

        if (currentLoad >= currentMaxCapacity)
        {
            currentState = WorkerState.ReturningToBase;
            return;
        }

        // 버티기에서 나왔거나 밀려난 일꾼은 자원까지 다시 걸어간다.
        if (GetDistanceToTargetEdge(targetNodeTransform) > interactionRange + 1f)
        {
            currentState = WorkerState.MovingToResource;
            return;
        }

        miningTimer += Time.deltaTime;
        if (miningTimer >= miningDuration * (UnitController.Researched("WHIP", tag) ? 0.8f : 1f))
        {
            miningTimer = 0f;
            int power = (targetResourceType == ResourceType.Iron) ? ironMiningPower : oilMiningPower;
            int spaceLeft = currentMaxCapacity - currentLoad;
            int amountToMine = Mathf.Min(power, spaceLeft);
            int harvested = targetNodeScript.Harvest(amountToMine);
            
            if (harvested > 0)
            {
                currentLoad += harvested;
                heldResourceType = targetResourceType;
                
                if (currentLoad >= currentMaxCapacity) currentState = WorkerState.ReturningToBase;
            }
            else
            {
                // 캤는데 0이 나오면 고갈된 것
                if (currentLoad > 0) 
                {
                    currentState = WorkerState.ReturningToBase;
                }
                else 
                {
                    // 🔄 [신규] 자원 고갈 시 스마트 이주 로직 호출
                    AttemptFindNewResourceOrMigrate();
                }
            }
        }
    }

    // 🔄 [신규] 자원 고갈 시: 주변 탐색 -> 실패 시 스마트 이주(Bot 전용) -> 실패 시 Idle
    void AttemptFindNewResourceOrMigrate()
    {
        // 1. 현재 기지 주변에 같은 자원이 더 있는지 확인
        if (assignedBase != null)
        {
            FindResourceNearBase(assignedBase);
            if (targetNodeTransform != null)
            {
                // 주변에 자원이 있으면 계속 캔다
                currentState = WorkerState.MovingToResource;
                return;
            }
        }

        // 2. 주변에 없다면 스마트 이주 시도 (Bot Only)
        CheckSmartMigrationOrIdle();
    }

    // 캐던 곳이 비었는데 거점에는 남은 것이 없을 때
    void CheckSmartMigrationOrIdle()
    {
        if (RanOut(targetResourceType)) MoveOn(targetResourceType);
        else SetStateToIdle();
    }

    void MoveTowards(Vector3 targetPos)
    {
        if (owner != null)
        {
            owner.MoveToPosition(targetPos);
        }
    }

    public bool IsMate => owner != null && owner.mate;
    // 2대2: 아군 거점에 빌려 준 일꾼. 캔 자원은 배정된 거점 주인의 창고로 들어간다.
    [System.NonSerialized] public bool lent;

    void DepositResource()
    {
        bool toMate = lent && assignedBase != null ? TeamMate.Owns(assignedBase) : owner.mate;
        var partner = toMate ? TeamMate.Of(owner.tag) : null;
        if (partner != null) // 팀원의 일꾼(또는 팀원에게 빌려 준 일꾼)이 캔 것은 팀원의 자원이 된다.
        {
            int gainedIron = heldResourceType == ResourceType.Iron ? currentLoad : 0, gainedOil = currentLoad - gainedIron;
            MatchStats.Gather(owner.tag, gainedIron, gainedOil);
            partner.Deposit(gainedIron, gainedOil);
        }
        else if (owner.CompareTag("Player"))
        {
            if (ResourceManager.I != null) 
            {
                currentLoad = Challenge.Gathered("Player", currentLoad);
                MatchStats.Gather("Player", heldResourceType == ResourceType.Iron ? currentLoad : 0, heldResourceType == ResourceType.Iron ? 0 : currentLoad);
                if(heldResourceType == ResourceType.Iron) ResourceManager.I.AddResource(currentLoad, 0);
                else ResourceManager.I.AddResource(0, currentLoad);
            }
        }
        else if (owner.CompareTag("Enemy") && EnemyResourceManager.I != null)
        {
             currentLoad = Challenge.Gathered("Enemy", currentLoad);
             MatchStats.Gather("Enemy", heldResourceType == ResourceType.Iron ? currentLoad : 0, heldResourceType == ResourceType.Iron ? 0 : currentLoad);
             if(heldResourceType == ResourceType.Iron) EnemyResourceManager.I.AddResource(currentLoad, 0);
             else EnemyResourceManager.I.AddResource(0, currentLoad);
        }
        
        ShowDepositText();
        
        currentLoad = 0; 

        if (pendingResourceType.HasValue)
        {
            ResourceType next = pendingResourceType.Value;
            pendingResourceType = null; 
            SetStateToMine(next);       
            return;
        }
        
        if (assignedBase == null)
        {
            SetStateToIdle();
            return;
        }

        BaseTask baseOrder = Order;
        if (baseOrder == BaseTask.Idle)
        {
            SetStateToIdle(); 
            return;
        }

        ResourceType nextType = (baseOrder == BaseTask.Iron) ? ResourceType.Iron : ResourceType.Oil;
        SetStateToMine(nextType);
    }

    void ShowDepositText()
    {
        if (FloatingTextManager.I != null)
             FloatingTextManager.I.ShowText(transform.position, $"+{currentLoad}", Color.cyan, 20);
    }

    // 🌟 [핵심 수정] 자원 채집 명령 설정
    public void SetStateToMine(ResourceType type)
    {
        if (currentState == WorkerState.Building) return;
        // BOT의 일꾼도 한 명씩 철·기름을 맡는다. 배달 뒤에 거점 명령으로 되돌아가지 않는다.
        if (owner.mate || !WorkerPost.Manual(owner.tag)) job = type == ResourceType.Oil ? 2 : 1;

        owner.isManualMove = true;

        // 1. 이미 자원을 들고 있는데 다른 자원을 캐라고 할 경우 처리
        if (currentLoad > 0)
        {
            if (heldResourceType != type)
            {
                pendingResourceType = type; 
                currentState = WorkerState.ReturningToBase;
                return;
            }
            currentState = WorkerState.ReturningToBase;
            targetResourceType = type; 
            return;
        }

        targetResourceType = type;
        pendingResourceType = null;

        if (assignedBase == null) { SetStateToIdle(); return; }
        if (RanOut(type)) { MoveOn(type); return; }

        // 2. 현재 소속 기지 주변 검색 (Local Search)
        ResourceNode node = assignedBase.GetAvailableResource(type);

        // 사람이 배정한 일꾼은 거점을 옮기지 않는다. 다른 자원이 있으면 그것을 캔다.
        if (node == null && WorkerPost.Manual(owner.tag) && !owner.mate)
        {
            var other = type == ResourceType.Iron ? ResourceType.Oil : ResourceType.Iron;
            node = assignedBase.GetAvailableResource(other);
            if (node == null) { SetStateToIdle(); return; }
            targetResourceType = other;
        }

        // 3. [수정] 기지 주변에 없다면 전역 검색 (Global Search)
        if (node == null)
        {
            FindNearestResourceGlobal(); // targetNodeTransform이 갱신됨
            
            // 전역 검색으로 자원을 찾았다면?
            if (targetNodeTransform != null) 
            {
                node = targetNodeScript;

                // 🌟 [신규 로직] 발견한 자원이 현재 기지보다 다른 기지와 더 가깝다면 이주(Transfer)한다!
                BaseController nearestBaseToResource = BaseController.FindNearestConstructedBase(targetNodeTransform.position, owner.tag);

                if (nearestBaseToResource != null && nearestBaseToResource != assignedBase)
                {
                    Debug.Log($"🔄 [Worker] {name}: Resource found far away. Relocating from {assignedBase.name} to {nearestBaseToResource.name} to mine efficiently.");
                    TransferBase(nearestBaseToResource);
                }
            }
        }

        // 최종적으로 자원이 있는지 확인
        if (node != null)
        {
            targetNodeTransform = node.transform;
            targetNodeScript = node;
            currentState = WorkerState.MovingToResource;
            RecalculateWorkerStats();
        }
        else
        {
            // 진짜 맵 전체에 자원이 없으면 스마트 이주 시도 또는 Idle
            AttemptFindNewResourceOrMigrate();
        }
    }

    public void SetStateToAttack()
    {
        if (currentState == WorkerState.Building) return;

        owner.isManualMove = false; 
        currentState = WorkerState.Attack;
        pendingResourceType = null; 
    }

    public void SetStateToBuild(BaseController site)
    {
        EndRoadJob();
        targetConstructionSite = site;
        currentState = WorkerState.Building;
        owner.isManualMove = true; 
    }

    // 🏗️ [핵심 수정] 건설 완료 시 처리 로직 개선
    void ProcessBuilding()
    {
        if (roadTarget != null) { ProcessRoadJob(); return; }
        if (targetConstructionSite == null)
        {
            SetStateToIdle();
            return;
        }

        if (targetConstructionSite.isConstructed)
        {
            // 분대의 일꾼은 분대로, 사람이 다른 거점에 배정해 둔 일꾼은 그 거점으로 돌아간다.
            if (owner.squadSlot >= 0)
            {
                targetConstructionSite = null;
                currentState = WorkerState.Idle;
                SetStateToAttack();
                return;
            }
            // 1. 소속 변경
            BaseController newBase = targetConstructionSite;
            if (!owner.mate && WorkerPost.Manual(owner.tag) && assignedBase != null && assignedBase != newBase && assignedBase.isConstructed)
                newBase = assignedBase;
            TransferBase(newBase);
            targetConstructionSite = null;
            // 건설 상태에서는 채굴 명령이 무시되므로 먼저 건설을 끝낸다.
            currentState = WorkerState.Idle;

            // 2. 강제 채굴 시작 (기지 명령 따름)
            // 우선순위: 기지 명령(Oil/Iron) -> Iron(기본)
            ResourceType targetRes = (Order == BaseTask.Oil) ? ResourceType.Oil : ResourceType.Iron;
            
            Debug.Log($"✅ [Worker] Construction Finished at {newBase.name}. Starting mining {targetRes}.");
            
            // 3. 자원 찾기 및 상태 전환 (SetStateToMine 내부에서 전역 검색 Fallback 포함됨)
            SetStateToMine(targetRes);

            // 만약 SetStateToMine이 실패해서 Idle이 되었다면, Oil이라도 시도해본다.
            if (currentState == WorkerState.Idle && targetRes == ResourceType.Iron)
            {
                SetStateToMine(ResourceType.Oil);
            }
            return;
        }

        float dist = Vector3.Distance(transform.position, targetConstructionSite.transform.position);
        
        if (dist > interactionRange)
        {
            MoveTowards(targetConstructionSite.transform.position);
        }
        else
        {
            workedAt = Time.time;
            targetConstructionSite.Construct(Time.deltaTime);
        }
    }

    // 길목 건물 공사: 자리까지 가서 짓고, 끝나면 하던 곳으로 돌아간다.
    private UnitController roadTarget;
    private RoadWorks.Segment roadJob;
    private Vector3 jobHome;
    private WorkerState jobFrom;
    private ResourceType jobResource;
    private bool goingBack;

    public bool Builds(UnitController work) => roadTarget == work && !goingBack && currentState == WorkerState.Building;
    private const float MEND_RATE = 60f;
    public bool Free => currentState != WorkerState.Building && currentState != WorkerState.Repairing &&
                        (currentState != WorkerState.Attack || defending != null || owner.squadSlot >= 0 && !owner.RecentlyHit) && shelter == null;

    public void StartRoadJob(RoadWorks.Segment seg, UnitController work)
    {
        jobHome = transform.position;
        jobFrom = currentState;
        jobResource = targetResourceType;
        roadJob = seg;
        roadTarget = work;
        goingBack = false;
        targetConstructionSite = null;
        currentState = WorkerState.Building;
        owner.isManualMove = true;
    }

    // ───────── 멀티 대전: 호스트가 보내고, 상대·관전 화면이 그대로 놓는다 ─────────
    public void WriteNet(System.IO.BinaryWriter w, string mine)
    {
        byte Place(BaseController b) => b == null ? (byte)255 : (byte)NetPlace.Of(b.transform.position, mine);
        w.Write((byte)currentState);
        w.Write((byte)((int)targetResourceType | (int)heldResourceType << 1 | (defending != null ? 4 : 0) | (goingBack ? 8 : 0)));
        w.Write((byte)Mathf.Clamp(currentLoad, 0, 255));
        w.Write((byte)Mathf.Clamp(currentMaxCapacity, 0, 255));
        w.Write(Place(assignedBase));
        w.Write(Place(targetConstructionSite));
        w.Write(Place(RepairHome));
        var wall = currentState == WorkerState.Repairing ? mendWork : roadTarget;
        w.Write(wall != null && wall.roadWork != null ? (byte)NetPlace.Road(RoadWorks.Segments.IndexOf(wall.roadWork), mine) : (byte)255);
    }

    // worker가 없어도(받은 유닛을 못 만들었어도) 읽을 만큼은 읽는다.
    public static void ReadNet(System.IO.BinaryReader r, WorkerAbility worker)
    {
        int state = r.ReadByte(), flags = r.ReadByte(), load = r.ReadByte(), capacity = r.ReadByte();
        int home = r.ReadByte(), site = r.ReadByte(), repair = r.ReadByte(), road = r.ReadByte();
        if (worker != null) worker.Mirror(state, flags, load, capacity, home, site, repair, road);
    }

    private void Mirror(int state, int flags, int load, int capacity, int home, int site, int repair, int road)
    {
        currentState = (WorkerState)state;
        targetResourceType = (ResourceType)(flags & 1);
        heldResourceType = (ResourceType)(flags >> 1 & 1);
        goingBack = (flags & 8) != 0;
        currentLoad = load;
        currentMaxCapacity = capacity;
        var place = NetPlace.Base(home);
        if (place != null && !place.CompareTag(tag)) place = null;
        defending = (flags & 4) != 0 ? place : null;
        if (place != assignedBase)
        {
            if (assignedBase != null) assignedBase.assignedWorkers.Remove(this);
            assignedBase = place;
            if (place != null && !place.assignedWorkers.Contains(this)) place.assignedWorkers.Add(this);
        }
        targetConstructionSite = NetPlace.Base(site);
        repairHome = NetPlace.Base(repair);
        var wall = road < RoadWorks.Segments.Count ? RoadWorks.Segments[road].work : null;
        mendWork = currentState == WorkerState.Repairing ? wall : null;
        roadTarget = currentState == WorkerState.Repairing ? null : wall;
        if (roadTarget != null) RoadWorks.Segments[road].builder = this;
    }

    private void EndRoadJob()
    {
        roadTarget = null;
        roadJob = null;
        goingBack = false;
    }

    private void ProcessRoadJob()
    {
        if (!goingBack)
        {
            // 다 지었거나, 부서졌거나, 헐렸으면 돌아간다.
            if (roadJob.work != roadTarget || !roadJob.Occupied || !roadTarget.UnderConstruction) goingBack = true;
            else if (Vector3.Distance(transform.position, roadJob.at) > 1.8f) MoveTowards(roadJob.at);
            else { owner.StopMoving(); workedAt = Time.time; roadTarget.Construct(Time.deltaTime); }
            return;
        }
        // 캐던 일꾼은 하던 자원으로, 쉬던 일꾼은 서 있던 자리로 돌아간다.
        if (owner.squadSlot >= 0)
        {
            EndRoadJob();
            currentState = WorkerState.Idle;
            SetStateToAttack();
        }
        else if (jobFrom == WorkerState.MovingToResource || jobFrom == WorkerState.Mining || jobFrom == WorkerState.ReturningToBase)
        {
            EndRoadJob();
            currentState = WorkerState.Idle;
            SetStateToMine(jobResource);
        }
        else if (Vector3.Distance(transform.position, jobHome) > 1f) MoveTowards(jobHome);
        else
        {
            EndRoadJob();
            owner.StopMoving();
            SetStateToIdle();
        }
    }

    public void TransferBase(BaseController newBase)
    {
        if (newBase == null) return;

        // 기존 기지 명부에서 제거
        if (assignedBase != null && assignedBase.assignedWorkers.Contains(this))
        {
            assignedBase.assignedWorkers.Remove(this);
        }

        // 새 기지로 등록
        assignedBase = newBase;
        if (!assignedBase.assignedWorkers.Contains(this))
        {
            assignedBase.assignedWorkers.Add(this);
        }

        // Debug.Log($"👷 Worker {name} transferred to {newBase.name}");
    }

    public void SetStateToIdle()
    {
        currentState = WorkerState.Idle;
        owner.isManualMove = false;
    }
}