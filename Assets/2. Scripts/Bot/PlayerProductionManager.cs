using UnityEngine;
using System.Collections; // IEnumerator 사용을 위해 추가
using System.Collections.Generic;
using System.Linq;

public class PlayerProductionManager : MonoBehaviour
{
    private PlayerBot brain;
    private Queue<BuildStep> buildQueue = new Queue<BuildStep>();
    
    private float spawnTimer = 0f;
    private const float SPAWN_INTERVAL = 1.0f; // 적 보통 난이도와 같은 행동 간격 
    private int myWorkerId = -1;

    private float economyTimer = 0f;
    private const float ECONOMY_CHECK_INTERVAL = 1.0f; 

    private WorkerCare care;
    private float workerTimer;
    private bool savingForWorker, savingForBase, guarding;
    public WorkerCare Workers => care;

    public void Initialize(PlayerBot bot)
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

    // 🛑 [문제 해결] 건설 완료 이벤트 핸들러
    private void OnBaseBuiltHandler(BaseController builtBase)
    {
        if (brain == null || !builtBase.CompareTag(brain.myTeamTag)) return; // 사람이 지휘하는 편은 봇을 켜지 않는다

        // 코루틴으로 한 박자 늦게 명령을 내려서, WorkerAbility의 Idle 전환을 덮어씀
        StartCoroutine(AssignWorkerToMineRoutine(builtBase));
    }

    // 🌟 [신규] 프레임 지연 명령 코루틴
    IEnumerator AssignWorkerToMineRoutine(BaseController builtBase)
    {
        // WorkerAbility가 내부적으로 상태를 Idle로 바꿀 시간을 줌 (1프레임 대기)
        yield return null; 

        WorkerAbility builder = FindWorkerNearBase(builtBase);

        if (builder != null)
        {
            ResourceType targetRes = ResourceType.Iron;
            if (builtBase.currentTask == BaseTask.Oil) targetRes = ResourceType.Oil;

            builder.SetStateToMine(targetRes);
            Debug.Log($"🤖 [PlayerBot] Worker forced to mine {targetRes} at {builtBase.name} (Delayed)");
        }
    }

    WorkerAbility FindWorkerNearBase(BaseController baseCtrl)
    {
        float searchRadius = 5.0f; // 범위 약간 넓힘
        Collider2D[] hits = Physics2D.OverlapCircleAll(baseCtrl.transform.position, searchRadius);
        
        foreach(var hit in hits)
        {
            WorkerAbility w = hit.GetComponent<WorkerAbility>();
            if (w != null && w.CompareTag(brain.myTeamTag))
            {
                // Idle 상태인 일꾼을 우선적으로 찾음 (방금 건설 끝내서 Idle이 되었을 테니까)
                if (w.currentState == WorkerState.Idle) return w;
            }
        }
        // Idle이 없으면 아무거나 리턴
        return hits.Select(h => h.GetComponent<WorkerAbility>())
                   .FirstOrDefault(w => w != null && w.CompareTag(brain.myTeamTag));
    }

    public void ClearQueue()
    {
        buildQueue.Clear();
        Debug.Log("[PlayerProduction] 🧹 Build Queue Cleared! (Strategy Switch)");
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
        if (brain.autoPlay) CastleCare.Run(brain.myTeamTag);
        if (brain.autoPlay) SurrenderCare.Run(brain.myTeamTag, care.Count);
        if (brain.autoPlay && Difficulty.Researches(0)) RaceUpgrades.BotStorage(brain.myTeamTag);
        savingForBase = brain.autoPlay && ExpansionCare.Run(brain.myTeamTag, brain.Strategy.expansionPolicy);
        bool mayHire = !savingForBase || care.Count < WorkerCare.Core(brain.myTeamTag);
        savingForWorker = care.Produce(brain.Strategy.idealWorkerCount, (UnitType)myWorkerId, mayHire, out bool bought) && !savingForBase;
        if (bought) {  }
        guarding = brain.autoPlay && BotHelpers.Threatened(brain.myTeamTag);
        if (guarding) savingForWorker = savingForBase = false;
    }

    public void OnUpdate()
    {
        CareForWorkers();
        ProcessProductionQueue();
        ProcessEconomyBalancing();
    }

    void IdentifyMyWorkerType()
    {
        myWorkerId = (int)UnitKinds.Worker(GameManager.I != null ? GameManager.I.playerRace : UnitRace.Humanic);
    }

    public void EnqueueStep(BuildStep step)
    {
        buildQueue.Enqueue(BotHelpers.Useful(step, brain.myTeamTag));
    }

    private void ProcessProductionQueue()
    {
        spawnTimer += Time.deltaTime;
        if (spawnTimer < (brain.autoPlay ? Difficulty.Interval(0) : SPAWN_INTERVAL)) return;

        int reservedIron = 0;
        int reservedOil = 0;
        if (buildQueue.Count > 0)
        {
            CalculateStepCost(buildQueue.Peek(), out reservedIron, out reservedOil);
        }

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

                if (CanAffordUnit((int)nextStep.unitType))
                {
                    if (TryPurchaseUnit((int)nextStep.unitType)) isSuccess = true;
                }
            }
            else if (nextStep.stepType == BuildStepType.Upgrade)
            {
                if (nextStep.upgradeData != null && (!brain.autoPlay || Difficulty.Researches(0)))
                {
                    if (UpgradeManager.I.IsUnlocked(nextStep.upgradeData, teamTag) ||
                        UpgradeManager.I.IsResearching(nextStep.upgradeData, teamTag))
                    {
                        buildQueue.Dequeue();
                        return;
                    }

                    if (!UpgradeManager.I.IsResearchable(nextStep.upgradeData, teamTag))
                    {
                         buildQueue.Dequeue(); 
                         return;
                    }

                    if (ResourceManager.I.CheckCost(nextStep.upgradeData.ironCost, nextStep.upgradeData.oilCost))
                    {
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

                UnitData outpostData = ConstructionManager.I.GetOutpostData(GameManager.I.playerRace);
                if (outpostData != null)
                {
                    if (ResourceManager.I.CheckCost(outpostData.ironCost, outpostData.oilCost))
                    {
                        bool built = ConstructionManager.I.TryBuildPlayerOutpost(brain.Strategy.expansionPolicy);
                        if (built) 
                        {
                            isSuccess = true;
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
                Difficulty.Used(0);
                return;
            }

            if (isSuccess)
            {
                buildQueue.Dequeue();
                spawnTimer = 0f;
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

    bool CanAffordUnit(int unitId)
    {
        if (SpawnManager.I == null || ResourceManager.I == null) return false;
        UnitData data = SpawnManager.I.GetUnitDataByType((UnitType)unitId);
        if (data == null) return false;
        return ResourceManager.I.CheckCost(data.ironCost, data.oilCost);
    }

    public bool TryPurchaseUnit(int unitId)
    {
        // 예약 칸이 가득하면 빈 칸이 날 때까지 기다린다(성채 수비병은 예약을 쓰지 않는다).
        if (SpawnManager.I != null && !UnitKinds.IsCastle((UnitType)unitId) && SpawnManager.I.Orders("Player").Count >= GameRules.QUEUE_LIMIT) return false;
        if (SpawnManager.I == null) return false;
        return SpawnManager.I.TrySpawnPlayerUnit(unitId);
    }

    public int GetQueueCount() => buildQueue.Count;
}