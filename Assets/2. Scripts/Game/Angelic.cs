using System.Collections.Generic;
using UnityEngine;

// 엔젤릭 자료를 실행 중에 만든다(씬과 에셋은 그대로). 수치는 설계 문서 7장의 시작값이다.
public static class Angelic
{
    public static readonly List<UnitData> Units = new List<UnitData>();
    public static UnitData Sentinel, MainBase, Outpost, Wing;
    private static PoolManager installedPool;

    // 이름, 유닛, 체력, 보호막, 공격력, 간격, 사거리, 방어, 속도, 철, 기름, 원거리, 비행, 본뜰 유닛, 설명
    private static UnitData Make(string name, UnitType type, float hp, float shield, float attack, float cooldown, float range,
                                 float defense, float speed, int iron, int oil, bool ranged, bool flying, string about)
    {
        var d = ScriptableObject.CreateInstance<UnitData>();
        d.name = d.unitName = name;
        d.type = type; d.race = UnitRace.Angelic; d.description = about;
        d.hp = hp; d.shield = shield; d.attackDamage = attack; d.attackCooldown = cooldown; d.attackRange = range;
        d.defense = defense; d.moveSpeed = speed; d.ironCost = iron; d.oilCost = oil;
        d.isRangedUnit = ranged; d.isFlyingUnit = flying;
        d.detectRange = Mathf.Max(6f, range + 1f);
        // 수비 위치: 휴머닉·데모닉처럼 튼튼한 근접이 앞, 원거리와 지원이 뒤
        d.defendDistance = type == UnitType.Bulwark ? 3f : type == UnitType.Warden ? 2.75f : type == UnitType.Seraph ? 2.5f :
            type == UnitType.Phantom ? 2.25f : type == UnitType.SkyBlade ? 2f : type == UnitType.Guardian ? 1.75f :
            type == UnitType.Radiant || type == UnitType.Choir || type == UnitType.Arbiter ? 1.5f : type == UnitType.Luminar ? 1.1f : type == UnitType.Ark ? 1.25f :
            type == UnitType.Sentinel ? 0f : 1f;
        d.icon = Resources.Load<Sprite>("LTArt/Icons/Unit_" + type);
        return d;
    }

    private static void MakeData()
    {
        Units.Clear();
        Units.Add(Make("봉사자", UnitType.AngelServant, 80, 40, 5, 1.5f, 0.5f, 5, 0.75f, 160, 0, false, false, "자원을 캐고 거점을 짓는 일꾼입니다."));
        Units.Add(Make("성위병", UnitType.Warden, 225, 110, 28, 1.2f, 0.5f, 20, 1.5f, 200, 0, false, false, "사거리 3 안의 적에게 8초마다 점멸해 붙습니다."));
        Units.Add(Make("광휘병", UnitType.Radiant, 155, 85, 26, 0.8f, 3.5f, 5, 1.25f, 200, 30, true, false, "같은 적을 오래 비출수록 광선이 강해집니다. 2초마다 25%씩, 최대 2.5배."));
        Units.Add(Make("잔영무사", UnitType.Phantom, 145, 85, 36, 1.0f, 0.5f, 10, 2.0f, 170, 50, false, false, "10초마다 분신을 앞에 보내고, 본체는 숨어서 적 후열로 파고듭니다."));
        Units.Add(Make("성가대", UnitType.Choir, 100, 100, 0, 1f, 3f, 5, 1.25f, 100, 60, true, false, "공격하지 않습니다. 주변 아군의 공격 속도를 50% 올립니다."));
        Units.Add(Make("수호자", UnitType.Guardian, 200, 150, 10, 1.5f, 2f, 20, 1.25f, 220, 100, true, false, "주변 아군의 보호막을 전투 중에도 초당 16씩 채웁니다."));
        Units.Add(Make("성벽기사", UnitType.Bulwark, 280, 150, 45, 1.6f, 0.5f, 30, 1.0f, 260, 40, false, false, "아무리 강한 한 방도 15까지만 받습니다. 작은 공격 여럿에는 약합니다."));
        Units.Add(Make("천검사", UnitType.SkyBlade, 240, 140, 45, 0.75f, 0.75f, 10, 3.0f, 150, 150, false, true, "비행 적과 거인병, 천벌포, 군주만 공격합니다. 처치하면 다음 비행 적에게 점멸하고 보호막을 되찾습니다(소환체 제외)."));
        Units.Add(Make("방주", UnitType.Ark, 370, 250, 9, 1.0f, 5f, 15, 0.75f, 450, 220, true, true, "빛날개 6개를 따로 내보내 공격합니다. 날개는 방주의 목표를 함께 칩니다. 기계라 재울 수 없고, 잃은 날개는 8초마다 다시 만듭니다."));
        Units.Add(Make("세라핌", UnitType.Seraph, 645, 460, 70, 1.5f, 1f, 30, 1.0f, 450, 200, false, true, "쓰러지면 빛의 고치가 되고, 6초를 버티면 한 번 되살아납니다."));
        Units.Add(Make("심판관", UnitType.Arbiter, 160, 150, 32, 1.8f, 4f, 5, 1.0f, 200, 80, true, false, "적의 머리 위에 빛기둥을 내려 둘레의 지상·공중 적 6기까지 피해를 줍니다. 뭉친 병력에 강합니다."));
        var cannon = Make("천벌포", UnitType.Luminar, 305, 155, 75, 3.0f, 7.5f, 10, 0.6f, 260, 120, true, false, "멀리서 빛을 쏘는 공성 병기입니다. 기계(거점 포함)에 1.5배의 피해를 줍니다. 공중은 쏘지 못합니다.");
        cannon.isMechanical = true;
        Units.Add(cannon);
        Units.Find(u => u.type == UnitType.Ark).isMechanical = true;
        Wing = Make("빛날개", UnitType.ArkWing, 100, 0, 9, 1.0f, 5f, 0, 2.5f, 0, 0, true, true, "방주를 따라다니며 따로 공격합니다.");
        Wing.isMechanical = true;
        Sentinel = Make("수비 광휘병", UnitType.Sentinel, 150, 100, 20, 0.8f, 9f, 10, 0f, 250, 40, true, false, "거점을 지키는 수비병입니다. 같은 적을 오래 비출수록 광선이 강해집니다. 살 때마다 비싸집니다.");
    }

