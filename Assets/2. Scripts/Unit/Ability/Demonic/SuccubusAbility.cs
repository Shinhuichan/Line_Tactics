using UnityEngine;

public class SuccubusAbility : UnitAbility
{
    [Header("몽마병 설정")]
    public float scanRange = 8.0f;     
    public float scanInterval = 0.5f;  
    private float scanTimer = 0f;

    // 현재 노리고 있는 "가장 건강한" 타겟
    private GameObject priorityTarget;

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
    }

    public override void OnUpdate()
    {
        // 1. 기존 타겟 탐색 로직
        scanTimer += Time.deltaTime;
        if (scanTimer >= scanInterval)
        {
            scanTimer = 0f;
            FindHealthiestTarget();
        }
    }

    // 🎯 기존 타겟팅 로직 (유지)
    void FindHealthiestTarget()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, scanRange);
        
        GameObject bestTarget = null;
        float highestHpRatio = -1.0f; 

        foreach (var hit in hits)
        {
            if (hit.CompareTag(owner.enemyTag) || hit.CompareTag(owner.targetBaseTag))
            {
                UnitController enemy = hit.GetComponent<UnitController>();
                if (enemy != null && !enemy.isDead && !enemy.isStealthed)
                {
                    // 수면 상태인 적은 굳이 깨우지 않도록 우선순위에서 제외할 수도 있지만,
                    // 몽마병은 수면을 거는 역할이므로 그냥 공격해서 재우는 게 나을 수 있음.
                    // 기획 의도에 따라 유지.
                    
                    float ratio = enemy.currentHP / enemy.maxHP;
                    if (ratio > highestHpRatio)
                    {
                        highestHpRatio = ratio;
                        bestTarget = hit.gameObject;
                    }
                }
            }
        }

        priorityTarget = bestTarget;
    }

    public override bool OnAttack(GameObject target)
    {
        if (priorityTarget != null && target != priorityTarget)
        {
            float dist = Vector3.Distance(transform.position, priorityTarget.transform.position);
            if (dist <= owner.attackRange)
            {
                target = priorityTarget;
            }
        }

        UnitController enemy = target.GetComponent<UnitController>();
        if (enemy != null)
        {
            enemy.TakeDamage(owner.attackDamage, false);
            enemy.ApplySleep(owner);
        }
        else
        {
            BaseController enemyBase = target.GetComponent<BaseController>();
            if (enemyBase != null) enemyBase.TakeDamage(owner.attackDamage);
        }

        return true; 
    }

    private void OnDrawGizmosSelected()
    {
        // 타겟 스캔 범위 (노랑)
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, scanRange);

    }
}