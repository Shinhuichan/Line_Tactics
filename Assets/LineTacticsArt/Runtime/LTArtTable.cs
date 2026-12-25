using System.Collections.Generic;

namespace LineTacticsArt
{
    /// <summary>UnitType 과 스프라이트 시트의 대응표. prefabScale 은 프리팹의 원래 크기.</summary>
    public static class Table
    {
        /// <summary>"나를 지켜라!"의 군주. 종족 순서(휴머닉, 데모닉, 엔젤릭). 그림은 ArtSource/lords.py.</summary>
        static readonly UnitSheet[] Lords =
        {
            new UnitSheet("King", 6.0f, 1.45f, 1f), new UnitSheet("DemonKing", 6.0f, 1.45f, 1f), new UnitSheet("SkyGod", 6.0f, 1.45f, 1f),
        };
        public static UnitSheet Lord(UnitRace race) =>
            Lords[race == UnitRace.Demonic ? 1 : race == UnitRace.Angelic ? 2 : 0];
        public static bool IsLord(string name) => name == "King" || name == "DemonKing" || name == "SkyGod";

        public static readonly Dictionary<UnitType, UnitSheet> Units = new Dictionary<UnitType, UnitSheet>
        {
            { UnitType.Swordsman, new UnitSheet("Swordman", 5.25f, 1.15f, 0.5f, 1.0f) },
            { UnitType.Archer, new UnitSheet("Archer", 4.0f, 1.1f, 0.5f, 1.0f) },
            { UnitType.Shielder, new UnitSheet("Shielder", 4.2f, 1.1f, 0.5f, 1.0f) },
            { UnitType.Cavalry, new UnitSheet("Cavalry", 6.9534f, 1.25f, 0.5f, 1.0f) },
            { UnitType.Worker, new UnitSheet("Worker", 4.0f, 1.1f, 0.5f, 1.0f) },
            { UnitType.Healer, new UnitSheet("Healer", 4.2f, 1.1f, 0.5f, 1.0f) },
            { UnitType.Mage, new UnitSheet("Mage", 5.98f, 1.2f, 0.5f, 1.0f) },
            { UnitType.Assassin, new UnitSheet("Assassin", 4.0f, 1.1f, 0.5f, 1.0f) },
            { UnitType.BaseArcher, new UnitSheet("BaseArcher", 4.4f, 1.2f, 0.5f, 1.0f) },
            { UnitType.Balloon, new UnitSheet("Balloon", 8.32f, 2.0f, 0.5f, 1.0f) },
            { UnitType.FlagBearer, new UnitSheet("FlagBearer", 5.52f, 1.3f, 0.5f, 1.0f) },
            { UnitType.Spearman, new UnitSheet("Spearman", 5.75f, 1.15f, 0.5f, 1.0f) },
            { UnitType.Ballista, new UnitSheet("Ballista", 9.1929f, 1.05f, 0.5f, 1.0f) },
            { UnitType.Skirmisher, new UnitSheet("Skirmisher", 3.6f, 0.85f, 0.35f, 1.0f) },
            { UnitType.Bomber, new UnitSheet("Bomber", 5.76f, 1.1f, 0.35f, 1.0f) },
            { UnitType.Corpse, new UnitSheet("Corpse", 5.52f, 1.0f, 0.35f, 1.0f) },
            { UnitType.Gluttony, new UnitSheet("Gluttony", 5.6f, 1.2f, 0.4f, 1.1f) },
            { UnitType.Harpooner, new UnitSheet("Harpooner", 8.1333f, 1.1f, 0.35f, 1.0f) },
            { UnitType.Succubus, new UnitSheet("Succubus", 6.0f, 1.55f, 0.35f, 1.0f) },
            { UnitType.Necromancer, new UnitSheet("Necromancer", 4.8f, 1.15f, 0.35f, 1.0f) },
            { UnitType.Skeleton, new UnitSheet("Skeleton", 4.2f, 1.0f, 0.2f, 0.85f) },
            { UnitType.Medusa, new UnitSheet("Medusa", 6.72f, 1.15f, 0.35f, 1.0f) },
            { UnitType.Trumpeter, new UnitSheet("Trumpeter", 5.0f, 1.1f, 0.35f, 1.0f) },
            { UnitType.Gargoyle, new UnitSheet("Gargoyle", 6.2f, 1.6f, 0.35f, 1.0f) },
            { UnitType.Giant, new UnitSheet("Giant", 8.4f, 1.75f, 1.0f, 1.15f) },
            { UnitType.BaseCorpse, new UnitSheet("BaseCorpse", 5.76f, 1.2f, 0.35f, 1.0f) },
            { UnitType.Slave, new UnitSheet("Slave", 4.0f, 1.1f, 0.5f, 1.0f) },
        };

