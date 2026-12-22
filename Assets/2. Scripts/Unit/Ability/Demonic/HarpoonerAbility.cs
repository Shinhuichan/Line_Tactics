using UnityEngine;

public class HarpoonerAbility : UnitAbility
{
    [Header("작살(Harpoon) 설정")]
    public float pullDistance = 2.0f; // 당겨오는 거리
    public float stunDuration = 0.5f; // 당겨지는 시간 = 기절 시간
    public float scanRange = 8.0f;    // 원거리 유닛 탐색 범위 (공격 사거리보다 넓게)

    [Header("업그레이드: 작살 강화")]
    public string upgradeKey = "ENHANCED_HARPOON"; // 🌟 업그레이드 키
    public float buffRadius = 0.5f;       // 버프 범위
    public float buffAmount = 0.05f;      // 공속 5% 증가
    public float buffDuration = 1.0f;     // 1초 지속

    [Header("이펙트")]
    public GameObject harpoonEffect; // 작살 발사 이펙트

    public bool Prefers(UnitController unit)
    {
        return unit != null && unit.isRangedUnit &&
            (unit.transform.position - transform.position).sqrMagnitude <= scanRange * scanRange;
    }

    // 🌟 [핵심] 공격 시 발동
    public override bool OnAttack(GameObject target)
    {
        UnitController enemy = target.GetComponent<UnitController>();
        if (enemy != null)
        {
            // 1. 데미지
            enemy.TakeDamage(owner.attackDamage, false);

            // 2. 작살 당기기
            enemy.ApplyPull(transform.position, pullDistance, stunDuration);

            // 텍스트
            if (FloatingTextManager.I != null)
                FloatingTextManager.I.ShowText(target.transform.position, "Hook!", Color.red, 30);
        }
        else
        {
            BaseController baseCtrl = target.GetComponent<BaseController>();
            if (baseCtrl != null) baseCtrl.TakeDamage(owner.attackDamage);
        }

        // 3. 🔱 [신규] 작살 강화 버프 발동 (주변 아군 공속 증가)
        if (UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(upgradeKey, owner.tag))
        {
            ApplyBuffToAllies();
        }

        return true; 
    }

    void ApplyBuffToAllies()
    {
        Collider2D[] allies = Physics2D.OverlapCircleAll(transform.position, buffRadius);
        
        foreach (var col in allies)
        {
            // 같은 팀인지 확인
            if (col.CompareTag(owner.tag))
            {
                UnitController allyUnit = col.GetComponent<UnitController>();
                if (allyUnit != null && !allyUnit.isDead)
                {
                    // 건물(성채 병사 등) 제외 여부는 기획에 따라 결정 (현재는 포함)
                    allyUnit.ApplyTemporaryAttackSpeedBuff(buffAmount, buffDuration);
                }
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 작살 탐색 범위
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, scanRange);

        // 버프 범위
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, buffRadius);
    }
}