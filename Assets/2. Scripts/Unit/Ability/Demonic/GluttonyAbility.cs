using UnityEngine;

public class GluttonyAbility : UnitAbility
{
    [Header("폭식 (Gluttony)")]
    [Tooltip("적 처치 시 증가할 최대 체력 비율 (0.2 = 20%)")]
    public float growthFactor = 0.2f;

    [Tooltip("최대 성장 한계치 (밸런스 및 UI 깨짐 방지용)")]
    public float maxHpCap = 5000f; 

    [Header("잡식 (Omnivore) - 업그레이드")]
    public string omnivoreUpgradeKey = "OMNIVORE"; // 🌟 업그레이드 키
    public float lifestealRatio = 0.1f;            // 흡혈 비율 (10%)

    [Header("이펙트")]
    public GameObject devourEffect; // 꿀꺽 삼키는 이펙트

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
    }

    public override bool OnAttack(GameObject target)
    {
        UnitController enemyUnit = target.GetComponent<UnitController>();
        BaseController enemyBase = target.GetComponent<BaseController>();

        float damage = owner.attackDamage;
        bool isKill = false;
        float damageDealt = 0f;

        // 1. 데미지 적용 및 실제 피해량 계산
        if (enemyUnit != null)
        {
            if (enemyUnit.isDead || enemyUnit.currentHP <= 0) return true;
            float before = enemyUnit.currentHP;
            enemyUnit.TakeDamage(damage, false);
            damageDealt = Mathf.Clamp(before - enemyUnit.currentHP, 0f, before);
            isKill = enemyUnit.isDead || enemyUnit.currentHP <= 0f;
        }
        else if (enemyBase != null)
        {
            if (enemyBase.currentHP <= 0) return true;
            float before = enemyBase.currentHP;
            enemyBase.TakeDamage(damage);
            damageDealt = Mathf.Clamp(before - enemyBase.currentHP, 0f, before);
            isKill = enemyBase.currentHP <= 0f;
        }

        if (owner.isDead) return true;
        if (damageDealt > 0 && UpgradeManager.I != null)
        {
            if (UpgradeManager.I.IsAbilityActive(omnivoreUpgradeKey, owner.tag))
            {
                float healAmount = damageDealt * lifestealRatio;
                if (healAmount >= 1.0f)
                {
                    // UnitController.Heal은 기본적으로 텍스트를 띄웁니다.
                    owner.Heal(healAmount, true);
                }
            }
        }

        // 3. 처치 성공 시 폭식(성장) 발동
        if (isKill)
        {
            TriggerGluttony();
        }

        return true; 
    }

    void TriggerGluttony()
    {
        // 한계 도달 시 성장 중단
        if (owner.maxHP >= maxHpCap) return;

        // 1. 증가량 계산 (현재 최대 체력의 20%)
        float increaseAmount = Mathf.Min(owner.maxHP * growthFactor, maxHpCap - owner.maxHP);
        owner.AddDevouredHp(increaseAmount);

        if (FloatingTextManager.I != null)
        {
            // 🌟 성장 회복량 표시
            FloatingTextManager.I.ShowText(transform.position + Vector3.up * 1.5f, $"+{Mathf.RoundToInt(increaseAmount)}", Color.green, 35);
        }
        
        if (devourEffect != null) 
        {
            Instantiate(devourEffect, transform.position, Quaternion.identity);
        }
    }
}