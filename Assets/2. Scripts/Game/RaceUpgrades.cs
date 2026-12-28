using System.Collections.Generic;
using UnityEngine;

// 기본 강화 3단계(세 종족)와 엔젤릭의 업그레이드. 설계 문서 7장, 8장의 값.
public static class RaceUpgrades
{
    public static readonly string[] TabNames = { "기본·종족", "유닛 능력", "두 번째 능력" };
    private static readonly HashSet<string> second = new HashSet<string>();

    // 업그레이드 창과 백과사전의 탭: 0 기본·종족, 1 유닛 능력, 2 두 번째 능력
    public static int Tab(UpgradeData d)
    {
        if (second.Contains(d.id)) return 2;
        if (d.isCommonUpgrade) return 0;
        if (d.id != null && d.id.StartsWith("lt.") && !unitAbility.Contains(d.id)) return 0;
        return 1;
    }
    private static readonly HashSet<string> unitAbility = new HashSet<string>(); // 엔젤릭의 첫 번째 능력

    public static void Install(UpgradeManager m)
    {
        Add(m, "HUMAN_ATK_1", "단조 무기 1", "모든 유닛의 공격력 +8%", UnitRace.Humanic, 75, 25, null, null, false);
        Add(m, "HUMAN_ATK_2", "단조 무기 2", "모든 유닛의 공격력 +16%", UnitRace.Humanic, 125, 75, "HUMAN_ATK_1", null, false);
        Add(m, "HUMAN_ATK_3", "단조 무기 3", "모든 유닛의 공격력 +24%", UnitRace.Humanic, 200, 125, "HUMAN_ATK_2", null, false);
        Add(m, "HUMAN_DEF_1", "판금 갑옷 1", "모든 유닛의 방어력 +4", UnitRace.Humanic, 75, 25, null, null, false);
        Add(m, "HUMAN_DEF_2", "판금 갑옷 2", "모든 유닛의 방어력 +8", UnitRace.Humanic, 125, 75, "HUMAN_DEF_1", null, false);
        Add(m, "HUMAN_DEF_3", "판금 갑옷 3", "모든 유닛의 방어력 +12", UnitRace.Humanic, 200, 125, "HUMAN_DEF_2", null, false);
        Add(m, "DEMON_ATK_1", "핏빛 송곳니 1", "모든 유닛의 공격력 +8%", UnitRace.Demonic, 75, 25, null, null, false);
        Add(m, "DEMON_ATK_2", "핏빛 송곳니 2", "모든 유닛의 공격력 +16%", UnitRace.Demonic, 125, 75, "DEMON_ATK_1", null, false);
        Add(m, "DEMON_ATK_3", "핏빛 송곳니 3", "모든 유닛의 공격력 +24%", UnitRace.Demonic, 200, 125, "DEMON_ATK_2", null, false);
        Add(m, "DEMON_HP_1", "질긴 가죽 1", "모든 유닛의 최대 체력 +8%", UnitRace.Demonic, 75, 25, null, null, false);
        Add(m, "DEMON_HP_2", "질긴 가죽 2", "모든 유닛의 최대 체력 +16%", UnitRace.Demonic, 125, 75, "DEMON_HP_1", null, false);
        Add(m, "DEMON_HP_3", "질긴 가죽 3", "모든 유닛의 최대 체력 +24%", UnitRace.Demonic, 200, 125, "DEMON_HP_2", null, false);
        Add(m, "ANGEL_ATK_1", "빛의 날 1", "모든 유닛의 공격력 +8%", UnitRace.Angelic, 75, 25, null, null, false);
        Add(m, "ANGEL_ATK_2", "빛의 날 2", "모든 유닛의 공격력 +16%", UnitRace.Angelic, 125, 75, "ANGEL_ATK_1", null, false);
        Add(m, "ANGEL_ATK_3", "빛의 날 3", "모든 유닛의 공격력 +24%", UnitRace.Angelic, 200, 125, "ANGEL_ATK_2", null, false);
        Add(m, "ANGEL_SHIELD_1", "짙은 성막 1", "유닛과 건물의 보호막 +20%", UnitRace.Angelic, 75, 25, null, null, false);
        Add(m, "ANGEL_SHIELD_2", "짙은 성막 2", "유닛과 건물의 보호막 +40%", UnitRace.Angelic, 125, 75, "ANGEL_SHIELD_1", null, false);
        Add(m, "ANGEL_SHIELD_3", "짙은 성막 3", "유닛과 건물의 보호막 +60%", UnitRace.Angelic, 200, 125, "ANGEL_SHIELD_2", null, false);
        Add(m, "SHIELD_CYCLE", "성광 순환", "보호막 재생 대기 5초에서 3초", UnitRace.Angelic, 150, 50, null, null, false);
        Add(m, "SANCTUARY", "성역", "아군 거점에서 사거리 6 안(건물 포함)은 보호막 재생 2배", UnitRace.Angelic, 125, 50, null, null, false);
        Add(m, "RETURN_LIGHT", "귀환의 빛", "후퇴 명령 중 이동 속도 +20%, 대기 없이 보호막 재생", UnitRace.Angelic, 100, 75, null, null, false);
        Add(m, "DOCTRINE_BOND", "교리: 결속", "사거리 2 안에 아군이 둘 이상이면 보호막 재생 +50%", UnitRace.Angelic, 200, 150, null, null, true);
        Add(m, "DOCTRINE_SOLITUDE", "교리: 고고", "사거리 2 안에 아군이 없으면 방어력 +10", UnitRace.Angelic, 200, 150, null, null, true);
        Add(m, "LEAP_SEAL", "도약의 인장", "성위병 점멸 간격 5초", UnitRace.Angelic, 100, 25, null, "Warden", false);
        Add(m, "GUARD_BLINK", "수호 점멸", "점멸 직후 보호막 25% 회복", UnitRace.Angelic, 125, 50, "LEAP_SEAL", "Warden", false);
        Add(m, "FOCUS_LIGHT", "집광", "광휘병 광선이 두 배 빨리 강해짐", UnitRace.Angelic, 100, 75, null, "Radiant", false);
        Add(m, "LINGERING_LIGHT", "잔광", "대상이 바뀌어도 광선 세기 절반 유지", UnitRace.Angelic, 100, 100, "FOCUS_LIGHT", "Radiant", false);
        Add(m, "DEEP_SHADOW", "아득한 잔영", "잔영무사 분신 5초", UnitRace.Angelic, 75, 50, null, "Phantom", false);
        Add(m, "SHADOW_SWAP", "자리 바꿈", "체력 40% 아래에서 분신과 자리를 한 번 바꿈", UnitRace.Angelic, 100, 75, "DEEP_SHADOW", "Phantom", false);
        Add(m, "WIDE_JUDGMENT", "넓은 심판", "심판관의 범위 피해: 사거리 1.5에서 2로", UnitRace.Angelic, 125, 50, null, "Arbiter", false);
        Add(m, "DAZZLE", "눈부심", "빛기둥에 맞은 적의 공격 속도 2초간 -15%", UnitRace.Angelic, 100, 100, "WIDE_JUDGMENT", "Arbiter", false);
        Add(m, "CRYSTAL_SIGHT", "수정 조준경", "천벌포 사거리 7.5에서 8.5", UnitRace.Angelic, 150, 75, null, "Luminar", false);
        Add(m, "RAMPART_CRACK", "성벽 균열", "맞은 거점은 5초간 봉인(수리·회복을 못 받음)", UnitRace.Angelic, 100, 100, "CRYSTAL_SIGHT", "Luminar", false);
        Add(m, "GRAND_CHORD", "큰 화음", "성가대 효과: 사거리 4 안", UnitRace.Angelic, 75, 50, null, "Choir", false);
        Add(m, "AFTERGLOW", "여운", "범위를 벗어나도 효과 5초 유지", UnitRace.Angelic, 75, 50, "GRAND_CHORD", "Choir", false);
        Add(m, "IRON_VOW", "철벽 서약", "성벽기사 피해 상한 10", UnitRace.Angelic, 125, 50, null, "Bulwark", false);
        Add(m, "CHASING_BLADE", "추격의 검", "천검사 처치 후 첫 공격 2배 (소환체 제외)", UnitRace.Angelic, 150, 100, null, "SkyBlade", false);
        Add(m, "SWORD_FLIGHT", "검의 비행", "이동 중 받는 피해 -50%", UnitRace.Angelic, 100, 100, "CHASING_BLADE", "SkyBlade", false);
        Add(m, "ARK_WINGS", "빛날개 증설", "방주 빛날개 8개", UnitRace.Angelic, 200, 100, null, "Ark", false);
        Add(m, "ARK_REPAIR", "귀환 수리", "빛날개 재생 5초", UnitRace.Angelic, 150, 75, "ARK_WINGS", "Ark", false);
        Add(m, "SERAPH_FLAME", "꺼지지 않는 빛", "세라핌이 체력 전부를 갖고 부활", UnitRace.Angelic, 250, 100, null, "Seraph", false);
        Add(m, "COCOON_WARMTH", "따뜻한 고치", "고치 주변 아군 보호막 초당 +10", UnitRace.Angelic, 150, 100, "SERAPH_FLAME", "Seraph", false);
        Add(m, "LIGHT_FOUNDATION", "빛의 토대", "짓는 중인 거점에 보호막 1000", UnitRace.Angelic, 75, 25, null, "AngelServant", false);
        Add(m, "LAST_BARRIER", "마지막 방벽", "수호자가 쓰러질 때 주변 아군 보호막 50% 충전", UnitRace.Angelic, 100, 50, null, "Guardian", false);

        Add(m, "LOGISTICS", "병참", "유닛 생산 시간 -15%", UnitRace.Humanic, 150, 50, null, null, false);
        Add(m, "FIELD_WORKS", "야전 축성", "거점 건설 시간 -50%, 거점 방어력 +20", UnitRace.Humanic, 125, 25, null, null, false);
        Add(m, "COMRADES", "전우애", "주변 아군이 쓰러지면 6초간 공격 속도 +10% (3번까지)", UnitRace.Humanic, 150, 100, null, null, false);
        Add(m, "CORPSE_FEAST", "시체의 잔치", "가까이서 적이 쓰러지면 최대 체력 5% 회복", UnitRace.Demonic, 125, 75, null, null, false);
        Add(m, "BLOOD_PACT", "피의 계약", "유닛 생산 시간 -25%, 최대 체력 -2.5%", UnitRace.Demonic, 100, 50, null, null, false);
        Add(m, "BONE_WALL", "뼈의 성벽", "왕성 체력 절반(한 번)·움막 파괴 때 해골병 6기", UnitRace.Demonic, 100, 50, null, null, false);
        Add(m, "DOCTRINE_PHALANX", "교리: 방진", "거점에 3초 이상 머물다 나오면 30초간 받는 피해 -20%", UnitRace.Humanic, 200, 150, null, null, true);
        Add(m, "DOCTRINE_MARCH", "교리: 진격", "전진 명령을 받은 병력의 이동 속도 +15%", UnitRace.Humanic, 200, 150, null, null, true);
        Add(m, "DOCTRINE_RAMPAGE", "교리: 폭주", "체력 40% 아래에서 공격 속도 +25%", UnitRace.Demonic, 200, 150, null, null, true);
        Add(m, "DOCTRINE_UNDYING", "교리: 불사", "쓰러진 유닛의 20%가 15초 뒤 해골병으로 일어남", UnitRace.Demonic, 200, 150, null, null, true);
        Add(m, "CLEAVE", "베어 넘기기", "적을 처치하면 최대 체력의 15% 회복 (소환체 제외)", UnitRace.Humanic, 100, 75, "Upgrade_Fury", "Swordsman", false);
        Add(m, "STANCE_SHOT", "진지 사격", "3초 이상 제자리면 사거리 +1", UnitRace.Humanic, 125, 50, "Upgrade_FireArrow", "Archer", false);
        Add(m, "SHIELD_WALL", "방패벽", "방패병끼리 붙어 있으면 원거리 피해 -20%", UnitRace.Humanic, 125, 75, "Upgrade_IronWall", "Shielder", false);
        Add(m, "PIERCE", "관통 돌격", "돌격이 뒤의 적에게도 절반 피해", UnitRace.Humanic, 125, 100, "Upgrade_HitAndRun", "Cavalry", false);
        Add(m, "FIRST_AID", "응급 처치", "30초에 한 번, 쓰러질 아군을 살림", UnitRace.Humanic, 100, 100, "Upgrade_StatusCure", "Healer", false);
        Add(m, "SMOKE", "자욱한 연기", "용암 위의 적은 사거리 -1", UnitRace.Humanic, 75, 100, "Upgrade_LavaHell", "Mage", false);
        Add(m, "PARATROOPER", "낙하산병", "열기구가 격추되면 대검병 2명이 내림", UnitRace.Humanic, 200, 75, "Upgrade_CrashLanding", "Balloon", false);
        Add(m, "CHAIN_KILL", "연속 암살", "처치하면 1초 뒤 다시 은신 (8초에 한 번, 소환체 제외)", UnitRace.Humanic, 75, 100, "Upgrade_Assassination", "Assassin", false);
        Add(m, "WAR_DRUM", "진군의 북", "기수병 주변 아군 이동 속도 +15%", UnitRace.Humanic, 125, 25, "Upgrade_Protection", "FlagBearer", false);
        Add(m, "BRACE", "창 세우기", "멈춰 있는 장창병이 돌격하는 적을 기절시킴", UnitRace.Humanic, 100, 75, "Upgrade_Shockwave", "Spearman", false);
        Add(m, "SIEGE_BOLT", "공성 볼트", "기계(거점 포함)에 주는 피해 1.5배 추가", UnitRace.Humanic, 150, 100, "Upgrade_ElectricArrow", "Ballista", false);
        Add(m, "ANKLE_BITE", "발목 물기", "때린 적을 둔화시킴", UnitRace.Demonic, 75, 25, "Upgrade_Frenzy", "Skirmisher", false);
        Add(m, "ACID", "산성 잔해", "폭발 자리의 지상 적 방어력 -10 (4초)", UnitRace.Demonic, 75, 75, "Upgrade_Kamikaze", "Bomber", false);
        Add(m, "CORPSE_BURST", "부풀어 터지기", "쓰러진 자리에 4초간 독구름", UnitRace.Demonic, 125, 50, "Upgrade_RottenStench", "Corpse", false);
        Add(m, "BONE_SPIT", "뼈 뱉기", "체력이 절반이 되면 한 번, 앞의 적에게 80 피해", UnitRace.Demonic, 125, 25, "Upgrade_Omnivore", "Gluttony", false);
        Add(m, "HOOK", "그랩", "12초마다 뒤쪽의 적을 그랩", UnitRace.Demonic, 100, 100, "Upgrade_EnhancedHarpoon", "Harpooner", false);
        Add(m, "NIGHTMARE", "악몽 전염", "잠든 적이 깨면 곁의 적이 잠듦", UnitRace.Demonic, 75, 125, "Upgrade_Harvest", "Succubus", false);
        Add(m, "SKELETON_ARCHER", "해골 궁수", "해골병의 절반이 궁수가 됨", UnitRace.Demonic, 100, 125, "Upgrade_SkeletonMastery", "Necromancer", false);
        Add(m, "STONE_AFTERMATH", "돌의 후유증", "석상이 부서지면 주변 적이 둔화", UnitRace.Demonic, 75, 100, "Upgrade_ViperVenom", "Medusa", false);
        Add(m, "DIVE", "급강하", "전투의 첫 공격이 범위에 35 추가 피해", UnitRace.Demonic, 100, 75, "Upgrade_CrystalShatter", "Gargoyle", false);
        Add(m, "CHARGE_HORN", "돌격 나팔", "전진 명령을 받으면 주변 아군 이동 속도 +30% (30초에 한 번)", UnitRace.Demonic, 75, 75, "Upgrade_SlaughterHorn", "Trumpeter", false);
        Add(m, "ROCK_THROW", "바위 던지기", "8초마다 멀리 있는 적에게 60 범위 피해", UnitRace.Demonic, 200, 100, "Upgrade_GiantGrowth_1", "Giant", false);
        Add(m, "WHIP", "채찍질", "채굴 시간 -20%, 최대 체력 -15%", UnitRace.Demonic, 100, 0, null, "Slave", false);
        Add(m, "STORE_1", "창고 증축 1", "철재·기름 보관량 +25%", UnitRace.Humanic, 150, 50, null, null, false, true);
        Add(m, "STORE_2", "창고 증축 2", "철재·기름 보관량 +25% (합계 +50%)", UnitRace.Humanic, 300, 125, "STORE_1", null, false, true);
        Add(m, "STORE_3", "창고 증축 3", "철재·기름 보관량 +50% (합계 +100%)", UnitRace.Humanic, 500, 250, "STORE_2", null, false, true);
        Add(m, "MILITIA", "민방위", "거점이 밀려 맞서는 일꾼이 20초 동안 체력 +50%, 공격력 2배 (60초마다)", UnitRace.Humanic, 100, 50, null, null, false, true);
        Exclusive(m, "DOCTRINE_BOND", "DOCTRINE_SOLITUDE");
        Exclusive(m, "DOCTRINE_PHALANX", "DOCTRINE_MARCH");
        Exclusive(m, "DOCTRINE_RAMPAGE", "DOCTRINE_UNDYING");
    }

