// 종족마다 있는 일꾼과 성채 유닛을 한곳에서 가린다.
public static class UnitKinds
{
    public static bool IsWorker(UnitType t) => t == UnitType.Worker || t == UnitType.Slave || t == UnitType.AngelServant;
    public static bool IsWork(UnitType t) => t == UnitType.Palisade || t == UnitType.Turret || t == UnitType.Shrine; // 길목 건물
    public static bool IsFixed(UnitType t) => IsCastle(t) || IsWork(t); // 움직이지도 명령을 받지도 않는다
    public static bool IsDrone(UnitType t) => t == UnitType.ArkWing; // 방주를 따라다니는 빛날개
    public static bool IsCastle(UnitType t) => t == UnitType.BaseArcher || t == UnitType.BaseCorpse || t == UnitType.Sentinel;
    public static UnitType Worker(UnitRace race) =>
        race == UnitRace.Demonic ? UnitType.Slave : race == UnitRace.Angelic ? UnitType.AngelServant : UnitType.Worker;
}
