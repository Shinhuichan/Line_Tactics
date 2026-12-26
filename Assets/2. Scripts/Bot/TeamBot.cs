using UnityEngine;
using System.Collections.Generic;

public enum BotResponsiveness { Stubborn, Reactive }
public enum ExpansionPolicy { ForwardBase, SafeExpand }

// 두 편 봇이 함께 쓰는 판단. 편마다 다른 것(종족, 자원, 생산 창구)만 PlayerBot, EnemyBot 이 정한다.
// 봇의 행동을 고칠 때는 여기(그리고 Team* 파일)만 고치면 두 편에 똑같이 적용된다.
public abstract class TeamBot : MonoBehaviour, IStrategyBot
{
    public abstract int Team { get; }              // 0 = 내 편(파랑), 1 = 적(빨강)
    public abstract UnitRace Race { get; }
    public abstract int Iron { get; }
    public abstract int Oil { get; }
    public abstract TacticalState State { get; }
    public abstract void SetState(TacticalState state);
    public abstract bool CanPay(int iron, int oil);
    public abstract bool Spawn(int unitId);
    public abstract bool BuildOutpost(ExpansionPolicy policy);

    // 봇이 이 편의 병력을 움직이는가. 사람이 직접 지휘하면 false.
    public virtual bool Driven => true;
    protected virtual bool Absent => false;        // 이 편에는 봇이 없다(일꾼도 사람이 옮긴다)

    public int Queued => production.GetQueueCount();
    public void Enqueue(BuildStep step) => production.EnqueueStep(step);
    public virtual void Retreat() => tactics.Retreat();
    public bool Advance() => tactics.TryTriggerWave(new AttackWave());

    public BotStrategyData Strategy => activeStrategy;
    public bool IsOpeningFinished => isOpeningFinished;

    // 전체 명령을 듣지 않는 병력이 따를 그 편 봇의 상태와 집결 거점
    public static TacticalState StateOf(string tag) => tag == "Enemy" ? EnemyBot.enemyState : PlayerBot.playerState;
    public static BaseController FrontBaseOf(string tag) => tag == "Enemy" ? EnemyBot.enemyFrontLineBase : PlayerBot.playerFrontLineBase;
    public static Vector3 FrontPosOf(string tag) => tag == "Enemy" ? EnemyBot.enemyFrontLinePos : PlayerBot.playerFrontLinePos;

    [HideInInspector] public TeamProduction production;
    [HideInInspector] public TeamTactics tactics;
    [HideInInspector] public TeamScout scout;

    [Header("🤖 AI Strategy Pools (Random Pick)")]
    public List<BotStrategyData> humanicStrategyPool;
    public List<BotStrategyData> demonicStrategyPool;

    [Header("Current Active Strategy")]
    public BotStrategyData activeStrategy; 

    [Header("Bot Personality")]
    public BotResponsiveness responsiveness = BotResponsiveness.Reactive;
    public string myTeamTag;

    [Header("🛠️ Developer & Tester Options")]
    public bool useDebugOverrides = false;
    public UnitRace debugRaceOverride = UnitRace.Humanic; 
    public BotStrategyData forceSpecificStrategy;

    private Queue<BuildStep> executionQueue = new Queue<BuildStep>();
    private bool isInitialized = false;
    private StrategyDirector director;
    public StrategyDirector Director => director;
    private bool isOpeningFinished = false;
    private bool hasLoadedOpening = false; 
    
    private TacticalState lastTacticalState = TacticalState.Defend;

    private List<BuildStep> runtimeMidGameBuildList = new List<BuildStep>();

    private float workerManageTimer = 0f;
    private const float WORKER_MANAGE_INTERVAL = 1.0f;

    [HideInInspector] public int currentWaveIndex = 0;
    [HideInInspector] public float gameTime = 0f;
    private float lastWaveTime = 0f;

    // 종족은 선택 화면에서 정해지므로, 게임이 시작된 뒤 첫 Update에서 초기화한다.
    void InitializeBot()
    {
        isInitialized = true;
        InitializeStrategy();

        production.Initialize(this);
        tactics.Initialize(this);
        scout.Initialize(this);

        if (Driven) FillProductionQueue();
    }

