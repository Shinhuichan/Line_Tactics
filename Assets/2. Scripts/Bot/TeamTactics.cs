using UnityEngine;
using System.Collections.Generic;

// 두 편 봇의 전술. PlayerTacticsManager 는 사람이 직접 지휘할 때의 일만 더한다.
public abstract class TeamTactics : MonoBehaviour
{
    protected TeamBot brain;
    private float tacticsTimer = 0f;
    private float siegeCooldown = 0f;

    // 🏳️ [신규] 후퇴 판단용 변수
    private float initialWavePower = 0f;      // 공격 시작 시점의 아군 총 전력
    private float currentRetreatThreshold = 0f; // 현재 웨이브의 후퇴 임계값 (0~1)

    public TacticalState currentState => brain != null ? brain.State : TacticalState.Defend;

    // ───── 회군 ─────
    // 공격 중에 성채가 위험하면 후퇴 명령으로 돌아온다. 사람이 누르는 후퇴와 같은 명령이고 유닛 행동은 바꾸지 않는다.
    // 새/옛 BOT 대전으로 더 강한 것이 확인되기 전까지 꺼 둔다. 1 = 내 편, 2 = 적
    public static int RecallTeams = 0;
    public static readonly int[] Recalls = new int[2]; // 모의 시험 확인용
    private const float CASTLE_RANGE = 15f, DANGER = 150f, MARGIN = 1.2f, FINISH_RANGE = 12f;
    private bool recalled;

    // 방금 물러난 것이 회군이었는지 한 번만 알려 준다(공격 실패로 세지 않는다).
    public bool TakeRecall()
    {
        bool was = recalled;
        recalled = false;
        return was;
    }

    private bool CastleInDanger()
    {
        if ((RecallTeams & (1 << brain.Team)) == 0 || Difficulty.Of(brain.Team) == Difficulty.Level.Easy) return false;
        float air = ArmyPower.Air(Foe, brain.Team);
        foreach (var castle in BaseController.activeBases)
        {
            if (castle == null || castle.isOutpost || !castle.CompareTag(brain.myTeamTag)) continue;
            float theirs = 0f, mine = 0f;
            foreach (var u in UnitController.activeUnits)
            {
                if (!ArmyPower.Counts(u) || (u.transform.position - castle.transform.position).sqrMagnitude > CASTLE_RANGE * CASTLE_RANGE) continue;
                if (u.CompareTag(brain.myTeamTag)) mine += ArmyPower.Of(u, 0f);
                else if (FogOfWar.Sees(brain.Team, u.transform.position)) theirs += ArmyPower.Of(u, 0f);
            }
            if (theirs >= DANGER && theirs > mine * MARGIN && !AboutToWin(castle)) return true;
        }
        return false;
    }

    // 내 병력이 이미 상대 성채 앞에 있고 그쪽 성채가 더 많이 깎였으면 돌아가지 않고 끝낸다.
    private bool AboutToWin(BaseController home)
    {
        float mine = home.currentHP / home.maxHP;
        foreach (var castle in BaseController.activeBases)
        {
            if (castle == null || castle.isOutpost || !castle.CompareTag(Foe) || castle.currentHP / castle.maxHP >= mine * 0.8f) continue;
            foreach (var u in UnitController.activeUnits)
                if (ArmyPower.Counts(u) && u.CompareTag(brain.myTeamTag) && !u.mate &&
                    (u.transform.position - castle.transform.position).sqrMagnitude < FINISH_RANGE * FINISH_RANGE) return true;
        }
        return false;
    }

    [Header("전선 관리")]
    public Vector3 frontLinePos; 
    public BaseController currentFrontBase;

    public virtual void Initialize(TeamBot bot)
    {
        this.brain = bot;
        if (!brain.Driven) return;
        brain.SetState(TacticalState.Defend);
        UpdateFrontline();
    }

    private string Foe => brain.Team == 0 ? "Enemy" : "Player";

    // 사람이 직접 지휘할 때 (PlayerTacticsManager)
    public virtual void OnManualUpdate() { }

    public void OnUpdate()
    {
        if (siegeCooldown > 0) siegeCooldown -= Time.deltaTime;

        tacticsTimer += Time.deltaTime;
        if (tacticsTimer >= 0.5f) 
        {
            tacticsTimer = 0f;
            DecideTacticalState();
            ExpansionScout.Drive(brain);
            UpdateFrontline(); 
        }
    }

