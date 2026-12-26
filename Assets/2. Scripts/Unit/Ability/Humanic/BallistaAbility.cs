using UnityEngine;

public class BallistaAbility : UnitAbility
{
    [Header("공성 설정")]
    public GameObject projectileEffect; 

    [Header("신규 능력: 감전 화살 (Electric Arrow)")]
    public string electricUpgradeKey = "ELECTRIC_ARROW";
    public float shockDuration = 1.0f; // 1초 지속

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
    }

    public override bool OnAttack(GameObject target)
    {
        float finalDamage = owner.attackDamage;
        // 기계(본진, 거점, 길목 건물 포함)에는 1.5배. 공성 볼트를 연구하면 한 번 더 1.5배.
        BaseController baseCtrl = target.GetComponent<BaseController>();
        UnitController enemyUnit = target.GetComponent<UnitController>();
        if (baseCtrl != null || (enemyUnit != null && enemyUnit.isMechanical))
            finalDamage *= UnitKinds.MACHINE_BONUS * owner.SiegeBoltBonus();

        // 2. 데미지 적용 및 감전 부여
        if (baseCtrl != null)
        {
            baseCtrl.TakeDamage(finalDamage);

            if (FloatingTextManager.I != null)
                FloatingTextManager.I.ShowText(target.transform.position, "Siege!!", Color.red, 40);
        }
        else if (enemyUnit != null)
        {
            enemyUnit.TakeDamage(finalDamage);

            // ⚡ [핵심] 업그레이드 확인 후 감전 부여
            if (UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(electricUpgradeKey, owner.tag))
            {
                enemyUnit.ApplyShock(shockDuration);
            }
        }

        // 3. 이펙트 생성
        if (projectileEffect != null)
        {
            GameObject vfx = Instantiate(projectileEffect, target.transform.position, Quaternion.identity);
            Destroy(vfx, 1.0f);
        }

        return true; 
    }
}