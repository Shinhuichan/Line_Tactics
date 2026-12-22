using UnityEngine;
using System.Collections.Generic;

public class FlagBearerAbility : UnitAbility
{
    [Header("기수병 오라 설정")]
    public float defenseBonus = 10f; 
    
    [Header("신규 능력: 가호 (Protection)")]
    public string protectionKey = "PROTECTION"; 
    public float shieldCooldown = 10.0f;        
    public float shieldRatio = 0.05f;           
    
    public GameObject protectionPrefab; 

    private List<UnitController> buffedUnits = new List<UnitController>();
    private readonly Dictionary<UnitController, int> versions = new Dictionary<UnitController, int>();
    private readonly Dictionary<UnitController, float> shieldTimers = new Dictionary<UnitController, float>();

    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
        buffedUnits.Clear();
        shieldTimers.Clear();
        versions.Clear();
    }

    public override void OnUpdate()
    {
        UpdateAura();
    }

    void UpdateAura()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, owner.attackRange);
        HashSet<UnitController> currentFrameUnits = new HashSet<UnitController>();

        bool isProtectionUnlocked = false;
        if (UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(protectionKey, owner.tag))
        {
            isProtectionUnlocked = true;
        }

        foreach (var hit in hits)
        {
            if (hit.gameObject == gameObject) continue;

            if (hit.CompareTag(owner.gameObject.tag))
            {
                if (hit.GetComponent<BaseController>() != null) continue;

                UnitController ally = hit.GetComponent<UnitController>();
                if (ally != null && ally.currentHP > 0)
                {
                    // 🚫 [수정] 노동병(Worker)은 전투 유닛이 아니므로 버프/보호 대상에서 완전히 제외
                    if (ally.unitType == UnitType.Worker || ally.unitType == UnitType.Slave) continue;

                    if (!versions.TryGetValue(ally, out int version) || version != ally.SpawnVersion)
                    {
                        buffedUnits.Remove(ally);
                        shieldTimers.Remove(ally);
                        versions[ally] = ally.SpawnVersion;
                    }
                    currentFrameUnits.Add(ally);
                    
                    if (!buffedUnits.Contains(ally))
                    {
                        ally.AddBonusDefense(defenseBonus);
                        buffedUnits.Add(ally);
                    }

                    if (isProtectionUnlocked)
                    {
                        TryApplyShield(ally);
                    }
                }
            }
        }

        for (int i = buffedUnits.Count - 1; i >= 0; i--)
        {
            UnitController u = buffedUnits[i];
            if (u == null || !u.gameObject.activeInHierarchy || !currentFrameUnits.Contains(u))
            {
                if (u != null && !u.isDead && versions.TryGetValue(u, out int applied) && applied == u.SpawnVersion)
                {
                    u.RemoveBonusDefense(defenseBonus);
                }
                buffedUnits.RemoveAt(i);
            }
        }
    }

    void TryApplyShield(UnitController ally)
    {

        float lastTime = 0f;

        if (shieldTimers.TryGetValue(ally, out lastTime))
        {
            if (Time.time < lastTime + shieldCooldown) return;
        }

        float shieldAmount = ally.maxHP * shieldRatio;
        
        ally.ApplyShield(shieldAmount, protectionPrefab);

        shieldTimers[ally] = Time.time;
    }

    void OnDisable()
    {
        foreach (var u in buffedUnits)
        {
            if (u != null && !u.isDead && versions.TryGetValue(u, out int applied) && applied == u.SpawnVersion)
            {
                u.RemoveBonusDefense(defenseBonus);
            }
        }
        buffedUnits.Clear();
        shieldTimers.Clear();
        versions.Clear();
    }
}