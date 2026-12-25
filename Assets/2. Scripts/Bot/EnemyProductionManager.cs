using UnityEngine;
using System.Collections; // Coroutine 사용
using System.Collections.Generic;
using System.Linq;

public class EnemyProductionManager : MonoBehaviour
{
    private EnemyBot brain;
    private Queue<BuildStep> buildQueue = new Queue<BuildStep>();
    
    private float spawnTimer = 0f;
    private int myWorkerId = -1;

    private float economyTimer = 0f;
    private const float ECONOMY_CHECK_INTERVAL = 1.0f; 

    [Header("🔍 디버깅용 (Read Only)")]
    public string currentGoalDebug = "None"; 
    public string missingResourceDebug = "None"; 

    private WorkerCare care;
    private float workerTimer;
    private bool savingForWorker, savingForBase, guarding;
    public WorkerCare Workers => care;

    public void Initialize(EnemyBot bot)
    {
        this.brain = bot;
        buildQueue.Clear();
        IdentifyMyWorkerType();
        care = null;
    }

    private void OnEnable()
    {
        BaseController.OnConstructionFinished += OnBaseBuiltHandler;
    }

    private void OnDisable()
    {
        BaseController.OnConstructionFinished -= OnBaseBuiltHandler;
    }

    // 🛑 [문제 해결] 적군(Enemy) 일꾼도 건설 후 멈춤 방지
    // PlayerProductionManager와 동일한 로직 적용
    private void OnBaseBuiltHandler(BaseController builtBase)
    {
        if (brain == null || !builtBase.CompareTag(brain.myTeamTag)) return; // 사람이 지휘하는 편은 봇을 켜지 않는다

        StartCoroutine(AssignWorkerToMineRoutine(builtBase));
    }

    // 🌟 1프레임 지연 후 강제 채굴 명령
    IEnumerator AssignWorkerToMineRoutine(BaseController builtBase)
    {
        yield return null; 

        WorkerAbility builder = FindWorkerNearBase(builtBase);

        if (builder != null)
        {
            ResourceType targetRes = ResourceType.Iron;
            if (builtBase.currentTask == BaseTask.Oil) targetRes = ResourceType.Oil;

            builder.SetStateToMine(targetRes);
            Debug.Log($"🤖 [EnemyBot] Worker forced to mine {targetRes} at {builtBase.name} (Delayed Fix)");
        }
    }

    WorkerAbility FindWorkerNearBase(BaseController baseCtrl)
    {
        float searchRadius = 5.0f;
        Collider2D[] hits = Physics2D.OverlapCircleAll(baseCtrl.transform.position, searchRadius);
        
        foreach(var hit in hits)
        {
            WorkerAbility w = hit.GetComponent<WorkerAbility>();
            if (w != null && w.CompareTag(brain.myTeamTag))
            {
                if (w.currentState == WorkerState.Idle) return w;
            }
        }
        return hits.Select(h => h.GetComponent<WorkerAbility>())
                   .FirstOrDefault(w => w != null && w.CompareTag(brain.myTeamTag));
    }

    public void ClearQueue()
    {
        buildQueue.Clear();
        Debug.Log("[EnemyProduction] 🧹 Build Queue Cleared! (Strategy Switch)");
    }

    // 일꾼은 전략의 생산 순서와 따로, 병력보다 먼저 챙긴다.
    private void CareForWorkers()
    {
        RoadWorks.BotTick(brain.myTeamTag);
        WorkerBalance.Run(brain.myTeamTag); // 고갈에 맞춰 철재·기름 인원을 다시 나눈다
        CareForWorkerCount();
    }