    private static UnitData Building(UnitData like, string name, string about, float hp, float shield, string profile)
    {
        var d = ScriptableObject.CreateInstance<UnitData>();
        d.type = like.type; d.hp = hp; d.shield = shield; d.defense = like.defense; d.isMechanical = like.isMechanical;
        d.constructionTime = like.constructionTime; d.ironCost = like.ironCost; d.oilCost = like.oilCost;
        d.attackRange = like.attackRange; d.detectRange = like.detectRange;
        d.name = d.unitName = name;
        d.race = UnitRace.Angelic; d.description = about;
        d.worldSprite = null; d.icon = Resources.Load<Sprite>("LTArt/Icons/" + profile);
        return d;
    }

    // 게임 장면마다 한 번. 필요한 관리자가 아직 없으면 아무것도 하지 않는다.
    public static void Install()
    {
        var pool = PoolManager.I;
        var spawn = SpawnManager.I;
        var build = ConstructionManager.I;
        if (pool == null || spawn == null || build == null || pool == installedPool) return;
        installedPool = pool;

        MakeData();
        spawn.angelicUnits = new List<UnitData>(Units);
        if (!spawn.baseDefenseUnits.Exists(u => u.race == UnitRace.Angelic)) spawn.baseDefenseUnits.Add(Sentinel);
        else spawn.baseDefenseUnits[spawn.baseDefenseUnits.FindIndex(u => u.race == UnitRace.Angelic)] = Sentinel;

        MainBase = Building(build.humanicMainBaseData, "대성소", "엔젤릭의 본진입니다.", 7000f, 4000f, "Building_Castle_Angelic");
        Outpost = Building(build.humanicOutpostData, "성소 초소", "엔젤릭의 확장 거점입니다.", 3500f, 2000f, "Building_Hut_Angelic");
        build.angelicMainBaseData = MainBase;
        build.angelicOutpostData = Outpost;

        foreach (var unit in Units) Register(pool, unit.type, Source(unit));
        Register(pool, UnitType.Sentinel, UnitType.BaseArcher);
        Register(pool, UnitType.ArkWing, UnitType.Balloon);
        if (UpgradeManager.I != null) RaceUpgrades.Install(UpgradeManager.I);
    }

    private static UnitType Source(UnitData d)
    {
        if (d.type == UnitType.AngelServant) return UnitType.Worker;
        if (d.isFlyingUnit) return UnitType.Balloon;
        return d.isRangedUnit ? UnitType.Archer : UnitType.Swordsman;
    }

    // 기존 유닛 틀에서 고유 능력만 떼어 새 틀을 만든다. 일꾼 능력은 남긴다.
    public static void Register(PoolManager pool, UnitType type, UnitType source)
    {
        var info = pool.poolSetupList.Find(p => p.type == source);
        if (info.prefab == null) return;
        var holder = new GameObject("Angelic_" + type);
        holder.transform.SetParent(pool.transform);
        holder.SetActive(false);
        var template = Object.Instantiate(info.prefab, holder.transform);
        foreach (var ability in template.GetComponents<UnitAbility>())
            if (!(ability is WorkerAbility)) Object.DestroyImmediate(ability);
        if (type == UnitType.Luminar) template.transform.localScale *= 1.3f; // 천벌포는 크게 보인다
        pool.Register(type, template, Mathf.Min(info.count, 20));
    }
}
