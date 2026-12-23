using System.Collections.Generic;
using UnityEngine;

// PlayerBot과 EnemyBot이 함께 쓰는 판단 로직.
public static class BotHelpers
{
    static bool IsCombat(UnitController u) =>
        u.unitType != UnitType.Worker && u.unitType != UnitType.Slave &&
        u.unitType != UnitType.BaseArcher && u.unitType != UnitType.BaseCorpse;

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
