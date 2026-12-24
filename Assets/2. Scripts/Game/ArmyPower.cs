using System.Collections.Generic;
using UnityEngine;

// 전투력: 그 병력이 맞붙으면 얼마나 센지를 한 숫자로. 100이 검사 한 명 안팎이다.
// 유닛별 값은 비용이나 능력치를 눈대중으로 더한 것이 아니라, 무작위 부대끼리 수백 번 싸운 결과에 맞춘 것이다.
public static class ArmyPower
{
    private const float AIR = 0.3f;
    private static float Base(UnitType type)
    {
        switch (type)
        {
            // __CASES__
            default: return 100f;
        }
    }

    public static bool Counts(UnitController u) =>
        u != null && !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType) &&
        !UnitKinds.IsDrone(u.unitType) && !UnitKinds.IsFixed(u.unitType) && !UnitKinds.IsCastle(u.unitType);

    // 한 명의 전투력. 남은 체력과 보호막만큼, 업그레이드와 강화로 오른 만큼 달라진다.
    public static float Of(UnitController u, float enemyAir)
    {
        float value = Base(u.unitType);
        var data = u.LinkedData;
        if (data != null)
        {
            float full = data.hp + data.shield;
            float now = u.currentHP + u.currentShield;
            // 다친 유닛도 쓰러지기 전까지는 때리므로 체력의 제곱근만큼만 깎는다.
            if (full > 0f) value *= Mathf.Sqrt(Mathf.Clamp(now / full, 0f, 2.5f));
            float hits = 1f;
            if (data.attackDamage > 0f) hits = u.attackDamage * u.multiplierAttack / data.attackDamage;
            if (data.attackCooldown > 0.1f && u.attackCooldown > 0.1f) hits *= data.attackCooldown / u.attackCooldown * Mathf.Max(0.2f, u.multiplierCooldown);
            float guard = (50f + u.defense) / (50f + data.defense);
            value *= Mathf.Sqrt(Mathf.Clamp(hits * guard, 0.25f, 4f));
        }
        // 공중을 못 때리는 병력은 상대에 공중이 많을수록 값이 떨어진다.
        if (!u.HitsAir && !UnitKinds.CannotAttack(u.unitType)) value *= 1f - AIR * enemyAir;
        return value;
    }

    private static readonly List<UnitController> members = new List<UnitController>();

    // 한 편의 전투력 합. seenOnly: 안개 속에서는 본 적 병력만 센다.
    public static float Team(string tag, bool seenOnly = false)
    {
        float enemyAir = AirShare(tag == "Player" ? "Enemy" : "Player", seenOnly);
        Gather(tag, seenOnly);
        float sum = 0f;
        foreach (var u in members) sum += Of(u, enemyAir);
        return sum;
    }

    private static float AirShare(string tag, bool seenOnly)
    {
        Gather(tag, seenOnly);
        float all = 0f, air = 0f;
        foreach (var u in members)
        {
            float value = Base(u.unitType);
            all += value;
            if (u.isFlyingUnit) air += value;
        }
        return all > 0f ? air / all : 0f;
    }

    // 전장의 병력과 거점 안에 숨은 병력
    private static void Gather(string tag, bool seenOnly)
    {
        members.Clear();
        foreach (var u in UnitController.activeUnits)
            if (Counts(u) && u.CompareTag(tag) && !(seenOnly && !FogOfWar.Remembers(0, u))) members.Add(u);
        if (seenOnly) return;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(tag)) continue;
            foreach (var u in b.garrisonedUnits)
                if (Counts(u) && !members.Contains(u)) members.Add(u);
        }
    }
}
