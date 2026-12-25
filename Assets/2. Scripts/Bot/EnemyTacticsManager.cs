using UnityEngine;
using System.Collections.Generic;

public class EnemyTacticsManager : MonoBehaviour
{
    private EnemyBot brain;
    private float tacticsTimer = 0f;
    private float siegeCooldown = 0f;

    // 🏳️ [신규] 후퇴 판단용 변수
    private float initialWavePower = 0f;      // 공격 시작 시점의 아군 총 전력
    private float currentRetreatThreshold = 0f; // 현재 웨이브의 후퇴 임계값 (0~1)

    // 🌟 [수정] 자체 변수 대신 EnemyCommandManager 참조 (PlayerBot 구조와 통일)
    // 외부(EnemyBot 등)에서 currentState를 참조해도 문제 없도록 프로퍼티로 연결
    public TacticalState currentState
    {
        get 
        { 
            if (EnemyCommandManager.I == null) return TacticalState.Defend;
            return EnemyCommandManager.I.currentState; 
        }
        private set 
        {
            if (EnemyCommandManager.I != null) EnemyCommandManager.I.SetState(value);
        }
    }

    [Header("전선 관리")]
    public Vector3 enemyFrontLinePos; 
    public BaseController currentFrontBase;

    public void Initialize(EnemyBot bot)
    {
        this.brain = bot;
        
        // CommandManager 초기화 확인 (없으면 생성됨)
        if (EnemyCommandManager.I == null)
        {
            GameObject mgrObj = new GameObject("EnemyCommandManager");
            mgrObj.AddComponent<EnemyCommandManager>();
        }

        // 초기 상태 설정
        if (EnemyCommandManager.I != null)
            EnemyCommandManager.I.SetState(TacticalState.Defend);

        UpdateFrontline();
    }

    public void OnUpdate()
    {
        if (siegeCooldown > 0) siegeCooldown -= Time.deltaTime;

        tacticsTimer += Time.deltaTime;
        if (tacticsTimer >= 0.5f) 
        {
            tacticsTimer = 0f;
            DecideTacticalState();
            UpdateFrontline(); 
        }
    }

    // 🌟 [핵심 수정] 건설 중인 기지를 최우선 방어 지점으로 설정하여 오락가락 방지
    void UpdateFrontline()
    {
        // 1. 건설 중인 아군 기지가 있는지 먼저 확인 (최우선 순위)
        if (currentState == TacticalState.Defend && Difficulty.Defends(1))
        {
            BaseController threatened = BotHelpers.FindThreatenedBase(brain.myTeamTag);
            if (threatened != null)
            {
                currentFrontBase = threatened;
                enemyFrontLinePos = threatened.transform.position;
                RallyTroopsToFrontline();
                return;
            }
        }

        BaseController constructionBase = null;
        foreach (var baseCtrl in BaseController.activeBases)
        {
            if (baseCtrl == null) continue;
            // 내 기지이고, 아직 건설이 안 끝났다면
            if (baseCtrl.CompareTag(brain.myTeamTag) && !baseCtrl.isConstructed)
            {
                constructionBase = baseCtrl;
                break; // 하나라도 찾으면 즉시 해당 위치 사수
            }
        }

        if (constructionBase != null)
        {
            currentFrontBase = constructionBase;
            enemyFrontLinePos = constructionBase.transform.position;
            return; // 🛑 더 계산하지 않고 리턴 (전선 고정)
        }

        // 2. 건설 중인 기지가 없다면 기존 로직대로 "적과 가장 가까운 기지" 탐색
        Vector3 targetPos = Vector3.zero;
        if (brain.scout != null && brain.scout.primaryTargetPos != Vector3.zero)
        {
            targetPos = brain.scout.primaryTargetPos;
        }
        else
        {
            GameObject playerBase = GameObject.FindGameObjectWithTag("Player");
            if (playerBase != null) targetPos = playerBase.transform.position;
        }

        BaseController bestBase = null;
        float minDst = Mathf.Infinity;

        foreach (var baseCtrl in BaseController.activeBases)
        {
            if (baseCtrl == null) continue; 
            if (!baseCtrl.CompareTag(brain.myTeamTag)) continue;

            float dst = Vector3.Distance(baseCtrl.transform.position, targetPos);
            if (dst < minDst)
            {
                minDst = dst;
                bestBase = baseCtrl;
            }
        }

        if (bestBase != null)
        {
            currentFrontBase = bestBase;
            enemyFrontLinePos = bestBase.transform.position;
        }
        else
        {
            enemyFrontLinePos = transform.position;
        }
    }

