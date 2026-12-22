using UnityEngine;

public class CavalryAbility : UnitAbility
{
    [Header("기마병 스탯")]
    public float detectionRange = 6.0f; 
    public float chargeSpeedMultiplier = 2.5f; 
    public float chargeAttackMultiplier = 2.5f; 
    public float knockbackDistance = 2f; 

    [Header("신규 능력: 치고 빠지기 (Hit and Run)")]
    public string hitAndRunKey = "HIT_AND_RUN";

    [Header("상태 (Read Only)")]
    public bool isCharging = false; 
    public bool isRetreating = false; 
    public bool hasAttacked = false;  
    
    private Vector3 lockedRetreatDir; 
    
    // 🛡️ [신규] 무한 질주 방지용 안전장치
    private float chargeDurationTimer = 0f;
    private const float MAX_CHARGE_DURATION = 3.0f; // 3초 동안 못 박으면 멈춤

    public override bool IsBusy => isCharging || isRetreating;

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
        isCharging = isRetreating = hasAttacked = false;
        chargeDurationTimer = 0f;
    }

    public override void OnUpdate()
    {
        if (isRetreating)
        {
            ProcessRetreat();
            return;
        }

        if (isCharging)
        {
            ProcessCharge(); // 🌟 돌진 처리 함수 분리
            return; 
        }

        if (hasAttacked)
        {
            if (!CheckEnemyInSight())
            {
                hasAttacked = false; 
            }
            return; 
        }

        if (CheckEnemyInSight())
        {
            StartCharge();
        }
    }

    // 🌟 [핵심 수정] 돌진 중 이동 및 자체 충돌 체크 로직
    void ProcessCharge()
    {
        float step = owner.moveSpeed * chargeSpeedMultiplier * Time.deltaTime;
        
        // 1. 안전장치: 너무 오래 달리면 멈춤 (적을 놓쳤거나 죽었을 때)
        chargeDurationTimer += Time.deltaTime;
        if (chargeDurationTimer > MAX_CHARGE_DURATION)
        {
            StopCharge();
            hasAttacked = true; // 공격한 셈 치고 쿨타임 갖기
            return;
        }

        // 2. 이동 전에 앞에 적이 있는지 '직접' 확인 (IsBusy라 UnitController가 안 해줌)
        // 이동할 거리(step)보다 조금 더 길게 체크
        GameObject target = FindChargeTarget(step + 0.5f);
        if (target != null)
        {
            OnAttack(target);
            return;
        }

        // 3. 충돌 안 했으면 앞으로 이동
        transform.Translate(Vector3.up * step);
    }

    public override bool OnAttack(GameObject target)
    {
        // 🌟 돌진 중에만 공격 효과 적용
        if (isCharging)
        {
            float finalDamage = owner.attackDamage * chargeAttackMultiplier;

            UnitController enemyUnit = target.GetComponent<UnitController>();
            if (enemyUnit != null)
            {
                enemyUnit.TakeDamage(finalDamage);
                Vector3 pushDir = (target.transform.position - transform.position).normalized;
                enemyUnit.ApplyKnockback(pushDir, knockbackDistance);
                
                if (FloatingTextManager.I != null)
                    FloatingTextManager.I.ShowText(target.transform.position, "Charge!", Color.red, 35);
            }
            else
            {
                BaseController baseCtrl = target.GetComponent<BaseController>();
                if (baseCtrl != null) baseCtrl.TakeDamage(finalDamage);
            }

            StopCharge(); // 충돌 즉시 멈춤
            if (owner.isDead) return true;

            // 치고 빠지기 확인
            if (UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(hitAndRunKey, owner.tag))
            {
                StartRetreat(); 
            }
            else
            {
                hasAttacked = true; 
            }

            return true; 
        }

        return false; 
    }

    void StartCharge()
    {
        if (isCharging || isRetreating) return;
        
        isCharging = true;
        chargeDurationTimer = 0f; // 타이머 초기화
    }

    void StopCharge()
    {
        isCharging = false;
    }

    // ... (StartRetreat, ProcessRetreat, CheckEnemyInSight 등 기존 하단 로직은 그대로 유지) ...
    void StartRetreat()
    {
        isRetreating = true;
        GameObject myBase = BaseController.FindMainBase(owner.myBaseTag);
        if (myBase != null) lockedRetreatDir = (myBase.transform.position - transform.position).normalized;
        else lockedRetreatDir = -transform.up; 
        
        if (FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(transform.position, "Retreat!", Color.blue, 25);
    }

    void ProcessRetreat()
    {
        transform.position += lockedRetreatDir * owner.moveSpeed * Time.deltaTime;
        float angle = Mathf.Atan2(lockedRetreatDir.y, lockedRetreatDir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.AngleAxis(angle, Vector3.forward), Time.deltaTime * 10f);

        if (lockedRetreatDir == Vector3.zero || !CheckEnemyInSight())
        {
            isRetreating = false; 
        }
    }

    private GameObject FindChargeTarget(float range)
    {
        // 거리순으로 검사해 자신과 아군의 충돌체를 건너뛴다.
        foreach (var hit in Physics2D.RaycastAll(transform.position, transform.up, range))
        {
            var other = hit.collider;
            if (!other.CompareTag(owner.enemyTag)) continue;
            var unit = other.GetComponent<UnitController>();
            if (unit != null)
            {
                if (!unit.isDead && !unit.isStealthed && !unit.isFlyingUnit)
                    return other.gameObject;
                continue;
            }
            var building = other.GetComponent<BaseController>();
            if (building != null && building.currentHP > 0) return other.gameObject;
        }
        return null;
    }

    private bool CheckEnemyInSight()
    {
        if (isRetreating)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, detectionRange);
            foreach (var hit in hits)
            {
                if (hit.CompareTag(owner.enemyTag) || hit.CompareTag(owner.targetBaseTag))
                {
                    UnitController u = hit.GetComponent<UnitController>();
                    if (u != null && !u.isDead && !u.isStealthed && !u.isFlyingUnit) return true;
                    if (hit.GetComponent<BaseController>() != null) return true;
                }
            }
            return false; 
        }
        else
        {
            return FindChargeTarget(detectionRange) != null;
        }
    }
}