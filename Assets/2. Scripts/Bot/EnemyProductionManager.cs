using UnityEngine;
using System.Collections; // Coroutine 사용
using System.Collections.Generic;
using System.Linq;

public class EnemyProductionManager : MonoBehaviour
{
    private EnemyBot brain;
    private Queue<BuildStep> buildQueue = new Queue<BuildStep>();
    
    private float spawnTimer = 0f;
    private const float SPAWN_INTERVAL = 2.0f; 
    private int myWorkerId = -1;

    private float economyTimer = 0f;
    private const float ECONOMY_CHECK_INTERVAL = 1.0f; 

    [Header("🔍 디버깅용 (Read Only)")]
    public string currentGoalDebug = "None"; 
    public string missingResourceDebug = "None"; 

    public void Initialize(EnemyBot bot)
    {
        this.brain = bot;
        buildQueue.Clear();
        IdentifyMyWorkerType();
    }

    // 건설 후 작업 전환은 실제 건설자가 WorkerAbility에서 직접 처리한다.
    public void ClearQueue()
    {
        buildQueue.Clear();
        Debug.Log("[EnemyProduction] 🧹 Build Queue Cleared! (Strategy Switch)");
    }

    public void OnUpdate()
    {
        ProcessProductionQueue();
        UpdateDebugInfo();
        ProcessEconomyBalancing();
    }

    void IdentifyMyWorkerType()
    {
        UnitRace race = brain.useDebugOverrides ? brain.debugRaceOverride : GameManager.I.enemyRace;
        myWorkerId = (int)(race == UnitRace.Demonic ? UnitType.Slave : UnitType.Worker);
    }

    public void EnqueueStep(BuildStep step)
    {
        buildQueue.Enqueue(step);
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
        if (spawnTimer < SPAWN_INTERVAL) return;

        int reservedIron = 0; 
        int reservedOil = 0;

        if (buildQueue.Count > 0)
        {
            BuildStep nextStep = buildQueue.Peek();
            
            CalculateStepCost(nextStep, out reservedIron, out reservedOil);

            bool isSuccess = false;
            string teamTag = brain.myTeamTag; 

            if (reservedIron > EnemyResourceManager.I.maxIron || reservedOil > EnemyResourceManager.I.maxOil)
            {
                buildQueue.Dequeue();
                return;
            }

            bool requiresBuilder = nextStep.stepType == BuildStepType.Expansion;
            if (requiresBuilder && (ConstructionManager.I == null || !ConstructionManager.I.HasFreeSpot()))
            {
                buildQueue.Dequeue();
                return;
            }
            bool needsOil = reservedOil > EnemyResourceManager.I.currentOil;
            bool workerOrder = nextStep.stepType == BuildStepType.Unit && (int)nextStep.unitType == myWorkerId;
            if ((requiresBuilder || needsOil) && !workerOrder &&
                EnemyCommandManager.I.currentState != TacticalState.Siege && !BotEconomy.HasWorker(teamTag) &&
                (nextStep.stepType != BuildStepType.Upgrade || UpgradeManager.I.IsResearchable(nextStep.upgradeData, teamTag)))
            {
                // 건설 또는 기름 채굴에 필수인 일꾼이 전멸하면 기존 주문은 보존하고 일꾼부터 복구한다.
                if (TryPurchaseUnit(myWorkerId)) spawnTimer = 0f;
                return;
            }

            if (nextStep.stepType == BuildStepType.Unit)
            {
                if (!BotEconomy.IsCandidate(nextStep, teamTag, false))
                {
                    buildQueue.Dequeue();
                    return;
                }
                if (CanAffordUnit((int)nextStep.unitType))
                    isSuccess = TryPurchaseUnit((int)nextStep.unitType);
            }
            else if (nextStep.stepType == BuildStepType.Upgrade)
            {
                if (nextStep.upgradeData != null)
                {
                    // 1. 이미 완료했거나 연구 중이면 패스
                    if (UpgradeManager.I.IsUnlocked(nextStep.upgradeData, teamTag) ||
                        UpgradeManager.I.IsResearching(nextStep.upgradeData, teamTag))
                    {
                        buildQueue.Dequeue();
                        return;
                    }

                    if (!UpgradeManager.I.IsResearchable(nextStep.upgradeData, teamTag))
                    {
                        var prerequisites = nextStep.upgradeData.preRequisites;
                        if (prerequisites != null && prerequisites.Exists(req => UpgradeManager.I.IsResearching(req, teamTag)))
                            return;
                        buildQueue.Dequeue();
                        return;
                    }
                    isSuccess = UpgradeManager.I.TryPurchaseUpgrade(nextStep.upgradeData, teamTag);
                }
                else
                {
                    buildQueue.Dequeue();
                    return;
                }
            }
            else if (nextStep.stepType == BuildStepType.Expansion)
            {
                var construction = ConstructionManager.I;
                if (construction.GetOutpostData(GameManager.I.enemyRace) == null)
                {
                    buildQueue.Dequeue();
                    return;
                }
                if (EnemyResourceManager.I.CheckCost(reservedIron, reservedOil) && BotEconomy.HasBuilder(teamTag))
                {
                    isSuccess = construction.TryBuildEnemyOutpost(brain.Strategy.expansionPolicy);
                    if (isSuccess && brain.tactics != null) brain.tactics.ForceUpdateFrontline();
                }
            }

            if (isSuccess)
            {
                buildQueue.Dequeue();
                spawnTimer = 0f;
                return; 
            }
        }

        // ... (이하 일꾼 자동 생산 로직 기존과 동일) ...
        if (brain.IsOpeningFinished && EnemyCommandManager.I.currentState != TacticalState.Siege && NeedMoreWorkers())
        {
            UnitData workerData = SpawnManager.I.GetUnitDataByType((UnitType)myWorkerId);
            if (workerData != null)
            {
                int workerIron = workerData.ironCost;
                int workerOil = workerData.oilCost;

                bool hasSafeResources = false;
                if (EnemyResourceManager.I != null)
                {
                    bool safeIron = EnemyResourceManager.I.currentIron >= ((long)workerIron + reservedIron);
                    bool safeOil = EnemyResourceManager.I.currentOil >= ((long)workerOil + reservedOil);
                    hasSafeResources = safeIron && safeOil;
                }

                if (hasSafeResources && buildQueue.Count < 3)
                {
                    if (TryPurchaseUnit(myWorkerId))
                    {
                        spawnTimer = 0f;
                    }
                }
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
                if (data != null) SpawnManager.I.GetPurchaseCost(data, "Enemy", out iron, out oil);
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
        if (EnemyCommandManager.I.currentState == TacticalState.Siege) return;
        if (ConstructionManager.I != null)
            ConstructionManager.I.TryResumeAbandonedConstruction(brain.myTeamTag);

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
            if (oilMiners.Count > 1 || (oilMiners.Count == 1 && ironMiners.Count == 0))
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
            if (w.CompareTag(brain.myTeamTag) && w.CanReassign)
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
        SpawnManager.I.GetPurchaseCost(data, "Enemy", out int iron, out int oil);
        return EnemyResourceManager.I.CheckCost(iron, oil);
    }

    bool NeedMoreWorkers()
    {
        if (brain.Strategy == null) return false;
        int currentWorkers = 0;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.CompareTag(brain.myTeamTag) && !unit.isDead)
            {
                if (unit.unitType == UnitType.Worker || unit.unitType == UnitType.Slave)
                    currentWorkers++;
            }
        }
        return currentWorkers < brain.Strategy.idealWorkerCount;
    }

    public bool TryPurchaseUnit(int unitId)
    {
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