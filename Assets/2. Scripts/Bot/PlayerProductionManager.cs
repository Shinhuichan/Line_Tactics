using UnityEngine;
using System.Collections; // IEnumerator 사용을 위해 추가
using System.Collections.Generic;
using System.Linq;

public class PlayerProductionManager : MonoBehaviour
{
    private PlayerBot brain;
    private Queue<BuildStep> buildQueue = new Queue<BuildStep>();
    
    private float spawnTimer = 0f;
    private const float SPAWN_INTERVAL = 2.0f; 
    private int myWorkerId = -1;

    private float economyTimer = 0f;
    private const float ECONOMY_CHECK_INTERVAL = 1.0f; 

    public void Initialize(PlayerBot bot)
    {
        this.brain = bot;
        buildQueue.Clear();
        IdentifyMyWorkerType();
    }

    // 건설 후 작업 전환은 실제 건설자가 WorkerAbility에서 직접 처리한다.
    public void ClearQueue()
    {
        buildQueue.Clear();
        Debug.Log("[PlayerProduction] 🧹 Build Queue Cleared! (Strategy Switch)");
    }

    public void OnUpdate()
    {
        ProcessProductionQueue();
        ProcessEconomyBalancing();
    }

    void IdentifyMyWorkerType()
    {
        UnitRace race = brain.useDebugOverrides ? brain.debugRaceOverride : GameManager.I.playerRace;
        myWorkerId = (int)(race == UnitRace.Demonic ? UnitType.Slave : UnitType.Worker);
    }

    public void EnqueueStep(BuildStep step)
    {
        buildQueue.Enqueue(step);
    }

    private void ProcessProductionQueue()
    {
        spawnTimer += Time.deltaTime;
        if (spawnTimer < SPAWN_INTERVAL) return;

        int reservedIron = 0;
        int reservedOil = 0;
        if (buildQueue.Count > 0)
        {
            CalculateStepCost(buildQueue.Peek(), out reservedIron, out reservedOil);
        }

        if (buildQueue.Count > 0)
        {
            BuildStep nextStep = buildQueue.Peek();
            bool isSuccess = false;
            string teamTag = brain.myTeamTag; 

            if (reservedIron > ResourceManager.I.maxIron || reservedOil > ResourceManager.I.maxOil)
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
            bool needsOil = reservedOil > ResourceManager.I.currentOil;
            bool workerOrder = nextStep.stepType == BuildStepType.Unit && (int)nextStep.unitType == myWorkerId;
            if ((requiresBuilder || needsOil) && !workerOrder &&
                TacticalCommandManager.I.currentState != TacticalState.Siege && !BotEconomy.HasWorker(teamTag) &&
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
                {
                    if (TryPurchaseUnit((int)nextStep.unitType)) isSuccess = true;
                }
            }
            else if (nextStep.stepType == BuildStepType.Upgrade)
            {
                if (nextStep.upgradeData != null)
                {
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
                if (construction.GetOutpostData(GameManager.I.playerRace) == null)
                {
                    buildQueue.Dequeue();
                    return;
                }
                if (ResourceManager.I.CheckCost(reservedIron, reservedOil) && BotEconomy.HasBuilder(teamTag))
                {
                    isSuccess = construction.TryBuildPlayerOutpost(brain.Strategy.expansionPolicy);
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

        if (brain.IsOpeningFinished && TacticalCommandManager.I.currentState != TacticalState.Siege && NeedMoreWorkers())
        {
            UnitData workerData = SpawnManager.I.GetUnitDataByType((UnitType)myWorkerId);
            if (workerData != null)
            {
                int workerIron = workerData.ironCost;
                int workerOil = workerData.oilCost;

                bool hasSafeResources = false;
                if (ResourceManager.I != null)
                {
                    bool safeIron = ResourceManager.I.currentIron >= ((long)workerIron + reservedIron);
                    bool safeOil = ResourceManager.I.currentOil >= ((long)workerOil + reservedOil);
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
                if (data != null) SpawnManager.I.GetPurchaseCost(data, "Player", out iron, out oil);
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
                UnitData data = ConstructionManager.I.GetOutpostData(GameManager.I.playerRace);
                if (data != null) { iron = data.ironCost; oil = data.oilCost; }
            }
        }
    }

    public string GetNextItemName()
    {
        if (buildQueue.Count == 0) return "Empty";
        var next = buildQueue.Peek();
        if (next.stepType == BuildStepType.Unit) return next.unitType.ToString();
        if (next.stepType == BuildStepType.Upgrade) return next.upgradeData != null ? next.upgradeData.upgradeName : "Upgrade";
        if (next.stepType == BuildStepType.Expansion) return "Expansion";
        return "Unknown";
    }

    public ResourceType? GetMissingResourceForNextItem()
    {
        if (buildQueue.Count == 0) return null;

        BuildStep next = buildQueue.Peek();
        int ironCost = 0;
        int oilCost = 0;

        CalculateStepCost(next, out ironCost, out oilCost);

        if (ResourceManager.I != null)
        {
            if (ResourceManager.I.currentOil < oilCost) return ResourceType.Oil;
            if (ResourceManager.I.currentIron < ironCost) return ResourceType.Iron;
        }
        return null;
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

    private void ProcessEconomyBalancing()
    {
        economyTimer += Time.deltaTime;
        if (economyTimer < ECONOMY_CHECK_INTERVAL) return;
        economyTimer = 0f;
        if (TacticalCommandManager.I.currentState == TacticalState.Siege) return;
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

    bool CanAffordUnit(int unitId)
    {
        if (SpawnManager.I == null || ResourceManager.I == null) return false;
        UnitData data = SpawnManager.I.GetUnitDataByType((UnitType)unitId);
        if (data == null) return false;
        SpawnManager.I.GetPurchaseCost(data, "Player", out int iron, out int oil);
        return ResourceManager.I.CheckCost(iron, oil);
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
        return SpawnManager.I.TrySpawnPlayerUnit(unitId);
    }

    public int GetQueueCount() => buildQueue.Count;
}