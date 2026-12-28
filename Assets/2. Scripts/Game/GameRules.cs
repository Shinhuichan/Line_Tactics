using UnityEngine;

// 설계 문서 2장(생산)과 5장(장기전)에서 정한 수치. 수치를 바꿀 때는 여기만 고치면 된다.
public static class GameRules
{
    public const int QUEUE_LIMIT = 10;
    public const int BASE_POPULATION = 45;
    public const int OUTPOST_POPULATION = 15;
    public const int MAX_POPULATION = 120;
    public const float SIEGE_DECAY_START = 20f * 60f;   // 20분
    public const float SIEGE_DECAY_PER_MINUTE = 0.25f;  // 1분마다 본진이 받는 피해 +25%
    public const float OUTPOST_DECAY_PER_MINUTE = 0.1f;  // 1분마다 거점이 받는 피해 +10%

    public static float BuildSeconds(UnitType type) => Practice.Active ? LESSON_SECONDS
        : BaseSeconds(type) * (UnitKinds.IsWorker(type) ? 1f : Challenge.BuildScale);

    // 연구(병참, 피의 계약)와 도전 보정을 모두 거친 뒤에도 생산은 5초보다 빨라지지 않는다. 즉시 생산(0초)과 튜토리얼은 그대로.
    public const float MIN_BUILD_SECONDS = 5f;
    public static float FloorBuild(float seconds) => seconds <= 0f || Practice.Active ? seconds : Mathf.Max(MIN_BUILD_SECONDS, seconds);

    // 튜토리얼에서만: 기다리지 않도록 생산·연구·건설을 빠르게 한다.
    public const float LESSON_SECONDS = 1.5f, LESSON_RESEARCH_SECONDS = 3f, LESSON_BUILD_SPEED = 5f;

    private static float BaseSeconds(UnitType type)
    {
        switch (type)
        {
            case UnitType.Worker: return 6f;
            case UnitType.AngelServant:
            case UnitType.Swordsman:
            case UnitType.Spearman:
            case UnitType.Archer:
            case UnitType.Assassin:
            case UnitType.Healer:
            case UnitType.FlagBearer: return 8f;
            case UnitType.Shielder: return 9f;
            case UnitType.Cavalry:
            case UnitType.Mage: return 10f;
            case UnitType.Balloon: return 11f;
            case UnitType.Ballista: return 14f;
            case UnitType.Skirmisher:
            case UnitType.Bomber:
            case UnitType.Harpooner:
            case UnitType.Trumpeter: return 5f;
            case UnitType.Slave: return 6f;
            case UnitType.Gluttony: return 11f;
            case UnitType.Corpse: return 12f;
            case UnitType.Gargoyle:
            case UnitType.Succubus: return 14f;
            case UnitType.Necromancer: return 17f;
            case UnitType.Medusa: return 18f;
            case UnitType.Giant: return 23f;
            case UnitType.Warden: return 12f;
            case UnitType.Radiant: return 13f;
            case UnitType.Phantom: return 14f;
            case UnitType.Choir:
            case UnitType.Arbiter: return 15f;
            case UnitType.Guardian: return 16f;
            case UnitType.Bulwark: return 17f;
            case UnitType.Luminar: return 18f;
            case UnitType.SkyBlade: return 19f;
            case UnitType.Ark: return 21f;
            case UnitType.Seraph: return 23f;
            default: return 0f; // 성채 유닛과 소환물은 즉시
        }
    }

    public static int Population(UnitType type)
    {
        switch (type)
        {
            case UnitType.Choir: return 3;
            case UnitType.Warden:
            case UnitType.Radiant:
            case UnitType.Phantom: return 3;
            case UnitType.Guardian:
            case UnitType.Bulwark:
            case UnitType.SkyBlade: return 4;
            case UnitType.Ark: return 6;
            case UnitType.Seraph: return 8;
            case UnitType.Arbiter: return 4;
            case UnitType.Luminar: return 5;
            case UnitType.AngelServant:
            case UnitType.Worker:
            case UnitType.Slave:
            case UnitType.Skirmisher:
            case UnitType.Bomber: return 1;
            case UnitType.Swordsman:
            case UnitType.Spearman:
            case UnitType.Archer:
            case UnitType.Assassin:
            case UnitType.Healer:
            case UnitType.FlagBearer:
            case UnitType.Harpooner:
            case UnitType.Trumpeter:
            case UnitType.Gluttony:
            case UnitType.Corpse: return 2;
            case UnitType.Shielder:
            case UnitType.Cavalry:
            case UnitType.Mage:
            case UnitType.Balloon:
            case UnitType.Gargoyle:
            case UnitType.Succubus:
            case UnitType.Necromancer:
            case UnitType.Medusa: return 3;
            case UnitType.Ballista: return 4;
            case UnitType.Giant: return 8;
            default: return 0;
        }
    }

    // 철과 기름 합계 100 이하 30초, 200 이하 45초, 그 이상 60초. 채굴 숙련 I, II만 30초, 60초로 따로 정했다.
    public static float ResearchSeconds(UpgradeData data)
    {
        if (Practice.Active) return LESSON_RESEARCH_SECONDS;
        if (data.name == "Upgrade_Mining_1") return 30f;
        if (data.name == "Upgrade_Mining_2") return 60f;
        int total = data.ironCost + data.oilCost;
        return total <= 100 ? 30f : total <= 200 ? 45f : 60f;
    }

    public static float CastleDamageMultiplier(float matchSeconds, bool outpost = false)
    {
        return 1f + Mathf.Max(0f, matchSeconds - SIEGE_DECAY_START) / 60f * (outpost ? OUTPOST_DECAY_PER_MINUTE : SIEGE_DECAY_PER_MINUTE);
    }
}
