using UnityEngine;
using System.Collections.Generic;

public class PlayerBot : MonoBehaviour, IStrategyBot
{
    public int Team => 0;
    public TacticalState State => TacticalCommandManager.I != null ? TacticalCommandManager.I.currentState : TacticalState.Defend;
    public int Queued => production.GetQueueCount();
    public void Enqueue(BuildStep step) => production.EnqueueStep(step);
    public void Retreat()
    {
        if (autoPlay && tactics != null) tactics.Retreat();
        else if (TacticalCommandManager.I != null) TacticalCommandManager.I.SetState(TacticalState.Defend);
    }
    public bool Advance() => tactics.TryTriggerWave(new AttackWave());
    private StrategyDirector director;

    [HideInInspector] public PlayerProductionManager production;
    [HideInInspector] public PlayerTacticsManager tactics;
    [HideInInspector] public PlayerScoutManager scout;

    [Header("🤖 AI Strategy Pools")]
    public List<BotStrategyData> humanicStrategyPool;
    public List<BotStrategyData> demonicStrategyPool;

    [Header("Current Active Strategy")]
    public BotStrategyData activeStrategy; 

    [Header("Settings")]
    public string myTeamTag = "Player";

    [Header("🛠️ Developer & Tester Options")]
    [Tooltip("켜면 플레이어 쪽도 봇이 생산과 지휘를 합니다. 시험용입니다.")]
    public bool autoPlay = false;
    public static bool AutoPlaying => _instance != null && _instance.autoPlay;
    public bool useDebugOverrides = false;
    public UnitRace debugRaceOverride = UnitRace.Humanic; 
    public BotStrategyData forceSpecificStrategy;

    private Queue<BuildStep> executionQueue = new Queue<BuildStep>();
    private bool isInitialized = false;
    private bool isOpeningFinished = false;
    private bool hasLoadedOpening = false; 
    
    private TacticalState lastTacticalState = TacticalState.Defend;

    // ⚖️ 런타임 가중치 관리 리스트
    private List<BuildStep> runtimeMidGameBuildList = new List<BuildStep>();

    // 👷 [신규] 일꾼 관리 타이머
    private float workerManageTimer = 0f;
    private const float WORKER_MANAGE_INTERVAL = 1.0f; 

    [HideInInspector] public int currentWaveIndex = 0;
    [HideInInspector] public float gameTime = 0f;
    private float lastWaveTime = 0f;

    private static PlayerBot _instance;
    
    public BotStrategyData Strategy => activeStrategy;
    public bool IsOpeningFinished => isOpeningFinished;

    void Awake()
    {
        _instance = this;
        production = GetComponent<PlayerProductionManager>() ?? gameObject.AddComponent<PlayerProductionManager>();
        tactics = GetComponent<PlayerTacticsManager>() ?? gameObject.AddComponent<PlayerTacticsManager>();
        scout = GetComponent<PlayerScoutManager>() ?? gameObject.AddComponent<PlayerScoutManager>();
    }

    // 종족은 선택 화면에서 정해지므로, 게임이 시작된 뒤 첫 Update에서 초기화한다.
    void InitializeBot()
    {
        isInitialized = true;
        InitializeStrategy();

        production.Initialize(this);
        tactics.Initialize(this);
        scout.Initialize(this);

        if (autoPlay) FillProductionQueue();
    }

