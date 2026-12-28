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
    public event Action<UpgradeData, string> OnResearched;

    protected override void Awake()
    {
        base.Awake();
        factionDatabase["Player"] = new FactionData();
        factionDatabase["Enemy"] = new FactionData();
    }

    // 🕒 [신규] 연구 타이머 업데이트
    void Update()
    {
        if (Versus.Puppet) return;
        foreach (var factionPair in factionDatabase)
        {
            string teamTag = factionPair.Key;
            FactionData faction = factionPair.Value;

            if (faction.researchTimers.Count > 0 && !LaneMap.ResearchBlocked(teamTag))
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
                        CompleteResearch(id, teamTag);
                    }
                }
            }
        }
    }

    public void PurchaseUpgrade(UpgradeData data, string teamTag)
    {
        if (!factionDatabase.ContainsKey(teamTag)) return;
        if (LaneMap.ResearchBlocked(teamTag)) { Versus.Toast(teamTag, "본진이 없어 연구할 수 없습니다"); return; }

        // 1. 유효성 검사 (이미 완료, 연구 중, 선행 부족, 자원 부족)
        if (IsUnlocked(data, teamTag)) return;
        if (IsResearching(data, teamTag)) return; // 이미 연구 중

        bool canAfford = false;
        if (teamTag == "Player") canAfford = ResourceManager.I.CheckCost(data.ironCost, data.oilCost);
        else if (teamTag == "Enemy") canAfford = EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost);

        if (!canAfford)
        {
            Versus.Toast(teamTag, "자원이 부족합니다!");
            return;
        }

        if (!IsResearchable(data, teamTag))
        {
            Versus.Toast(teamTag, "선행 연구가 필요합니다.");
            return;
        }

        if (teamTag == "Player" && Versus.Relay(NetCommand.Kind.Research, 0, 0, data.id)) return;

        // 2. 자원 소비 (선불)
        if (teamTag == "Player") ResourceManager.I.SpendResource(data.ironCost, data.oilCost);
        else if (teamTag == "Enemy") EnemyResourceManager.I.SpendResource(data.ironCost, data.oilCost);

        // 3. 연구 시작 (타이머 등록)
        float seconds = GameRules.ResearchSeconds(data);
        if (seconds > 0)
        {
            factionDatabase[teamTag].researchTimers[data.id] = seconds;
            Versus.Toast(teamTag, $"{data.upgradeName} 연구 시작... ({seconds}초)");
            if (Versus.Human(teamTag)) Versus.Cue(teamTag, Signals.Kind.Research, Vector3.zero);
        }
        else
        {
            // 즉시 완료
            CompleteResearch(data.id, teamTag);
        }
    }

    // 연구 완료 처리 (내부 호출)
    // 유닛 실험실: 값과 시간 없이 바로 켠다.
    public void Grant(UpgradeData data, string teamTag)
    {
        if (data != null && factionDatabase.ContainsKey(teamTag) && !IsUnlocked(data, teamTag)) ApplyUpgrade(data, teamTag, false);
    }

    private void CompleteResearch(string upgradeId, string teamTag)
    {
        UpgradeData data = allUpgrades.Find(u => u.id == upgradeId);
        if (data == null) return;

        ApplyUpgrade(data, teamTag);
    }

    private void ApplyUpgrade(UpgradeData data, string teamTag, bool announce = true)
    {
        FactionData faction = factionDatabase[teamTag];
        faction.unlockedUpgradeIds.Add(data.id);

        if (data.effectType == UpgradeEffectType.StatBoost)
        {
            ApplyStatBoost(data, faction);
        }
        else if (data.effectType == UpgradeEffectType.UnlockAbility)
        {
            if (!string.IsNullOrEmpty(data.specialAbilityKey))
                faction.activeAbilityKeys.Add(data.specialAbilityKey);
            RaceUpgrades.Expand(teamTag, data.specialAbilityKey);
        }

        if (teamTag == "Player" && announce) { UIManager.I.ShowToast($"{data.upgradeName} 완료!"); Signals.Raise(Signals.Kind.Upgrade, Vector3.zero); }
        OnUpgradeCompleted?.Invoke(teamTag);
        OnResearched?.Invoke(data, teamTag);
        foreach (var unit in UnitController.activeUnits.ToArray())
            if (unit != null && !unit.isDead && unit.CompareTag(teamTag)) unit.RecalculateStats();
    }

    // 상대 PC와 관전 화면: 끝난 연구와 하는 중인 연구를 호스트와 맞춘다. 번호는 allUpgrades의 차례다.
    public void Mirror(string teamTag, List<int> done, List<(int index, float left)> busy, bool announce)
    {
        foreach (int i in done)
            if (i < allUpgrades.Count && allUpgrades[i] != null && !IsUnlocked(allUpgrades[i], teamTag)) ApplyUpgrade(allUpgrades[i], teamTag, announce);
        var timers = factionDatabase[teamTag].researchTimers;
        timers.Clear();
        foreach (var (index, left) in busy)
            if (index < allUpgrades.Count && allUpgrades[index] != null) timers[allUpgrades[index].id] = left;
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
        if (data.targetType == UpgradeTargetType.SpecificUnit && data.specificUnit == UnitKinds.Origin(type)) return true;
        
        bool isRanged = (type == UnitType.Archer || type == UnitType.Mage || type == UnitType.Ballista || type == UnitType.BaseArcher ||
                         type == UnitType.Radiant || type == UnitType.Ark || type == UnitType.Sentinel ||
                         type == UnitType.Arbiter || type == UnitType.Luminar);
        if (data.targetType == UpgradeTargetType.RangedUnits && isRanged) return true;
        if (data.targetType == UpgradeTargetType.MeleeUnits && !isRanged) return true;

        return false;
    }

    // --- 조회 함수들 ---

    public bool IsResearching(UpgradeData data, string teamTag)
    {
        if (factionDatabase.TryGetValue(teamTag, out FactionData faction))
        {
            return faction.researchTimers.ContainsKey(data.id);
        }
        return false;
    }

    public float ResearchRemaining(UpgradeData data, string teamTag)
    {
        return factionDatabase.TryGetValue(teamTag, out FactionData faction) &&
               faction.researchTimers.TryGetValue(data.id, out float left) ? left : 0f;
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
        if (factionDatabase.TryGetValue(teamTag, out FactionData faction))
            return faction.unlockedUpgradeIds.Contains(data.id);
        return false;
    }

    // 잠긴 칸에 보여 줄 짧은 이유. 비용 자리에 들어가므로 길게 쓰지 않는다.
    // 값을 부른 쪽(2대2 팀원 BOT)이 치르는 연구. 시작했으면 참.
    public bool StartPaid(UpgradeData data, string teamTag)
    {
        if (!factionDatabase.ContainsKey(teamTag) || IsResearching(data, teamTag) || !IsResearchable(data, teamTag)) return false;
        float seconds = GameRules.ResearchSeconds(data);
        if (seconds > 0) factionDatabase[teamTag].researchTimers[data.id] = seconds;
        else CompleteResearch(data.id, teamTag);
        return true;
    }

    public string LockReason(UpgradeData data, string teamTag)
    {
        if (LaneMap.ResearchBlocked(teamTag)) return "본진 필요";
        if (data.excludes != null)
            foreach (var other in data.excludes)
                if (IsUnlocked(other, teamTag) || IsResearching(other, teamTag)) return "다른 교리 선택";
        if (data.needsOutpost &&
            !BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag(teamTag))) return "거점 필요";
        if (data.preRequisites != null)
            foreach (var need in data.preRequisites)
                if (need != null && !IsUnlocked(need, teamTag)) return $"{need.upgradeName} 필요";
        return "앞 단계 필요";
    }

    public bool IsResearchable(UpgradeData data, string teamTag)
    {
        if (IsUnlocked(data, teamTag)) return false; 
        if (LaneMap.ResearchBlocked(teamTag)) return false;
        if (data.excludes != null)
            foreach (var other in data.excludes)
                if (IsUnlocked(other, teamTag) || IsResearching(other, teamTag)) return false;
        if (data.needsOutpost &&
            !BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag(teamTag))) return false;
        foreach (var req in data.preRequisites)
        {
            if (!IsUnlocked(req, teamTag)) return false; 
        }
        return true;
    }
}