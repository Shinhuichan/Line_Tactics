using System.Collections.Generic;
using UnityEngine;

// PlayerBot과 EnemyBot이 함께 쓰는 판단 로직.
public static class BotHelpers
{
    static bool IsCombat(UnitController u) =>
        !u.isDecoy && !UnitKinds.IsWorker(u.unitType) &&
        !UnitKinds.IsCastle(u.unitType);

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