    void InitializeStrategy()
    {
        if (GameManager.I == null) return;

        UnitRace myRace = GameManager.I.playerRace;

        if (useDebugOverrides)
        {
            myRace = debugRaceOverride;
            Debug.LogWarning($"🤖 [PlayerBot] Debug Mode Active! Forcing Race to: {myRace}");
        }

        List<BotStrategyData> targetPool = (myRace == UnitRace.Demonic) ? demonicStrategyPool : humanicStrategyPool;

        if (!(useDebugOverrides && forceSpecificStrategy != null))
        {
            director = FindDirector();
            activeStrategy = director.Begin(this, myRace);
        }
        else if (useDebugOverrides && forceSpecificStrategy != null)
        {
            activeStrategy = forceSpecificStrategy;
            Debug.LogWarning($"🤖 [PlayerBot] Strategy Forced: {activeStrategy.name}");
        }
        else
        {
            if (targetPool != null && targetPool.Count > 0)
            {
                int rnd = Random.Range(0, targetPool.Count);
                activeStrategy = targetPool[rnd];
                Debug.Log($"🤖 PlayerBot Selected Strategy: {activeStrategy.name} (Race: {myRace})");
            }
            else
            {
                Debug.LogError($"🚫 [{myRace}] PlayerBot Strategy Pool is Empty!");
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

    void Update()
    {
        if (!GameManager.I.isGameStarted || GameManager.I.IsGameOver || Versus.Puppet) return;
        if (!isInitialized) InitializeBot();
        
        gameTime += Time.deltaTime;

        scout.OnUpdate();
        // 플레이어는 직접 조작한다. 봇 대 봇 시험 때만 autoPlay를 켠다.
        if (!autoPlay)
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

        // 👷 [신규] 일꾼 자동 관리 (Bot 명령)
        ManageIdleWorkers();
    }

    // 👷 [신규] 일꾼 스마트 관리 로직 (EnemyBot과 동일)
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
                        Debug.Log($"🤖 [PlayerBot] Idle Worker ({unit.name}) detected! Relocating to {newBase.name}.");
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

        if (!shouldSwitch && activeStrategy.switchOnAttackFailure && TacticalCommandManager.I != null)
        {
            TacticalState currentState = TacticalCommandManager.I.currentState;
            if (lastTacticalState == TacticalState.Attack && currentState == TacticalState.Defend)
            {
                shouldSwitch = true;
                switchReason = "Attack Failed (Retreat)";
            }
            lastTacticalState = currentState;
        }

        if (shouldSwitch)
        {
            SwitchStrategy(activeStrategy.fallbackStrategy, switchReason);
        }
    }

    // 두 봇이 같은 오브젝트에 있어도 편마다 하나씩 쓰도록 따로 붙인다.
    private StrategyDirector FindDirector()
    {
        var holder = new GameObject("[PlayerStrategy]");
        holder.transform.SetParent(transform);
        return holder.AddComponent<StrategyDirector>();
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
            if (TacticalCommandManager.I != null && TacticalCommandManager.I.currentState == TacticalState.Attack) return;
        }

        float earliestTime = isRepeating ? lastWaveTime + activeStrategy.repeatWaveInterval * Difficulty.WaveTiming(0)
                                         : nextWave.timing * Difficulty.WaveTiming(0);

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
                Debug.Log("🤖 PlayerBot: Opening Finished. Switching to Macro Mode.");
                InitializeRuntimeBuildList();
            }
        }
        else
        {
            // 2. 중반 운영 (스마트 확장 로직)
            if (production.GetQueueCount() < 2 && runtimeMidGameBuildList.Count > 0)
            {
                // ⛺ [스마트 확장 체크]
                int remainingIron = GetTotalRemainingIron();
                int currentIron = ResourceManager.I != null ? ResourceManager.I.currentIron : 0;
                
                UnitData outpostData = ConstructionManager.I.GetOutpostData(GameManager.I.playerRace);
                int outpostCost = outpostData != null ? outpostData.ironCost : 300;

                bool isCriticalEconomicSituation = (currentIron + remainingIron) <= outpostCost;

                if (isCriticalEconomicSituation)
                {
                    if (ConstructionManager.I.HasFreeSpot())
                    {
                        Debug.Log("🤖 [PlayerBot] Critical Economy! Forcing Expansion.");
                        production.ClearQueue();
                        BuildStep expansionStep = new BuildStep { stepType = BuildStepType.Expansion, weight = 1000f };
                        production.EnqueueStep(expansionStep);
                    }
                    else
                    {
                        // 상태만 바꾸면 기준 전력이 0이라 곧바로 후퇴하므로, EnemyBot처럼 웨이브로 보낸다.
                        if (TacticalCommandManager.I != null && TacticalCommandManager.I.currentState != TacticalState.Attack)
                        {
                            Debug.Log("🤖 [PlayerBot] No Land Left! All-In Attack Triggered!");
                            tactics.TryTriggerWave(new AttackWave());
                        }
                    }
                    return; 
                }

                List<BuildStep> candidates = new List<BuildStep>(runtimeMidGameBuildList);
                float expansionWeight = CalculateExpansionWeight(currentIron, remainingIron, outpostCost);
                candidates.Add(new BuildStep { stepType = BuildStepType.Expansion, weight = expansionWeight });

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
        return Mathf.Max(1f, weight * Difficulty.ExpansionWeight(0) * (ConstructionManager.I != null && ConstructionManager.I.WantsCenter("Player") ? 1.8f : 1f)); 
    }

    void UpdateWeightsForNextWave(BuildStep pickedStep)
    {
        if (pickedStep.stepType == BuildStepType.Expansion) return;

        if (activeStrategy.attackWaves.Count == 0) return;
        AttackWave nextWave = GetNextWave();
        
        bool isRequiredAndMissing = false;

        if (pickedStep.stepType == BuildStepType.Unit)
        {
            foreach (var req in nextWave.requiredUnits)
            {
                if (req.unitType == pickedStep.unitType)
                {
                    int currentCount = GetMyUnitCount(req.unitType);
                    if (currentCount <= req.count) isRequiredAndMissing = true;
                    break;
                }
            }
        }

        if (!isRequiredAndMissing)
        {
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
    }

    int GetMyUnitCount(UnitType type)
    {
        int count = 0;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit != null && !unit.isDead && unit.CompareTag(myTeamTag) && !unit.mate && unit.unitType == type)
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