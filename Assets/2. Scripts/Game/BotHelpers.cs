using System.Collections.Generic;
using UnityEngine;

// PlayerBot과 EnemyBot이 함께 쓰는 판단 로직.
public static class BotHelpers
{
    static bool IsCombat(UnitController u) =>
        !u.isDecoy && !UnitKinds.IsWorker(u.unitType) &&
        !UnitKinds.IsFixed(u.unitType);

    // 적이 근처에 온 아군 기지 중 가장 위험한 곳. 없으면 null.
    public static BaseController FindThreatenedBase(string myTag, float radius = 12f)
    {
        BaseController worst = null;
        int worstCount = 1; // 정찰병 하나에는 전군을 돌리지 않는다.
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(myTag)) continue;
            int count = 0;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || u.CompareTag(myTag) || !IsCombat(u) || !FogOfWar.Sees(myTag, u.transform.position)) continue;
                // 자원이 두 배인 중앙 거점은 더 멀리서부터 경계한다.
                if (Vector3.Distance(u.transform.position, b.transform.position) <= (IsRich(b) ? radius * 1.5f : radius)) count++;
            }
            // 정찰병 하나는 무시하되, 둘 이상이면 중앙 거점을 다른 곳보다 먼저 지킨다.
            int weight = count > 1 && IsRich(b) ? count * 3 : count;
            if (weight > worstCount) { worst = b; worstCount = weight; }
        }
        return worst;
    }

    // 비행 적과 거인병만 칠 수 있는 유닛은 그런 적을 본 뒤에만 뽑는다. 그 전에는 같은 값어치를 하는 지상 병력으로 바꾼다.
    public static BuildStep Useful(BuildStep step, string team)
    {
        if (step.stepType != BuildStepType.Unit || step.unitType != UnitType.SkyBlade) return step;
        int side = FogOfWar.Team(team), flying = 0, have = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead) continue;
            if (u.CompareTag(team)) { if (u.unitType == UnitType.SkyBlade) have++; }
            else if ((u.isFlyingUnit || UnitController.Tall(u)) && !UnitKinds.IsDrone(u.unitType) && FogOfWar.Remembers(side, u)) flying++;
        }
        if (have < flying) return step;
        step.unitType = UnitType.Warden;
        return step;
    }

    // 다음에 살 것이 기름만 모자랄 때, 그 값의 철을 남기고도 살 수 있는 철 전용 병력
    public static bool SpareUnit(string team, int keepIron, int needOil, out UnitType type)
    {
        type = default;
        if (GameManager.I == null || SpawnManager.I == null) return false;
        bool enemy = team == "Enemy";
        int iron = enemy ? EnemyResourceManager.I.currentIron : ResourceManager.I.currentIron;
        int oil = enemy ? EnemyResourceManager.I.currentOil : ResourceManager.I.currentOil;
        if (oil >= needOil) return false;
        var race = enemy ? GameManager.I.enemyRace : GameManager.I.playerRace;
        type = race == UnitRace.Demonic ? UnitType.Skirmisher : race == UnitRace.Angelic ? UnitType.Warden : UnitType.Swordsman;
        var data = SpawnManager.I.GetUnitDataByType(type);
        return data != null && iron >= keepIron + data.ironCost && !SpawnManager.I.IsPopulationFull(team, type) && SpawnManager.I.Orders(team).Count < 3;
    }

    public static int GuardTeams = 3; // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적

    // 내 거점 앞에 적 병력이 둘 이상 와 있고 거기 내 병력이 더 약하다. 이때는 거점·일꾼·연구 값을 모으지 않고 병력부터 뽑는다.
    public static bool Threatened(string team)
    {
        if ((GuardTeams & (team == "Enemy" ? 2 : 1)) == 0) return false;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || !b.CompareTag(team)) continue;
            float theirs = 0f, mine = 0f;
            int count = 0;
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || u.isDecoy || u.IsStaticUnit || UnitKinds.IsWorker(u.unitType)) continue;
                if ((u.transform.position - b.transform.position).sqrMagnitude > 14f * 14f) continue;
                if (u.CompareTag(team)) mine += u.currentHP * 0.1f + u.attackDamage;
                else if (FogOfWar.Sees(team, u.transform.position)) { theirs += u.currentHP * 0.1f + u.attackDamage; count++; }
            }
            foreach (var u in b.garrisonedUnits)
                if (u != null && !UnitKinds.IsWorker(u.unitType)) mine += u.currentHP * 0.1f + u.attackDamage;
            if (count >= 2 && theirs > mine) return true;
        }
        return false;
    }

    // 막아야 할 때 바로 뽑는, 기름이 안 드는 병력
    public static UnitType GuardUnit(string team)
    {
        var race = team == "Enemy" ? GameManager.I.enemyRace : GameManager.I.playerRace;
        return race == UnitRace.Demonic ? UnitType.Skirmisher : race == UnitRace.Angelic ? UnitType.Warden : UnitType.Swordsman;
    }

    private static bool IsRich(BaseController b) => b.isOutpost && ConstructionManager.IsCenter(b.transform.position);

    // 성채 방어 유닛 가격은 1.5배씩 올라 창고 한도를 넘을 수 있다. 그러면 대기열에서 버려야 생산이 멈추지 않는다.
    public static bool IsNeverAffordable(UnitType type, string teamTag)
    {
        if (!UnitKinds.IsCastle(type)) return false;
        if (SpawnManager.I == null) return false;
        if (teamTag == "Player")
            return ResourceManager.I != null && (SpawnManager.I.playerDefIronCost > ResourceManager.I.maxIron || SpawnManager.I.playerDefOilCost > ResourceManager.I.maxOil);
        return EnemyResourceManager.I != null && (SpawnManager.I.enemyDefIronCost > EnemyResourceManager.I.maxIron || SpawnManager.I.enemyDefOilCost > EnemyResourceManager.I.maxOil);
    }
}