    private void CareForWorkerCount()
    {
        if (brain.Strategy == null) return;
        if (care == null) care = new WorkerCare(brain.myTeamTag);
        care.Manage(brain.Strategy.idealWorkerCount);
        workerTimer += Time.deltaTime;
        if (workerTimer < 0.5f) return;
        workerTimer = 0f;
        CastleCare.Run(brain.myTeamTag);
        SurrenderCare.Run(brain.myTeamTag, care.Count);
        if (Difficulty.Researches(1)) RaceUpgrades.BotStorage(brain.myTeamTag);
        savingForBase = ExpansionCare.Run(brain.myTeamTag, brain.Strategy.expansionPolicy);
        // 거점 값을 모으는 동안에는 기본 인원이 찬 일꾼 생산도 잠시 미룬다.
        bool mayHire = Difficulty.Ready(1) && (!savingForBase || care.Count < WorkerCare.Core(brain.myTeamTag));
        savingForWorker = care.Produce(brain.Strategy.idealWorkerCount, (UnitType)myWorkerId, mayHire, out bool bought) && !savingForBase;
        if (bought) { Difficulty.Used(1); }
        guarding = BotHelpers.Threatened(brain.myTeamTag);
        if (guarding) savingForWorker = savingForBase = false;
    }

    public void OnUpdate()
    {
        CareForWorkers();
        ProcessProductionQueue();
        UpdateDebugInfo();
        ProcessEconomyBalancing();
    }

    void IdentifyMyWorkerType()
    {
        myWorkerId = (int)UnitKinds.Worker(GameManager.I != null ? GameManager.I.enemyRace : UnitRace.Humanic);
    }

    public void EnqueueStep(BuildStep step)
    {
        buildQueue.Enqueue(BotHelpers.Useful(step, brain.myTeamTag));
    }

    void UpdateDebugInfo()
    {
        if (buildQueue.Count > 0)
        {
            BuildStep step = buildQueue.Peek();
            if (step.stepType == BuildStepType.Unit) 
                currentGoalDebug = $"Unit: {step.unitType}";
            else if (step.stepType == BuildStepType.Upgrade)
                currentGoalDebug = $"Upgrade: {(step.upgradeData != null ? step.upgradeData.upgradeName : "Null")}";
            else 
                currentGoalDebug = "🏗️ EXPANSION (Base)";

            ResourceType? missing = GetMissingResourceForNextItem();
            missingResourceDebug = missing.HasValue ? missing.Value.ToString() : "Ready";
        }
        else
        {
            currentGoalDebug = "Idle";
            missingResourceDebug = "None";
        }
    }