    void RallyTroopsToFrontline()
    {
        if (currentFrontBase == null) return;

        foreach (var unit in UnitController.activeUnits)
        {
            if (unit == null || unit.isDead || !unit.CompareTag(brain.myTeamTag) || unit.mate) continue;
            
            if (UnitKinds.IsWorker(unit.unitType)) continue;
            if (UnitKinds.IsFixed(unit.unitType)) continue;

            float distToFront = Vector3.Distance(unit.transform.position, enemyFrontLinePos);
            
            if (distToFront > 8.0f) 
            {
                unit.SetStateToAttackMove(unit.DefendPosition(currentFrontBase.transform));
            }
        }
    }

    public void ForceUpdateFrontline()
    {
        UpdateFrontline();
        RallyTroopsToFrontline();
        Debug.Log("⚔️ [EnemyTactics] Frontline Force Updated via Construction Event.");
    }

    public bool TryTriggerWave(AttackWave wave)
    {
        if (!Difficulty.Ready(1) || StrategyDirector.Regrouping(1)) return false;
        if (wave.requiredArmy > 0)
        {
            int army = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.CompareTag(brain.myTeamTag) && !u.mate && !u.IsStaticUnit &&
                    !UnitKinds.IsWorker(u.unitType)) army++;
            if (army < Difficulty.AttackArmy(1, wave.requiredArmy)) return false;
        }

        // 1. 유닛 수량 충족 여부 확인
        if (wave.requiredUnits != null && wave.requiredUnits.Count > 0)
        {
            foreach (var pair in wave.requiredUnits)
            {
                int currentCount = CountMyUnit(pair.unitType);
                if (currentCount < pair.count) return false; 
            }
        }

        // 2. 전력 비율 확인 (Power Ratio)
        if (wave.requiredPowerRatio > 0)
        {
            // 🌟 [수정] 적 전력이 0이면 (전멸 혹은 극초반) 무조건 공격 가능 (Infinite Ratio)
            if (brain.scout.enemyTotalPower > 0)
            {
                float myPower = CalculateMyCombatPower();
                float ratio = myPower / brain.scout.enemyTotalPower;

                if (ratio < wave.requiredPowerRatio) return false; 
            }
        }

        // 🏳️ [신규] 공격 시작 전, 현재 전력과 후퇴 기준 저장
        initialWavePower = CalculateMyCombatPower();
        currentRetreatThreshold = wave.retreatThreshold;