    public static float StoreBonus(string key) => key == "STORE_1" || key == "STORE_2" ? 0.25f : key == "STORE_3" ? 0.5f : 0f;

    // 보관량 연구가 끝나면 그 편의 창고를 처음 크기의 비율만큼 늘린다.
    public static void Expand(string team, string key)
    {
        float bonus = StoreBonus(key);
        if (bonus <= 0f) return;
        if (team == "Enemy") { if (EnemyResourceManager.I != null) EnemyResourceManager.I.Expand(bonus); }
        else if (ResourceManager.I != null) ResourceManager.I.Expand(bonus);
    }

    // 봇: 거점이 한 번이라도 밀리면 여유가 있을 때 민방위를 연구한다.
    public static void BotMilitia(string team)
    {
        var m = UpgradeManager.I;
        var d = m != null ? Find(m, "MILITIA") : null;
        if (d == null || m.IsUnlocked(d, team) || m.IsResearching(d, team) || !m.IsResearchable(d, team)) return;
        bool pushed = false;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(team) && WorkerShelter.Pushed(b)) { pushed = true; break; }
        if (!pushed) return;
        bool can = team == "Enemy" ? EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(d.ironCost, d.oilCost)
                                   : ResourceManager.I != null && ResourceManager.I.CheckCost(d.ironCost, d.oilCost);
        if (can) m.PurchaseUpgrade(d, team);
    }

    // 봇: 창고가 거의 차면 다음 단계를 연구한다. 넘쳐 버리는 자원을 줄인다.
    public static void BotStorage(string team)
    {
        var m = UpgradeManager.I;
        if (m == null) return;
        bool full = team == "Enemy"
            ? EnemyResourceManager.I != null && (EnemyResourceManager.I.currentIron >= EnemyResourceManager.I.maxIron * 0.9f || EnemyResourceManager.I.currentOil >= EnemyResourceManager.I.maxOil * 0.9f)
            : ResourceManager.I != null && (ResourceManager.I.currentIron >= ResourceManager.I.maxIron * 0.9f || ResourceManager.I.currentOil >= ResourceManager.I.maxOil * 0.9f);
        if (!full) return;
        for (int i = 1; i <= 3; i++)
        {
            var next = Find(m, "STORE_" + i);
            if (next == null || m.IsUnlocked(next, team)) continue;
            bool can = team == "Enemy" ? EnemyResourceManager.I.CheckCost(next.ironCost, next.oilCost) : ResourceManager.I.CheckCost(next.ironCost, next.oilCost);
            if (can && !m.IsResearching(next, team) && m.IsResearchable(next, team)) m.PurchaseUpgrade(next, team);
            return;
        }
    }

    // 유닛 전용 연구가 어느 유닛의 것인지(이름). 그 연구의 선행인 씬 쪽 업그레이드("Upgrade_…")도 함께 적는다.
    private static readonly Dictionary<string, string> unitOf = new Dictionary<string, string>();

    // 정보창에 보일, 이 유닛에 실제로 적용되는 끝난 연구. 단계가 있으면 가장 높은 것만.
    public static void AppliedTo(UnitController u, List<UpgradeData> result)
    {
        result.Clear();
        var m = UpgradeManager.I;
        if (m == null || u == null) return;
        foreach (var d in m.allUpgrades)
            if (d != null && m.IsUnlocked(d, u.tag) && Affects(d, u)) result.Add(d);
        for (int i = result.Count - 1; i >= 0; i--)
            if (result.Exists(other => Outranks(other, result[i]))) result.RemoveAt(i);
    }

    private static bool Outranks(UpgradeData a, UpgradeData b)
    {
        string x = a.specialAbilityKey, y = b.specialAbilityKey;
        if (string.IsNullOrEmpty(x) || string.IsNullOrEmpty(y) || x.Length != y.Length || x.Length < 3 || x[x.Length - 2] != '_') return false;
        return x.Substring(0, x.Length - 1) == y.Substring(0, y.Length - 1) && x[x.Length - 1] > y[y.Length - 1];
    }

    private static bool Affects(UpgradeData d, UnitController u)
    {
        if (!d.isCommonUpgrade && d.raceRequirement != u.unitRace) return false;
        string key = d.specialAbilityKey ?? "", type = u.unitType.ToString();
        if (u.unitType == UnitType.Skeleton) type = u.isRangedUnit && key.StartsWith("SKELETON") ? "Necromancer" : type;
        if (unitOf.TryGetValue(d.id ?? "", out var unit) || unitOf.TryGetValue(d.name, out unit)) return unit == type;
        if (d.id != null && d.id.StartsWith("lt."))
        {
            if (key == "MILITIA") return UnitKinds.IsWorker(u.unitType);
            if (key.Contains("_ATK_")) return !UnitKinds.CannotAttack(u.unitType);
            if (key == "FIELD_WORKS") return false; // 거점 건물의 방어력이라 유닛에는 붙지 않는다
            return key.StartsWith("HUMAN_DEF") || key.StartsWith("DEMON_HP") || key.StartsWith("ANGEL_SHIELD") || key.StartsWith("DOCTRINE") ||
                   key == "SHIELD_CYCLE" || key == "SANCTUARY" || key == "RETURN_LIGHT" || key == "CORPSE_FEAST" ||
                   key == "BLOOD_PACT" || key == "COMRADES";
        }
        return d.targetType == UpgradeTargetType.AllUnits || d.targetType == UpgradeTargetType.SpecificUnit && d.specificUnit == UnitKinds.Origin(u.unitType);
    }

    public static UpgradeData Find(UpgradeManager m, string key) => m.allUpgrades.Find(u => u != null && u.id == "lt." + key);

    private static void Add(UpgradeManager m, string key, string title, string about, UnitRace race, int iron, int oil,
                            string before, string unit, bool needsOutpost, bool common = false)
    {
        if (unit != null)
        {
            unitOf["lt." + key] = unit;
            if (before != null && before.StartsWith("Upgrade_")) unitOf[before] = unit;
            if (race != UnitRace.Angelic || before != null || key == "LIGHT_FOUNDATION" || key == "LAST_BARRIER") second.Add("lt." + key);
            else unitAbility.Add("lt." + key);
        }
        if (Find(m, key) != null) return;
        var d = ScriptableObject.CreateInstance<UpgradeData>();
        d.name = "Upgrade_" + key;
        d.id = "lt." + key;
        d.upgradeName = title; d.description = about;
        d.raceRequirement = race;
        d.isCommonUpgrade = common;
        if (common) d.icon = Resources.Load<Sprite>("LTArt/Icons/Upgrade_" + key);
        if (common && d.icon == null) d.icon = Resources.Load<Sprite>("LTArt/Icons/Unit_Worker"); // 그림이 오기 전
        d.ironCost = iron; d.oilCost = oil;
        d.preRequisites = new List<UpgradeData>();
        if (before != null)
        {
            var first = before.StartsWith("Upgrade_") ? m.allUpgrades.Find(u => u != null && u.name == before) : Find(m, before);
            if (first != null) d.preRequisites.Add(first);
        }
        d.excludes = new List<UpgradeData>();
        d.needsOutpost = needsOutpost;
        d.effectType = UpgradeEffectType.UnlockAbility;
        d.specialAbilityKey = key;
        if (unit != null) d.icon = Resources.Load<Sprite>("LTArt/Icons/Unit_" + unit);
        else if (race == UnitRace.Angelic && !common) d.icon = Resources.Load<Sprite>("LTArt/Icons/Unit_Guardian");
        m.allUpgrades.Add(d);
    }

    private static void Exclusive(UpgradeManager m, string a, string b)
    {
        var x = Find(m, a); var y = Find(m, b);
        if (x.excludes.Count == 0) { x.excludes.Add(y); y.excludes.Add(x); }
    }
}