    private void ProcessProductionQueue()
    {
        spawnTimer += Time.deltaTime;
        if (spawnTimer < Difficulty.Interval(1) || !Difficulty.Ready(1)) return; // 난이도별 행동 간격 2/1/0.5초

        bool queueSuccess = false;
        int reservedIron = 0; 
        int reservedOil = 0;

        if (buildQueue.Count > 0)
        {
            BuildStep nextStep = buildQueue.Peek();
            // 막아야 하는데 다음 것을 당장 살 수 없으면 대기열은 두고 기름 안 드는 병력을 먼저 뽑는다.
            if (guarding && !(nextStep.stepType == BuildStepType.Unit && CanAffordUnit((int)nextStep.unitType)))
            {
                var guard = BotHelpers.GuardUnit(brain.myTeamTag);
                if (CanAffordUnit((int)guard) && !SpawnManager.I.IsPopulationFull(brain.myTeamTag, guard) && TryPurchaseUnit((int)guard)) spawnTimer = 0f;
                return;
            }
            if ((savingForWorker || savingForBase) && nextStep.stepType != BuildStepType.Expansion) return;
            
            CalculateStepCost(nextStep, out reservedIron, out reservedOil);

            bool isSuccess = false;
            string teamTag = brain.myTeamTag; 

            if (nextStep.stepType == BuildStepType.Unit)
            {
                // 인구가 가득 찼으면 건너뛴다. 그러지 않으면 뒤의 확장과 연구가 막힌다.
                if (SpawnManager.I != null && SpawnManager.I.IsPopulationFull(teamTag, nextStep.unitType))
                {
                    buildQueue.Dequeue();
                    return;
                }

                if (BotHelpers.IsNeverAffordable(nextStep.unitType, teamTag))
                {
                    buildQueue.Dequeue();
                    return;
                }

                if (UnitKinds.IsCastle(nextStep.unitType))
                {
                    if (CanAffordUnit((int)nextStep.unitType))
                    {
                        if (TryPurchaseUnit((int)nextStep.unitType)) isSuccess = true;
                    }
                }
                else
                {
                    if (CanAffordUnit((int)nextStep.unitType))
                    {
                        if (TryPurchaseUnit((int)nextStep.unitType)) isSuccess = true;
                    }
                }
            }
            else if (nextStep.stepType == BuildStepType.Upgrade)
            {
                if (nextStep.upgradeData != null && Difficulty.Researches(1))
                {
                    // 1. 이미 완료했거나 연구 중이면 패스
                    if (UpgradeManager.I.IsUnlocked(nextStep.upgradeData, teamTag) ||
                        UpgradeManager.I.IsResearching(nextStep.upgradeData, teamTag))
                    {
                        buildQueue.Dequeue();
                        return;
                    }

                    // 🛑 [수정] 선행 연구 미충족 시 큐에서 제거 (PlayerBot과 동일 로직)
                    // 기존에는 이 체크가 없어서 큐가 막히거나 순서가 꼬임
                    if (!UpgradeManager.I.IsResearchable(nextStep.upgradeData, teamTag))
                    {
                         buildQueue.Dequeue(); 
                         return;
                    }

                    // 2. 자원 확인 및 구매
                    if (EnemyResourceManager.I.CheckCost(nextStep.upgradeData.ironCost, nextStep.upgradeData.oilCost))
                    {
                        // 위에서 IsResearchable을 확인했으므로 바로 구매
                        UpgradeManager.I.PurchaseUpgrade(nextStep.upgradeData, teamTag);
                        isSuccess = true;
                    }
                }
                else
                {
                    buildQueue.Dequeue();
                    return;
                }
            }
            else if (nextStep.stepType == BuildStepType.Expansion)
            {
                if (ConstructionManager.I == null || GameManager.I == null) 
                {
                    buildQueue.Dequeue(); 
                    return; 
                }

                UnitData enemyOutpostData = ConstructionManager.I.GetOutpostData(GameManager.I.enemyRace);
                if (enemyOutpostData != null)
                {
                    if (EnemyResourceManager.I.CheckCost(enemyOutpostData.ironCost, enemyOutpostData.oilCost))
                    {
                        bool built = ConstructionManager.I.TryBuildEnemyOutpost(brain.Strategy.expansionPolicy);
                        if (built) 
                        {
                            isSuccess = true;
                            // 🌟 확장 성공 시 전술 업데이트
                            if (brain.tactics != null)
                            {
                                brain.tactics.ForceUpdateFrontline();
                            }
                        }
                        else { buildQueue.Dequeue(); return; } 
                    }
                }
            }

            // 기름을 기다리는 동안 남는 철은 놀리지 않고 철만 드는 병력에 쓴다.
            if (!isSuccess && nextStep.stepType != BuildStepType.Expansion &&
                BotHelpers.SpareUnit(teamTag, reservedIron, reservedOil, out var spare) && TryPurchaseUnit((int)spare))
            {
                spawnTimer = 0f;
                Difficulty.Used(1);
                return;
            }

            if (isSuccess)
            {
                buildQueue.Dequeue();
                spawnTimer = 0f;
                Difficulty.Used(1);
                queueSuccess = true;
                return; 
            }
        }

    }

    void CalculateStepCost(BuildStep step, out int iron, out int oil)
    {
        iron = 0;
        oil = 0;
        
        if (step.stepType == BuildStepType.Unit)
        {
            if (SpawnManager.I != null)
            {
                UnitData data = SpawnManager.I.GetUnitDataByType(step.unitType);
                if (data != null) { iron = data.ironCost; oil = data.oilCost; }
            }
        }
        else if (step.stepType == BuildStepType.Upgrade && step.upgradeData != null)
        {
            iron = step.upgradeData.ironCost;
            oil = step.upgradeData.oilCost;
        }
        else if (step.stepType == BuildStepType.Expansion)
        {
            if (ConstructionManager.I != null && GameManager.I != null)
            {
                UnitData data = ConstructionManager.I.GetOutpostData(GameManager.I.enemyRace);
                if (data != null) { iron = data.ironCost; oil = data.oilCost; }
            }
        }
    }

