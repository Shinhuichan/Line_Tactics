using System.Collections.Generic;
using UnityEngine;

// PlayerBot과 EnemyBot이 함께 쓰는 판단 로직.
public static class BotHelpers
{
    static bool IsCombat(UnitController u) =>
        u.unitType != UnitType.Worker && u.unitType != UnitType.Slave &&
        u.unitType != UnitType.BaseArcher && u.unitType != UnitType.BaseCorpse;

    // 적 조합에 맞춰 생산 가중치를 조정한 복사본을 돌려준다.
    public static List<BuildStep> ApplyCounterWeights(List<BuildStep> source, string myTag)
    {
        int enemies = 0, flying = 0, ranged = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.CompareTag(myTag) || !IsCombat(u)) continue;
            enemies++;
            if (u.isFlyingUnit) flying++;
            else if (u.isRangedUnit) ranged++;
        }

        var result = new List<BuildStep>(source);
        if (enemies == 0 || SpawnManager.I == null) return result;
        bool manyRanged = enemies >= 6 && ranged * 2 > enemies;

        for (int i = 0; i < result.Count; i++)
        {
            BuildStep step = result[i];
            if (step.stepType != BuildStepType.Unit) continue;
            UnitData data = SpawnManager.I.GetUnitDataByType(step.unitType);
            if (data == null) continue;

            float weight = step.weight <= 0 ? 1f : step.weight;
            // 근접 유닛은 공중을 때릴 수 없으므로 공중 유닛이 보이면 원거리를 늘린다.
            if (flying > 0 && data.isRangedUnit) weight *= 1f + 0.4f * Mathf.Min(flying, 5);
            // 적 원거리가 많으면 빠르게 파고드는 근접 유닛을 늘린다.
            if (manyRanged && !data.isRangedUnit && data.moveSpeed >= 3f) weight *= 1.5f;
            step.weight = weight;
            result[i] = step;
        }
        return result;
    }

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
                if (u == null || u.isDead || u.CompareTag(myTag) || !IsCombat(u)) continue;
                if (Vector3.Distance(u.transform.position, b.transform.position) <= radius) count++;
            }
            if (count > worstCount) { worst = b; worstCount = count; }
        }
        return worst;
    }

    // 성채 방어 유닛 가격은 1.5배씩 올라 창고 한도를 넘을 수 있다. 그러면 대기열에서 버려야 생산이 멈추지 않는다.
    public static bool IsNeverAffordable(UnitType type, string teamTag)
    {
        if (type != UnitType.BaseArcher && type != UnitType.BaseCorpse) return false;
        if (SpawnManager.I == null) return false;
        if (teamTag == "Player")
            return ResourceManager.I != null && (SpawnManager.I.playerDefIronCost > ResourceManager.I.maxIron || SpawnManager.I.playerDefOilCost > ResourceManager.I.maxOil);
        return EnemyResourceManager.I != null && (SpawnManager.I.enemyDefIronCost > EnemyResourceManager.I.maxIron || SpawnManager.I.enemyDefOilCost > EnemyResourceManager.I.maxOil);
    }
}