    // 🌟 [핵심 수정] 건설 중인 기지를 최우선 방어 지점으로 설정하여 오락가락 방지
    protected void UpdateFrontline()
    {
        // 1. 건설 중인 아군 기지가 있는지 먼저 확인 (최우선 순위)
        if (currentState == TacticalState.Defend && Difficulty.Defends(brain.Team))
        {
            BaseController threatened = BotHelpers.FindThreatenedBase(brain.myTeamTag);
            if (threatened != null)
            {
                currentFrontBase = threatened;
                frontLinePos = threatened.transform.position;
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
            frontLinePos = constructionBase.transform.position;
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
            GameObject foeBase = GameObject.FindGameObjectWithTag(Foe);
            if (foeBase != null) targetPos = foeBase.transform.position;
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
            frontLinePos = bestBase.transform.position;
        }
        else
        {
            frontLinePos = transform.position;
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

            float distToFront = Vector3.Distance(unit.transform.position, frontLinePos);
            
            if (distToFront > 8.0f) 
            {
                unit.SetStateToAttackMove(unit.DefendPosition(currentFrontBase.transform));
            }
        }
    }

    public void ForceUpdateFrontline()
    {
        if (!brain.Driven) return;
        UpdateFrontline();
        RallyTroopsToFrontline();
        Debug.Log("⚔️ [BotTactics] Frontline Force Updated via Construction Event.");
    }

    public bool TryTriggerWave(AttackWave wave)
    {
        if (!Difficulty.Ready(brain.Team) || StrategyDirector.Regrouping(brain.Team) || CastleInDanger()) return false;
        if (wave.requiredArmy > 0)
        {
            int army = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.CompareTag(brain.myTeamTag) && !u.mate && !u.IsStaticUnit &&
                    !UnitKinds.IsWorker(u.unitType)) army++;
            if (army < Difficulty.AttackArmy(brain.Team, wave.requiredArmy)) return false;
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

        // 정해진 시각의 공격은 본 것을 따져 보고 나선다(AttackJudge).
        if (wave.requiredArmy > 0 && (AttackJudge.Parts & 7) != 0 && !AttackJudge.Ready(brain, CalculateMyCombatPower())) return false;

        // 🏳️ [신규] 공격 시작 전, 현재 전력과 후퇴 기준 저장
        RecordWave(wave.retreatThreshold);

        LaunchAllOutAttack();
        Difficulty.Used(brain.Team);
        return true;
    }

    protected void RecordWave(float retreatThreshold)
    {
        expedition.Clear();
        foreach (var u in UnitController.activeUnits)
            if (ArmyPower.Counts(u) && u.CompareTag(brain.myTeamTag) && !u.mate) expedition.Add(u);
        initialWavePower = ExpeditionPower();
        currentRetreatThreshold = retreatThreshold;
    }

    public void Retreat()
    {
        brain.SetState(TacticalState.Defend);
        // 적 기지로 향하던 공격 이동을 취소해야 실제로 돌아온다.
        foreach (var unit in UnitController.activeUnits)
            if (unit != null && unit.CompareTag(brain.myTeamTag) && !unit.mate) unit.CancelAttackMove();
    }

    void LaunchAllOutAttack()
    {
        Debug.Log($"⚔️ [{brain.name}] All-Out Attack Triggered! (Initial Power: {initialWavePower:F1}, Retreat At: {currentRetreatThreshold * 100}%)");
        
        // 🌟 [수정] CommandManager를 통해 상태 변경
        brain.SetState(TacticalState.Attack);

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
        TacticalState current = currentState;

        if (current == TacticalState.Attack)
        {
            if (CastleInDanger())
            {
                recalled = true;
                Recalls[brain.Team]++;
                Retreat();
                return;
            }

            float currentPower = ExpeditionPower();
            
            // 🏳️ [신규] 전력 손실 비율 계산 및 후퇴 판단
            // 초기 전력이 0이었다면(오류 등) 0으로 처리, 아니면 현재 비율 계산
            float powerRatio = (initialWavePower > 0) ? (currentPower / initialWavePower) : 0f;

            // 현재 전력 비율이 설정된 임계값 이하라면 후퇴 (예: 100으로 시작, 0.5 설정 시 50 되면 후퇴)
            // 단, 전력이 아예 없으면(0) 무조건 후퇴
            if (currentPower <= 0 || powerRatio <= currentRetreatThreshold)
            {
                 Debug.Log($"🏳️ [{brain.name}] Retreating! Power dropped to {powerRatio * 100:F1}% (Threshold: {currentRetreatThreshold * 100}%)");
                 
                 StrategyDirector.FellBack(brain.Team);
                 brain.SetState(TacticalState.Defend);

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
             brain.SetState(TacticalState.Defend);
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
            if (hit.CompareTag(Foe)) 
            {
                UnitController unit = hit.GetComponent<UnitController>();
                if (unit != null && !unit.isDead)
                    power += GetUnitPower(unit);
            }
        }
        return power;
    }

    // 원정에 나선 병력. 집에 새로 생긴 병력은 그 싸움의 힘이 아니다.
    private readonly HashSet<UnitController> expedition = new HashSet<UnitController>();
    private const float HOME_RANGE = 15f;

    // 나설 때 함께한 병력과, 뒤에 따라나서 거점을 벗어난 병력. 회복하러 빠진 병력은 뺀다.
    private float ExpeditionPower()
    {
        float total = 0f, air = ArmyPower.Air(Foe, brain.Team);
        foreach (var u in UnitController.activeUnits)
        {
            if (!ArmyPower.Counts(u) || !u.CompareTag(brain.myTeamTag) || u.mate || u.recovering) continue;
            if (expedition.Contains(u) || !NearHome(u.transform.position)) total += ArmyPower.Of(u, air);
        }
        return total;
    }

    private bool NearHome(Vector3 at)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(brain.myTeamTag) && (b.transform.position - at).sqrMagnitude < HOME_RANGE * HOME_RANGE) return true;
        return false;
    }

    public float CalculateMyCombatPower()
    {
        float total = 0f, air = ArmyPower.Air(Foe, brain.Team);
        foreach (var unit in UnitController.activeUnits)
            if (ArmyPower.Counts(unit) && unit.CompareTag(brain.myTeamTag) && !unit.mate) total += ArmyPower.Of(unit, air);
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
