// 종족마다 있는 일꾼과 성채 유닛을 한곳에서 가린다.
public static class UnitKinds
{
    public static bool IsWorker(UnitType t) => t == UnitType.Worker || t == UnitType.Slave || t == UnitType.AngelServant;
    public static bool IsWork(UnitType t) => t == UnitType.Palisade || t == UnitType.Turret || t == UnitType.Shrine; // 길목 건물
    public static bool IsFixed(UnitType t) => IsCastle(t) || IsWork(t); // 움직이지도 명령을 받지도 않는다
    public static bool IsDrone(UnitType t) => t == UnitType.ArkWing; // 방주를 따라다니는 빛날개
    // 공중 공격 태그. 백과사전과 생산 버튼 설명이 같은 말을 쓴다.
    public static string AirText(UnitData d)
    {
        if (CannotAttack(d.type)) return "공격 불가";
        if (d.type == UnitType.Ark) return "대공 가능";
        if (d.type == UnitType.SkyBlade) return "대공 전용";
        return d.isRangedUnit && d.type != UnitType.Luminar ? "대공 가능" : "대공 불가";
    }

    // 거대형은 지상과 비행 속성을 모두 가져 공중만 베는 천검사의 검도 닿는다. 나머지는 일반형.
    public static bool IsHuge(UnitType t, bool monarch = false) => monarch || t == UnitType.Giant || t == UnitType.Luminar;
    public static string SizeText(UnitType t, bool monarch = false) => IsHuge(t, monarch) ? "거대형" : "일반형";

    public static bool IsCastle(UnitType t) => t == UnitType.BaseArcher || t == UnitType.BaseCorpse || t == UnitType.Sentinel;
    public static UnitType Worker(UnitRace race) =>
        race == UnitRace.Demonic ? UnitType.Slave : race == UnitRace.Angelic ? UnitType.AngelServant : UnitType.Worker;
    // 스스로 공격하지 않는 유닛과 건물(치유, 지원, 소환 전담). 방주는 빛날개가 대신 공격한다.
    public static bool CannotAttack(UnitType type) =>
        type == UnitType.Shielder || type == UnitType.FlagBearer || type == UnitType.Healer ||
        type == UnitType.Trumpeter || type == UnitType.Necromancer || type == UnitType.Choir ||
        type == UnitType.Palisade || type == UnitType.Shrine;
}
