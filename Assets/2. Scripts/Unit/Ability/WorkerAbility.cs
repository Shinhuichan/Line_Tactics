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

    // 🤖 [신규] 스마트 기능 활성화 여부 (PlayerBot 등에서 강제로 켜고 싶을 때 사용)
    [Header("AI 설정")]
    public bool isBotMode = false;
    private bool? initialBotMode;

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
        if (assignedBase != null) assignedBase.assignedWorkers.Remove(this);
        assignedBase = targetConstructionSite = targetRepairBase = null;
        currentState = lastState = WorkerState.Idle;
        currentLoad = 0;
        miningTimer = repairTimer = 0f;
        targetNodeTransform = null;
        targetNodeScript = null;
        pendingResourceType = null;
        wasSiegeMode = false;
        targetResourceType = ResourceType.Iron;
        currentMaxCapacity = 10; 

        if (!initialBotMode.HasValue) initialBotMode = isBotMode;
        isBotMode = initialBotMode.Value || owner.CompareTag("Enemy");

        FindAndJoinNearestBase();
        RecalculateWorkerStats();
    }

    void FindAndJoinNearestBase()
    {
        BaseController[] bases = FindObjectsByType<BaseController>(FindObjectsSortMode.None);
        BaseController bestBase = null;
        float minDst = Mathf.Infinity;

        foreach(var b in bases)
        {
            if (!b.CompareTag(owner.tag)) continue;
            if (!b.isConstructed || b.currentHP <= 0) continue;

            float d = Vector3.Distance(transform.position, b.transform.position);
            if(d < minDst)
            {
                minDst = d;
                bestBase = b;
            }
        }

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
        switch (baseCtrl.currentTask)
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

    void OnEnable()
    {
        if (UpgradeManager.I != null)
            UpgradeManager.I.OnUpgradeCompleted += OnWorkerUpgradeHandler;
    }

    void OnDisable()
    {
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

    public override void OnUpdate()
    {
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return;
        switch (currentState)
        {
            case WorkerState.Idle:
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
                break;
        }
    }

    public void SetStateToRepair(BaseController baseTarget)
    {
        if (baseTarget == null || !baseTarget.isConstructed || baseTarget.currentHP <= 0 ||
            baseTarget != assignedBase || currentState == WorkerState.Building) return;

        targetConstructionSite = baseTarget; 
        currentState = WorkerState.Repairing;
        owner.isManualMove = true; 
    }

    void ProcessRepairing()
    {
        if (targetConstructionSite == null || targetConstructionSite.currentHP <= 0 || targetConstructionSite.currentHP >= targetConstructionSite.maxHP)
        {
            targetConstructionSite = null;
            SetStateToIdle();
            if (assignedBase != null)
            {
                BaseTask task = assignedBase.currentTask;
                if (task == BaseTask.Iron) SetStateToMine(ResourceType.Iron);
                else if (task == BaseTask.Oil) SetStateToMine(ResourceType.Oil);
                else SetStateToIdle();
            }
            else
            {
                SetStateToIdle();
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
            float repairAmount = 100f * Time.deltaTime;
            targetConstructionSite.Repair(repairAmount);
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
            if (node != null && node.currentAmount > 0 && node.resourceType == targetResourceType)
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
        BaseController targetBase = (assignedBase != null && assignedBase.isConstructed && assignedBase.currentHP > 0) ? assignedBase : FindNearestBase();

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
            if (!b.isConstructed || b.currentHP <= 0) continue;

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

    private int StorageRoom()
    {
        bool iron = targetResourceType == ResourceType.Iron;
        if (owner.CompareTag("Player"))
        {
            var store = ResourceManager.I;
            return iron ? store.maxIron - store.currentIron : store.maxOil - store.currentOil;
        }
        var enemy = EnemyResourceManager.I;
        return iron ? enemy.maxIron - enemy.currentIron : enemy.maxOil - enemy.currentOil;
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

        if (targetNodeScript.resourceType != targetResourceType)
        {
            SetStateToMine(targetResourceType);
            return;
        }
        if (GetDistanceToTargetEdge(targetNodeTransform) > interactionRange)
        {
            miningTimer = 0f;
            currentState = WorkerState.MovingToResource;
            return;
        }
        int room = StorageRoom();
        if (room <= currentLoad)
        {
            if (currentLoad > 0) currentState = WorkerState.ReturningToBase;
            return;
        }
        miningTimer += Time.deltaTime;
        if (miningDuration > 0f && miningTimer >= miningDuration)
        {
            miningTimer = Mathf.Max(0f, miningTimer - miningDuration);
            int power = (targetResourceType == ResourceType.Iron) ? ironMiningPower : oilMiningPower;
            int spaceLeft = Mathf.Min(currentMaxCapacity, room) - currentLoad;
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

    // 🔄 [신규] 스마트 이주 핵심 로직
    void CheckSmartMigrationOrIdle()
    {
        // 봇 모드(EnemyTag 등)일 때만 작동. 플레이어의 수동 조작 유닛은 건드리지 않음.
        if (isBotMode)
        {
            // 원하는 자원을 가진 다른 아군 기지를 검색
            BaseController newHome = BaseController.FindBaseWithResource(targetResourceType, owner.tag);

            if (newHome != null && newHome != assignedBase)
            {
                // 🌟 Q3: 소속을 바꾸면 자동으로 캐러 가도록 설정
                Debug.Log($"🤖 [SmartBot] Worker {name} migrated from {(assignedBase?assignedBase.name:"null")} to {newHome.name} for {targetResourceType}");
                TransferBase(newHome);
                SetStateToMine(targetResourceType);
                return;
            }
        }

        // 갈 곳도 없으면 Idle
        SetStateToIdle();
    }

    void MoveTowards(Vector3 targetPos)
    {
        if (owner != null)
        {
            owner.MoveToPosition(targetPos);
        }
    }

    void DepositResource()
    {
        int accepted = 0;
        if (owner.CompareTag("Player") && ResourceManager.I != null)
            accepted = ResourceManager.I.Deposit(heldResourceType, currentLoad);
        else if (owner.CompareTag("Enemy") && EnemyResourceManager.I != null)
            accepted = EnemyResourceManager.I.Deposit(heldResourceType, currentLoad);

        currentLoad -= accepted;
        if (accepted > 0 && FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(transform.position, $"+{accepted}", Color.cyan, 20);

        // 창고에 들어가지 못한 화물은 다음 납품까지 보존한다.
        if (currentLoad > 0) return;
        ResourceType next = pendingResourceType ?? targetResourceType;
        pendingResourceType = null;
        SetStateToMine(next);
    }

    public void SetStateToMine(ResourceType type)
    {
        if (currentState == WorkerState.Building || currentState == WorkerState.Repairing) return;
        owner.isManualMove = true;
        if (assignedBase == null || assignedBase.currentHP <= 0)
        {
            var home = FindNearestBase();
            if (home == null) { SetStateToIdle(); return; }
            TransferBase(home);
        }
        targetResourceType = type;
        if (currentLoad > 0)
        {
            pendingResourceType = type;
            currentState = WorkerState.ReturningToBase;
            return;
        }
        pendingResourceType = null;

        // 2. 현재 소속 기지 주변 검색 (Local Search)
        ResourceNode node = assignedBase.GetAvailableResource(type);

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

        if (currentState == WorkerState.Repairing) return;
        owner.isManualMove = false;
        currentState = WorkerState.Attack;
        pendingResourceType = null; 
    }

    public bool CanReassign => isActiveAndEnabled && owner != null && !owner.isDead &&
        !owner.isPetrified && currentState != WorkerState.Building && currentState != WorkerState.Repairing;

    public void SetStateToBuild(BaseController site)
    {
        if (!CanReassign || site == null || site.isConstructed || site.currentHP <= 0 || !site.CompareTag(owner.tag)) return;
        targetConstructionSite = site;
        currentState = WorkerState.Building;
        owner.isManualMove = true; 
    }

    // 🏗️ [핵심 수정] 건설 완료 시 처리 로직 개선
    void ProcessBuilding()
    {
        if (targetConstructionSite == null || targetConstructionSite.currentHP <= 0)
        {
            targetConstructionSite = null;
            SetStateToIdle();
            if (assignedBase != null && assignedBase.currentHP > 0) AutoMineFromBaseTask(assignedBase);
            return;
        }

        if (targetConstructionSite.isConstructed)
        {
            FinishBuilding();
            return;
        }

        float dist = Vector3.Distance(transform.position, targetConstructionSite.transform.position);
        
        if (dist > interactionRange)
        {
            MoveTowards(targetConstructionSite.transform.position);
        }
        else
        {
            targetConstructionSite.Construct(Time.deltaTime);
            if (targetConstructionSite != null && targetConstructionSite.isConstructed) FinishBuilding();
        }
    }

    private void FinishBuilding()
    {
        var site = targetConstructionSite;
        targetConstructionSite = null;
        SetStateToIdle();
        TransferBase(site);
        AutoMineFromBaseTask(site);
    }

    public void TransferBase(BaseController newBase)
    {
        if (newBase == null || !newBase.isConstructed || newBase.currentHP <= 0 || !newBase.CompareTag(owner.tag)) return;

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
        pendingResourceType = null;
        targetConstructionSite = null;
        currentState = WorkerState.Idle;
        owner.isManualMove = false;
    }
}