        /// <summary>UnitType 에 아직 없는 유닛. 같은 이름을 UnitType 에 추가하면 그림이 자동으로 붙는다.</summary>
        public static readonly Dictionary<string, UnitSheet> ByName = new Dictionary<string, UnitSheet>
        {
            { "AngelServant", new UnitSheet("AngelServant", 4.2f, 1.1f, 0.5f, 1.0f) },
            { "Warden", new UnitSheet("Warden", 4.6f, 1.25f, 0.5f, 1.0f) },
            { "Radiant", new UnitSheet("Radiant", 4.6f, 1.25f, 0.5f, 1.0f) },
            { "Bulwark", new UnitSheet("Bulwark", 5.0f, 1.3f, 0.5f, 1.0f) },
            { "Phantom", new UnitSheet("Phantom", 4.6f, 1.25f, 0.5f, 1.0f) },
            { "SkyBlade", new UnitSheet("SkyBlade", 6.0f, 1.85f, 0.5f, 1.0f) },
            { "Ark", new UnitSheet("Ark", 7.4f, 1.9f, 0.5f, 1.1f) },
            { "Seraph", new UnitSheet("Seraph", 6.8f, 1.9f, 0.5f, 1.1f) },
            { "Choir", new UnitSheet("Choir", 4.6f, 1.25f, 0.5f, 1.0f) },
            { "Guardian", new UnitSheet("Guardian", 5.0f, 1.4f, 0.5f, 1.0f) },
            { "Sentinel", new UnitSheet("Sentinel", 6.24f, 1.3f, 0.5f, 1.0f) },
            { "Arbiter", new UnitSheet("Arbiter", 5.91f, 1.45f, 0.5f, 1.0f) },
            { "Luminar", new UnitSheet("Luminar", 6.4f, 1.5f, 0.5f, 1.0f) },
            { "ArkWing", new UnitSheet("ArkWing", 3.0f, 1.0f, 0.5f, 0.9f) },
        };

        /// <summary>업그레이드로 해골병의 절반이 궁수가 된다. 종류는 같아서 원거리 여부로 고른다.</summary>
        public static readonly UnitSheet SkeletonArcher = new UnitSheet("SkeletonArcher", 4.2f, 1.0f, 0.2f, 0.85f);

        public static bool Find(UnitType type, out UnitSheet sheet) =>
            Units.TryGetValue(type, out sheet) || ByName.TryGetValue(type.ToString(), out sheet);

        public static readonly PropSheet CastleAngelic = new PropSheet("Castle_Angelic", 9.2f, 1.9f);
        public static readonly PropSheet HutAngelic = new PropSheet("Hut_Angelic", 6.6f, 1.2f);
        public static readonly PropSheet CastleHumanic = new PropSheet("Castle_Humanic", 8.4f, 1.35f);
        public static readonly PropSheet CastleDemonic = new PropSheet("Castle_Demonic", 8.8f, 1.65f);
        public static readonly PropSheet HutHumanic = new PropSheet("Hut_Humanic", 6.6f, 1.2f);
        public static readonly PropSheet HutDemonic = new PropSheet("Hut_Demonic", 6.6f, 1.15f);
        public static readonly PropSheet Iron = new PropSheet("Resource_Iron", 4.8f, 0.8f);
        public static readonly PropSheet Oil = new PropSheet("Resource_Oil", 5.4f, 1.0f);
        public static readonly PropSheet IronBig = new PropSheet("Resource_Iron_Big", 5.5f, 1.25f);
        public static readonly PropSheet OilBig = new PropSheet("Resource_Oil_Big", 5.9f, 1.55f);
    }
}
