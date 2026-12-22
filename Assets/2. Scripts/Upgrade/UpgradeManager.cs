using UnityEngine;
using System.Collections.Generic;
using System;
using System.Linq; // Keys.ToList() 사용을 위해 추가

public class UpgradeManager : SingletonBehaviour<UpgradeManager>
{
    protected override bool IsDontDestroy() => false;

    private class FactionData
    {
        public HashSet<string> unlockedUpgradeIds = new HashSet<string>();
        public HashSet<string> activeAbilityKeys = new HashSet<string>();
        public Dictionary<UnitType, Dictionary<StatType, float>> activeStatBonuses = new Dictionary<UnitType, Dictionary<StatType, float>>();
        
        // ⏳ [신규] 연구 중인 항목 (UpgradeID -> 남은 시간)
        public Dictionary<string, UpgradeData> pending = new Dictionary<string, UpgradeData>();
        public Dictionary<string, float> researchTimers = new Dictionary<string, float>();

        public FactionData()
        {
            foreach (UnitType type in Enum.GetValues(typeof(UnitType)))
            {
                activeStatBonuses[type] = new Dictionary<StatType, float>();
            }
        }
    }

    private Dictionary<string, FactionData> factionDatabase = new Dictionary<string, FactionData>();
    public List<UpgradeData> allUpgrades;
    public event Action<string> OnUpgradeCompleted;

    protected override void Awake()
    {
        base.Awake();
        factionDatabase["Player"] = new FactionData();
        factionDatabase["Enemy"] = new FactionData();
    }

    // 🕒 [신규] 연구 타이머 업데이트
    void Update()
    {
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return;
        foreach (var factionPair in factionDatabase)
        {
            string teamTag = factionPair.Key;
            FactionData faction = factionPair.Value;

            if (faction.researchTimers.Count > 0)
            {
                // 딕셔너리 변경 중 오류 방지를 위해 키 리스트 복사
                List<string> keys = faction.researchTimers.Keys.ToList();
                foreach (var id in keys)
                {
                    faction.researchTimers[id] -= Time.deltaTime;
                    if (faction.researchTimers[id] <= 0f)
                    {
                        // 연구 완료!
                        faction.researchTimers.Remove(id);
                        if (faction.pending.TryGetValue(id, out var purchased))
                        {
                            faction.pending.Remove(id);
                            ApplyUpgrade(purchased, teamTag);
                        }
                    }
                }
            }
        }
    }

    public void PurchaseUpgrade(UpgradeData data, string teamTag) =>
        TryPurchaseUpgrade(data, teamTag);

    public bool TryPurchaseUpgrade(UpgradeData data, string teamTag)
    {
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver ||
            !IsResearchable(data, teamTag)) return false;