    void InitializeStrategy()
    {
        if (GameManager.I == null) return;

        UnitRace myRace = Race;

        if (useDebugOverrides)
        {
            myRace = debugRaceOverride;
            Debug.LogWarning($"🤖 [{name}] Debug Mode Active! Forcing Race to: {myRace}");
        }

        List<BotStrategyData> targetPool = (myRace == UnitRace.Demonic) ? demonicStrategyPool : humanicStrategyPool;

        if (!(useDebugOverrides && forceSpecificStrategy != null))
        {
            // 두 봇이 같은 오브젝트에 있어도 편마다 하나씩 쓰도록 따로 붙인다.
            var holder = new GameObject($"[{myTeamTag}Strategy]");
            holder.transform.SetParent(transform);
            director = holder.AddComponent<StrategyDirector>();
            activeStrategy = director.Begin(this, myRace);
        }
        else if (useDebugOverrides && forceSpecificStrategy != null)
        {
            activeStrategy = forceSpecificStrategy;
            Debug.LogWarning($"🤖 [{name}] Strategy Forced: {activeStrategy.name}");
        }
        else
        {
            if (targetPool != null && targetPool.Count > 0)
            {
                int rnd = Random.Range(0, targetPool.Count);
                activeStrategy = targetPool[rnd];
                Debug.Log($"🤖 {name} Selected Strategy: {activeStrategy.name} (Race: {myRace})");
            }
            else
            {
                Debug.LogError($"🚫 [{myRace}] 종족을 위한 전략이 Pool에 없습니다!");
            }
        }

        InitializeRuntimeBuildList();
    }

    void InitializeRuntimeBuildList()
    {
        runtimeMidGameBuildList.Clear();
        if (activeStrategy != null)
        {
            foreach (var step in activeStrategy.midGameComposition)
            {
                runtimeMidGameBuildList.Add(step);
            }
        }
    }

    protected void Update()
    {
        if (!GameManager.I.isGameStarted || GameManager.I.IsGameOver || Versus.Puppet) return;
        if (Absent) return;
        if (!isInitialized) InitializeBot();
        
        gameTime += Time.deltaTime;

        scout.OnUpdate();
        if (!Driven)
        {
            if (director != null) director.Stop();
            tactics.OnManualUpdate();
            return;
        }

        tactics.OnUpdate();
        production.OnUpdate();

        if (director != null) director.Tick(gameTime);
        CheckAttackWaves();
        FillProductionQueue();
        MonitorStrategyStatus();
        
        ManageIdleWorkers();
    }

    void ManageIdleWorkers()
    {
        workerManageTimer += Time.deltaTime;
        if (workerManageTimer < WORKER_MANAGE_INTERVAL) return;
        workerManageTimer = 0f;

        foreach (var unit in UnitController.activeUnits)
        {
            if (unit == null || unit.isDead || !unit.CompareTag(myTeamTag) || unit.mate) continue;
            
            if (!UnitKinds.IsWorker(unit.unitType)) continue;

            WorkerAbility worker = unit.GetComponent<WorkerAbility>();
            if (worker == null) continue;

            if (worker.currentState == WorkerState.Idle)
            {
                bool needsMigration = false;
                
                if (worker.assignedBase == null)
                {
                    needsMigration = true;
                }
                else
                {
                    ResourceNode nearbyNode = worker.assignedBase.GetNearestResourceNode(worker.targetResourceType);
                    if (nearbyNode == null || nearbyNode.currentAmount <= 0)
                    {
                        needsMigration = true;
                    }
                }

                if (needsMigration)
                {
                    BaseController newBase = BaseController.FindNearestBaseWithResource(worker.targetResourceType, myTeamTag, worker.transform.position);

                    if (newBase != null && newBase != worker.assignedBase)
                    {
                        // Debug.Log 삭제 또는 유지
                        worker.TransferBase(newBase);
                        worker.SetStateToMine(worker.targetResourceType);
                    }
                }
            }
        }
    }