        LaunchAllOutAttack();
        Difficulty.Used(1);
        return true;
    }

    public void Retreat()
    {
        if (EnemyCommandManager.I != null) EnemyCommandManager.I.SetState(TacticalState.Defend);
        // 적 기지로 향하던 공격 이동을 취소해야 실제로 돌아온다.
        foreach (var unit in UnitController.activeUnits)
            if (unit != null && unit.CompareTag(brain.myTeamTag) && !unit.mate) unit.CancelAttackMove();
    }

    void LaunchAllOutAttack()
    {
        Debug.Log($"⚔️ [EnemyBot] All-Out Attack Triggered! (Initial Power: {initialWavePower:F1}, Retreat At: {currentRetreatThreshold * 100}%)");
        
        // 🌟 [수정] CommandManager를 통해 상태 변경
        if (EnemyCommandManager.I != null)
            EnemyCommandManager.I.SetState(TacticalState.Attack);

        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.CompareTag(brain.myTeamTag) && !unit.mate && !unit.isDead)
            {
                if (!UnitKinds.IsWorker(unit.unitType) && 
                    !UnitKinds.IsFixed(unit.unitType))
                {
                    Vector3 target = brain.scout.primaryTargetPos;
                    unit.SetStateToAttackMove(target);
                }
            }
        }
    }

    void DecideTacticalState()
    {
        TacticalState current = (EnemyCommandManager.I != null) ? EnemyCommandManager.I.currentState : TacticalState.Defend;

        if (current == TacticalState.Attack)
        {
            float currentPower = CalculateMyCombatPower();
            
            // 🏳️ [신규] 전력 손실 비율 계산 및 후퇴 판단
            // 초기 전력이 0이었다면(오류 등) 0으로 처리, 아니면 현재 비율 계산
            float powerRatio = (initialWavePower > 0) ? (currentPower / initialWavePower) : 0f;

            // 현재 전력 비율이 설정된 임계값 이하라면 후퇴 (예: 100으로 시작, 0.5 설정 시 50 되면 후퇴)
            // 단, 전력이 아예 없으면(0) 무조건 후퇴
            if (currentPower <= 0 || powerRatio <= currentRetreatThreshold)
            {
                 Debug.Log($"🏳️ [EnemyBot] Retreating! Power dropped to {powerRatio * 100:F1}% (Threshold: {currentRetreatThreshold * 100}%)");
                 
                 StrategyDirector.FellBack(1);
                 if (EnemyCommandManager.I != null)
                    EnemyCommandManager.I.SetState(TacticalState.Defend);

                 // 적 기지로 향하던 공격 이동을 취소해야 실제로 돌아온다.
                 foreach (var unit in UnitController.activeUnits)
                 {
                     if (unit != null && unit.CompareTag(brain.myTeamTag) && !unit.mate) unit.CancelAttackMove();
                 }
            }
            return;
        }

        bool underAttack = IsBaseUnderAttack();

        if (underAttack)
        {
             if (EnemyCommandManager.I != null)
                EnemyCommandManager.I.SetState(TacticalState.Defend);
        }
        else
        {
            RallyTroopsToFrontline();
        }
    }

    bool IsBaseUnderAttack()
    {
        foreach (var baseCtrl in BaseController.activeBases)
        {
            if (baseCtrl.CompareTag(brain.myTeamTag))
            {
                if (CalculateLocalEnemyPower(baseCtrl.transform.position, 15f) > 0)
                    return true;
            }
        }
        return false;
    }

    float CalculateLocalEnemyPower(Vector3 center, float radius)
    {
        float power = 0f;
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius);
        foreach (var hit in hits)
        {
            if (hit.CompareTag("Player")) 
            {
                UnitController unit = hit.GetComponent<UnitController>();
                if (unit != null && !unit.isDead)
                    power += GetUnitPower(unit);
            }
        }
        return power;
    }

    public float CalculateMyCombatPower()
    {
        float total = 0f;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.CompareTag(brain.myTeamTag) && !unit.mate && !unit.isDead)
            {
                if (UnitKinds.IsWorker(unit.unitType)) continue;
                total += GetUnitPower(unit);
            }
        }
        return total;
    }

    float GetUnitPower(UnitController unit)
    {
        if (UnitKinds.IsFixed(unit.unitType))
            return 0f;

        float power = unit.currentHP * 0.1f + unit.attackDamage;
        return power;
    }

    int CountMyUnit(UnitType type)
    {
        int count = 0;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.CompareTag(brain.myTeamTag) && !unit.mate && !unit.isDead && unit.unitType == type)
            {
                count++;
            }
        }
        return count;
    }
}