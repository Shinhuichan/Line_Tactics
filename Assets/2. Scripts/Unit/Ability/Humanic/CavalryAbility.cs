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
    
    private float originalSpeed; 
    private Vector3 lockedRetreatDir; 
    
    // 🛡️ [신규] 무한 질주 방지용 안전장치
    private float chargeDurationTimer = 0f;
    private const float MAX_CHARGE_DURATION = 3.0f; // 3초 동안 못 박으면 멈춤
    private const float CONTACT_RADIUS = 0.8f, STUCK_CHECK = 0.25f;
    private const float MAX_RETREAT = 0.8f; // 다시 돌진할 거리만 벌린다. 길게 빠지면(2.5초) 싸우지 않는 시간이 늘어 연구하지 않은 것보다 약했다(모의 대결).
    private GameObject chargeTarget;
    private float stuckTimer, retreatTimer;
    private Vector3 stuckFrom;

    public override bool IsBusy => isCharging || isRetreating;

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
        isCharging = false;
        isRetreating = false;
        hasAttacked = false;
        chargeDurationTimer = 0f;
        originalSpeed = unit.moveSpeed; 
    }

    public override void OnUpdate()
    {
        if (owner.Obeying) isRetreating = false; // 치고 빠지기보다 명령이 먼저다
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

        if (!owner.IsMarching)
        {
            var foe = AheadFoe();
            if (foe != null) StartCharge(foe);
        }
    }

    // 노린 적을 끝까지 따라가 들이받는다.
    // 전에는 앞으로 쏜 광선이 늘 자기 몸에 먼저 맞아 적에게 닿지 못했고, 길 끝에 막혀 3초 동안 서 있었다.
    void ProcessCharge()
    {
        chargeDurationTimer += Time.deltaTime;
        if (chargeDurationTimer > MAX_CHARGE_DURATION || !Alive(chargeTarget))
        {
            StopCharge(); // 적을 놓쳤으면 바로 평소 행동으로 돌아간다.
            return;
        }

        foreach (var hit in Physics2D.OverlapCircleAll(transform.position, CONTACT_RADIUS * transform.localScale.x))
            if (hit.gameObject == chargeTarget) { OnAttack(chargeTarget); return; }

        Vector3 goal = chargeTarget.transform.position;
        Vector3 next = RoadPath.Next(transform.position, goal, goal.x >= 0f ? 1 : -1, owner.CrossOpen);
        Vector3 way = next - transform.position;
        way.z = 0f;
        float step = owner.moveSpeed * Time.deltaTime;
        if (way.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.AngleAxis(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg - 90f, Vector3.forward);
            transform.position += way.normalized * step;
        }

        // 길 가장자리나 건물에 걸려 나아가지 못하면 돌진을 끝낸다.
        stuckTimer += Time.deltaTime;
        if (stuckTimer >= STUCK_CHECK)
        {
            if ((transform.position - stuckFrom).magnitude < owner.moveSpeed * stuckTimer * 0.3f) { StopCharge(); hasAttacked = true; return; }
            stuckTimer = 0f;
            stuckFrom = transform.position;
        }
    }

    private bool Alive(GameObject target)
    {
        if (target == null || !target.activeInHierarchy) return false;
        var unit = target.GetComponent<UnitController>();
        if (unit != null) return !unit.isDead && !unit.isStealthed;
        var building = target.GetComponent<BaseController>();
        return building != null && building.currentHP > 0f;
    }

    // 바라보는 방향에서 가장 가까운 지상 적. 날아다니는 적과 무적인 성채 유닛은 들이받지 않는다.
    private GameObject AheadFoe()
    {
        GameObject best = null;
        float nearest = float.MaxValue;
        foreach (var hit in Physics2D.RaycastAll(transform.position, transform.up, detectionRange))
        {
            var other = hit.collider.gameObject;
            if (other == gameObject || hit.distance >= nearest) continue;
            if (!other.CompareTag(owner.enemyTag) && !other.CompareTag(owner.targetBaseTag)) continue;
            var unit = other.GetComponent<UnitController>();
            if (unit != null && (unit.isFlyingUnit || UnitKinds.IsCastle(unit.unitType))) continue;
            if (!Alive(other)) continue;
            best = other;
            nearest = hit.distance;
        }
        return best;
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
                var at = enemyUnit.transform.position;
                    enemyUnit.TakeDamage(finalDamage);
                    owner.Pierce(at, finalDamage);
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

    void StartCharge(GameObject foe)
    {
        if (isCharging || isRetreating) return;
        
        chargeTarget = foe;
        stuckTimer = 0f;
        stuckFrom = transform.position;
        originalSpeed = owner.moveSpeed; // 연구로 빨라진 속도를 그대로 되돌려 놓는다.
        isCharging = true;
        chargeDurationTimer = 0f; // 타이머 초기화
        owner.moveSpeed = originalSpeed * chargeSpeedMultiplier; 
    }

    void StopCharge()
    {
        isCharging = false;
        chargeTarget = null;
        owner.moveSpeed = originalSpeed; 
    }

    // ... (StartRetreat, ProcessRetreat, CheckEnemyInSight 등 기존 하단 로직은 그대로 유지) ...
    void StartRetreat()
    {
        isRetreating = true;
        retreatTimer = 0f;
        GameObject myBase = GameObject.FindGameObjectWithTag(owner.myBaseTag);
        if (myBase != null) lockedRetreatDir = (myBase.transform.position - transform.position).normalized;
        else lockedRetreatDir = -transform.up; 
        
        if (FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(transform.position, "Retreat!", Color.blue, 25);
    }

    void ProcessRetreat()
    {
        retreatTimer += Time.deltaTime;
        GameObject home = GameObject.FindGameObjectWithTag(owner.myBaseTag);
        if (home != null)
        {
            Vector3 way = RoadPath.Next(transform.position, home.transform.position, transform.position.x >= 0f ? 1 : -1, owner.CrossOpen) - transform.position;
            way.z = 0f;
            if (way.sqrMagnitude > 0.01f) lockedRetreatDir = way.normalized;
        }
        transform.position += lockedRetreatDir * originalSpeed * Time.deltaTime;
        float angle = Mathf.Atan2(lockedRetreatDir.y, lockedRetreatDir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.AngleAxis(angle, Vector3.forward), Time.deltaTime * 10f);

        if (retreatTimer >= MAX_RETREAT || !CheckEnemyInSight())
        {
            isRetreating = false; 
        }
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
                    if (u != null && !u.isStealthed) return true; 
                    if (hit.GetComponent<BaseController>() != null) return true;
                }
            }
            return false; 
        }
        else
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, transform.up, detectionRange);
            foreach (var hit in hits)
            {
                if (hit.collider.gameObject == gameObject) continue;
                if (hit.collider.CompareTag(owner.enemyTag) || hit.collider.CompareTag(owner.targetBaseTag))
                {
                    return true; 
                }
            }
            return false;
        }
    }
}