    void MonitorStrategyStatus()
    {
        if (activeStrategy == null || activeStrategy.fallbackStrategy == null) return;

        bool shouldSwitch = false;
        string switchReason = "";

        if (activeStrategy.transitionTimeLimit > 0 && gameTime >= activeStrategy.transitionTimeLimit)
        {
            shouldSwitch = true;
            switchReason = "Time Limit Exceeded";
        }

        bool recalled = tactics.TakeRecall();
        if (!shouldSwitch && !recalled && activeStrategy.switchOnAttackFailure)
        {
            if (lastTacticalState == TacticalState.Attack && tactics.currentState == TacticalState.Defend)
            {
                shouldSwitch = true;
                switchReason = "Attack Failed (Retreat)";
            }
        }

        lastTacticalState = tactics.currentState;

        if (shouldSwitch)
        {
            SwitchStrategy(activeStrategy.fallbackStrategy, switchReason);
        }
    }

    public void SwitchStrategy(BotStrategyData newStrategy, string reason)
    {
        if (newStrategy == null) return;
        activeStrategy = newStrategy;
        production.ClearQueue();
        executionQueue.Clear();
        isOpeningFinished = false;
        hasLoadedOpening = false;
        currentWaveIndex = 0; 
        InitializeRuntimeBuildList();
        FillProductionQueue();
    }

    void CheckAttackWaves()
    {
        if (activeStrategy == null || activeStrategy.attackWaves.Count == 0) return;

        AttackWave nextWave = GetNextWave();
        bool isRepeating = currentWaveIndex >= activeStrategy.attackWaves.Count;

        if (isRepeating)
        {
            // 준비된 웨이브를 모두 쓴 뒤에는 마지막 웨이브를 일정 간격으로 반복한다.
            if (activeStrategy.repeatWaveInterval <= 0f) return;
            if (tactics.currentState == TacticalState.Attack) return;
        }

        float earliestTime = isRepeating ? lastWaveTime + activeStrategy.repeatWaveInterval * Difficulty.WaveTiming(Team)
                                         : nextWave.timing * Difficulty.WaveTiming(Team);

        if (gameTime >= earliestTime - AttackJudge.SCOUT_LEAD && tactics.currentState != TacticalState.Attack) AttackJudge.Scout(this);

        if (gameTime >= earliestTime)
        {
            if (tactics.TryTriggerWave(nextWave))
            {
                if (!isRepeating) currentWaveIndex++;
                lastWaveTime = gameTime;
                InitializeRuntimeBuildList(); 
            }
        }
    }

    // 다음에 보낼 웨이브. 목록이 끝났으면 마지막 웨이브를 돌려준다.
    AttackWave GetNextWave()
    {
        int index = Mathf.Min(currentWaveIndex, activeStrategy.attackWaves.Count - 1);
        return activeStrategy.attackWaves[index];
    }