    private void ProcessEconomyBalancing()
    {
        economyTimer += Time.deltaTime;
        if (economyTimer < ECONOMY_CHECK_INTERVAL) return;
        economyTimer = 0f;

        ResourceType? missing = GetMissingResourceForNextItem();
        
        List<WorkerAbility> myWorkers = GetMyWorkers();
        if (myWorkers.Count == 0) return;

        List<WorkerAbility> ironMiners = myWorkers.Where(w => w.targetResourceType == ResourceType.Iron && IsMiningOrMoving(w)).ToList();
        List<WorkerAbility> oilMiners = myWorkers.Where(w => w.targetResourceType == ResourceType.Oil && IsMiningOrMoving(w)).ToList();

        if (missing == ResourceType.Oil)
        {
            if (ironMiners.Count > 0)
            {
                WorkerAbility worker = ironMiners[0];
                worker.SetStateToMine(ResourceType.Oil);
            }
        }
        else if (missing == ResourceType.Iron)
        {
            if (oilMiners.Count > 1) 
            {
                WorkerAbility worker = oilMiners[0];
                worker.SetStateToMine(ResourceType.Iron);
            }
        }
    }

    bool IsMiningOrMoving(WorkerAbility w)
    {
        return w.currentState == WorkerState.Mining || 
               w.currentState == WorkerState.MovingToResource || 
               w.currentState == WorkerState.ReturningToBase ||
               w.currentState == WorkerState.Idle;
    }

    List<WorkerAbility> GetMyWorkers()
    {
        List<WorkerAbility> list = new List<WorkerAbility>();
        WorkerAbility[] all = FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None);
        foreach(var w in all)
        {
            if (w.CompareTag(brain.myTeamTag) && !w.owner.isDead)
            {
                list.Add(w);
            }
        }
        return list;
    }

    public ResourceType? GetMissingResourceForNextItem()
    {
        if (buildQueue.Count == 0) return null;

        BuildStep next = buildQueue.Peek();
        int ironCost = 0;
        int oilCost = 0;

        CalculateStepCost(next, out ironCost, out oilCost); 

        if (EnemyResourceManager.I != null)
        {
            if (EnemyResourceManager.I.currentOil < oilCost) return ResourceType.Oil;
            if (EnemyResourceManager.I.currentIron < ironCost) return ResourceType.Iron;
        }
        return null;
    }

    bool CanAffordUnit(int unitId)
    {
        if (SpawnManager.I == null || EnemyResourceManager.I == null) return false;
        UnitData data = SpawnManager.I.GetUnitDataByType((UnitType)unitId);
        if (data == null) return false;
        return EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost);
    }

    public bool TryPurchaseUnit(int unitId)
    {
        // 예약 칸이 가득하면 빈 칸이 날 때까지 기다린다(성채 수비병은 예약을 쓰지 않는다).
        if (SpawnManager.I != null && !UnitKinds.IsCastle((UnitType)unitId) && SpawnManager.I.Orders("Enemy").Count >= GameRules.QUEUE_LIMIT) return false;
        if (SpawnManager.I == null) return false;
        return SpawnManager.I.TrySpawnEnemyUnit(unitId);
    }

    public int GetQueueCount() => buildQueue.Count;
    
    public string GetNextItemName()
    {
        if (buildQueue.Count == 0) return "Empty";
        var next = buildQueue.Peek();
        if (next.stepType == BuildStepType.Unit) return next.unitType.ToString();
        if (next.stepType == BuildStepType.Expansion) return "EXPANSION"; 
        return next.upgradeData != null ? next.upgradeData.upgradeName : "Null Upgrade";
    }

    public List<string> GetBuildQueueNames()
    {
        return buildQueue.Select(step => 
        {
            if (step.stepType == BuildStepType.Unit) return $"Unit: {step.unitType}";
            if (step.stepType == BuildStepType.Upgrade) return $"Up: {(step.upgradeData != null ? step.upgradeData.upgradeName : "Unknown")}";
            return ">> EXPANSION <<";
        }).ToList();
    }
}