        bool player = teamTag == "Player";
        bool affordable = player
            ? ResourceManager.I != null && ResourceManager.I.CheckCost(data.ironCost, data.oilCost)
            : EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost);
        if (!affordable)
        {
            if (player && UIManager.I != null) UIManager.I.ShowToast("자원이 부족합니다!");
            return false;
        }

        if (player) ResourceManager.I.SpendResource(data.ironCost, data.oilCost);
        else EnemyResourceManager.I.SpendResource(data.ironCost, data.oilCost);

        if (data.researchTime > 0)
        {
            var faction = factionDatabase[teamTag];
            faction.pending[data.id] = data;
            faction.researchTimers[data.id] = data.researchTime;
            if (player && UIManager.I != null)
                UIManager.I.ShowToast($"{data.upgradeName} 연구 시작... ({data.researchTime}s)");
        }
        else ApplyUpgrade(data, teamTag);
        return true;
    }

    private void ApplyUpgrade(UpgradeData data, string teamTag)
    {
        FactionData faction = factionDatabase[teamTag];
        if (data == null || !faction.unlockedUpgradeIds.Add(data.id)) return;

        if (data.effectType == UpgradeEffectType.StatBoost)
        {
            ApplyStatBoost(data, faction);
        }
        else if (data.effectType == UpgradeEffectType.UnlockAbility)
        {
            if (!string.IsNullOrEmpty(data.specialAbilityKey))
                faction.activeAbilityKeys.Add(data.specialAbilityKey);
        }

        if (teamTag == "Player" && UIManager.I != null) UIManager.I.ShowToast($"{data.upgradeName} 완료!");
        OnUpgradeCompleted?.Invoke(teamTag);
    }

    private void ApplyStatBoost(UpgradeData data, FactionData faction)
    {
        foreach (UnitType type in Enum.GetValues(typeof(UnitType)))
        {
            if (IsTarget(data, type))
            {
                if (!faction.activeStatBonuses[type].ContainsKey(data.statType))
                    faction.activeStatBonuses[type][data.statType] = 0;

                faction.activeStatBonuses[type][data.statType] += data.value;
            }
        }
    }

    private bool IsTarget(UpgradeData data, UnitType type)
    {
        if (data.targetType == UpgradeTargetType.AllUnits) return true;
        if (data.targetType == UpgradeTargetType.SpecificUnit && data.specificUnit == type) return true;
        
        var unit = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(type) : null;
        if (unit == null) return false;
        bool isRanged = unit.isRangedUnit;
        if (data.targetType == UpgradeTargetType.RangedUnits && isRanged) return true;
        if (data.targetType == UpgradeTargetType.MeleeUnits && !isRanged) return true;

        return false;
    }

    // --- 조회 함수들 ---

    public bool IsResearching(UpgradeData data, string teamTag)
    {
        if (data == null || string.IsNullOrWhiteSpace(data.id) || teamTag == null) return false;
        if (factionDatabase.TryGetValue(teamTag, out FactionData faction))
        {
            return faction.researchTimers.ContainsKey(data.id);
        }
        return false;
    }

    public float GetStatBonus(UnitType type, StatType stat, string teamTag)
    {
        if (factionDatabase.TryGetValue(teamTag, out FactionData faction))
        {
            if (faction.activeStatBonuses.ContainsKey(type) && 
                faction.activeStatBonuses[type].TryGetValue(stat, out float value))
                return value;
        }
        return 0f;
    }

    public bool IsAbilityActive(string key, string teamTag)
    {
        if (factionDatabase.TryGetValue(teamTag, out FactionData faction))
            return faction.activeAbilityKeys.Contains(key);
        return false;
    }

    public bool IsUnlocked(UpgradeData data, string teamTag)
    {
        if (data == null || string.IsNullOrWhiteSpace(data.id) || teamTag == null) return false;
        if (factionDatabase.TryGetValue(teamTag, out FactionData faction))
            return faction.unlockedUpgradeIds.Contains(data.id);
        return false;
    }

    public bool IsResearchable(UpgradeData data, string teamTag)
    {
        if (data == null || GameManager.I == null || allUpgrades == null ||
            string.IsNullOrWhiteSpace(data.id) || (teamTag != "Player" && teamTag != "Enemy") ||
            data.ironCost < 0 || data.oilCost < 0 || data.researchTime < 0 ||
            float.IsNaN(data.researchTime) || float.IsInfinity(data.researchTime) ||
            IsUnlocked(data, teamTag) || IsResearching(data, teamTag)) return false;

        var race = teamTag == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;
        if (!data.isCommonUpgrade && data.raceRequirement != race) return false;
        bool registered = false;
        foreach (var item in allUpgrades)
        {
            if (item == null || item.id != data.id || (!item.isCommonUpgrade && item.raceRequirement != race)) continue;
            if (item != data) return false;
            registered = true;
        }
        if (!registered) return false;
        if (data.preRequisites != null)
            foreach (var req in data.preRequisites)
                if (!IsUnlocked(req, teamTag)) return false;
        return true;
    }
}