    void FillProductionQueue()
    {
        if (activeStrategy == null) return;

        if (!isOpeningFinished) 
        {
            if (!hasLoadedOpening && activeStrategy.openingBuildOrder.Count > 0)
            {
                foreach (var step in activeStrategy.openingBuildOrder)
                {
                    if (step.stepType == BuildStepType.Unit && step.count > 1)
                        for (int i = 0; i < step.count; i++) executionQueue.Enqueue(step);
                    else
                        executionQueue.Enqueue(step);
                }
                hasLoadedOpening = true; 
            }

            if (executionQueue.Count > 0)
            {
                if (production.GetQueueCount() < 3) production.EnqueueStep(executionQueue.Dequeue());
            }
            else if (production.GetQueueCount() == 0)
            {
                isOpeningFinished = true;
                InitializeRuntimeBuildList();
            }
        }
        else
        {
            if (production.GetQueueCount() < 2 && runtimeMidGameBuildList.Count > 0)
            {
                int remainingIron = GetTotalRemainingIron();
                int currentIron = Iron;
                
                UnitData outpostData = ConstructionManager.I.GetOutpostData(Race);
                int outpostCost = outpostData != null ? outpostData.ironCost : 300;

                bool isCriticalEconomicSituation = (currentIron + remainingIron) <= outpostCost;

                if (isCriticalEconomicSituation)
                {
                    if (ConstructionManager.I.HasFreeSpot())
                    {
                        production.ClearQueue();
                        BuildStep expansionStep = new BuildStep { stepType = BuildStepType.Expansion, weight = 1000f };
                        production.EnqueueStep(expansionStep);
                    }
                    else
                    {
                        // 매 프레임 다시 발동하면 기준 전력이 계속 초기화되므로, 공격 중이 아닐 때만 보낸다.
                        if (tactics.currentState != TacticalState.Attack)
                            tactics.TryTriggerWave(new AttackWave());
                    }
                    return; 
                }

                List<BuildStep> candidates = new List<BuildStep>(runtimeMidGameBuildList);
                float expansionWeight = CalculateExpansionWeight(currentIron, remainingIron, outpostCost);
                if (PartBot.MayExpand(Team)) candidates.Add(new BuildStep { stepType = BuildStepType.Expansion, weight = expansionWeight });

                BuildStep pickedStep = GetWeightedRandomStep(candidates);
                UpdateWeightsForNextWave(pickedStep);

                if (pickedStep.stepType == BuildStepType.Unit)
                    for (int i = 0; i < pickedStep.count; i++) production.EnqueueStep(pickedStep);
                else
                    production.EnqueueStep(pickedStep);
            }
        }
    }

    int GetTotalRemainingIron()
    {
        int total = 0;
        foreach (var baseCtrl in BaseController.activeBases)
        {
            if (baseCtrl != null && baseCtrl.isConstructed && baseCtrl.CompareTag(myTeamTag))
            {
                total += baseCtrl.GetSurroundingResourceAmount(ResourceType.Iron);
            }
        }
        return total;
    }

    float CalculateExpansionWeight(int currentIron, int remainingIron, int outpostCost)
    {
        float weight = activeStrategy.expansionBaseWeight;
        float scarcity = Mathf.Max(0, (outpostCost * 3) - (currentIron + remainingIron)); 
        weight += scarcity * activeStrategy.expansionSensitivity;
        return Mathf.Max(1f, weight * Difficulty.ExpansionWeight(Team) * (ConstructionManager.I != null && ConstructionManager.I.WantsCenter(myTeamTag) ? 1.8f : 1f)); 
    }

    void UpdateWeightsForNextWave(BuildStep pickedStep)
    {
        if (pickedStep.stepType == BuildStepType.Expansion) return; 

        if (activeStrategy.attackWaves.Count == 0) return;
        AttackWave nextWave = GetNextWave();
        
        HashSet<UnitType> missingTypes = new HashSet<UnitType>();
        foreach(var req in nextWave.requiredUnits)
        {
            int currentCount = GetMyUnitCount(req.unitType);
            if (currentCount < req.count) missingTypes.Add(req.unitType);
        }

        if (missingTypes.Count > 0)
        {
            for (int i = 0; i < runtimeMidGameBuildList.Count; i++)
            {
                BuildStep step = runtimeMidGameBuildList[i];
                if (step.stepType == BuildStepType.Unit && missingTypes.Contains(step.unitType))
                {
                    step.weight *= 1.25f; 
                    runtimeMidGameBuildList[i] = step;
                }
            }
        }
    }

    int GetMyUnitCount(UnitType type)
    {
        int count = 0;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit != null && !unit.isDead && !unit.mate && unit.CompareTag(myTeamTag) && unit.unitType == type)
                count++;
        }
        if (SpawnManager.I != null) count += SpawnManager.I.QueuedCount(myTeamTag, type); // 예약한 것도 센다
        return count;
    }

    BuildStep GetWeightedRandomStep(List<BuildStep> options)
    {
        if (options == null || options.Count == 0) return default;
        float totalWeight = 0;
        foreach (var step in options) totalWeight += (step.weight <= 0) ? 1 : step.weight;
        float rnd = Random.Range(0, totalWeight);
        foreach (var step in options)
        {
            float w = (step.weight <= 0) ? 1 : step.weight;
            if (rnd < w) return step;
            rnd -= w;
        }
        return options[0]; 
    }
}