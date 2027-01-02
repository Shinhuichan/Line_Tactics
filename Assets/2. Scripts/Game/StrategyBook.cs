using System;
using System.Collections.Generic;
using UnityEngine;

// 설계 문서의 종족별 전략 7개와 일꾼 운영 전략 3개(성장, 사냥, 균형)를 모의 대전으로 다듬은 것(2026-12-25). 초반(0~5분), 중반(5~12분), 후반(12분~)마다 조합, 연구, 공격 조건이 바뀐다.
// 실행할 때 기존 BotStrategyData 형태로 만들어 봇에게 넘긴다. 수치를 고치려면 이 표만 보면 된다.
public static class StrategyBook
{
    public const float MID_START = 300f, LATE_START = 720f;

    // 이 전략의 중반·후반이 특히 잘 맞는 상대
    public enum Counter { Melee, Ranged, Flying, AntiAir }

    public class Phase
    {
        public readonly string mix, upgrades;
        public readonly float attackAt, retreat;
        public readonly int army;
        public Phase(string mix, string upgrades, float attackAt, int army, float retreat)
        { this.mix = mix; this.upgrades = upgrades; this.attackAt = attackAt; this.army = army; this.retreat = retreat; }
    }

    public class Plan
    {
        public readonly string name, finisher, opening;
        public readonly Counter counter;
        public readonly int workers;
        public readonly float expand;
        public readonly bool forward;
        public readonly Phase[] phases;
        public Plan(string name, string finisher, Counter counter, int workers, float expand, bool forward,
                    string opening, Phase early, Phase mid, Phase late)
        {
            this.name = name; this.finisher = finisher; this.counter = counter; this.workers = workers;
            this.expand = expand; this.forward = forward; this.opening = opening;
            phases = new[] { early, mid, late };
        }
    }

    public static readonly Plan[] Humanic =
    {
        new Plan("광전사 러시", "속결", Counter.Ranged, 11, 4f, true,
            "Worker:2,Swordsman:4",
            new Phase("Swordsman:10", "Fury", 100f, 8, 0.15f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 330f, 12, 0.2f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 730f, 14, 0.2f)),
        new Plan("철벽 방진", "말려 죽이기", Counter.AntiAir, 12, 16f, true,
            "Worker:3,BaseArcher:1,Swordsman:1,Shielder:1,Worker:3",
            new Phase("Swordsman:4,Shielder:3,Archer:4", "IronWall", 9999f, 99, 0.5f),
            new Phase("Assassin:5,Cavalry:4,Swordsman:6,Shielder:4,Archer:5,Healer:2", "Assassination,HitAndRun", 340f, 13, 0.25f),
            new Phase("Shielder:5,Cavalry:5,Archer:6,Healer:1,FlagBearer:1,Ballista:2,Swordsman:4", "Protection,Shockwave", 740f, 16, 0.3f)),
        new Plan("그림자와 하늘", "속결", Counter.Melee, 14, 12f, false,
            "Worker:4,BaseArcher:1,Assassin:2,Worker:2",
            new Phase("Assassin:4,Archer:3,Assassin:2,Shielder:3", "Assassination", 240f, 8, 0.6f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 340f, 11, 0.55f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 735f, 14, 0.45f)),
        new Plan("원소 재앙", "한 방", Counter.Flying, 16, 10f, true,
            "Worker:3,Swordsman:3,BaseArcher:1,Worker:3",
            new Phase("Archer:5,Swordsman:4,Shielder:2", "FireArrow", 240f, 99, 0.5f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 700f, 12, 0.3f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 730f, 15, 0.2f)),
        new Plan("빛의 창", "조이기", Counter.Ranged, 13, 11f, false,
            "Worker:2,Spearman:3,BaseArcher:1,Worker:2",
            new Phase("Spearman:7,Archer:3,Shielder:2", "Shockwave", 360f, 5, 0.55f),
            new Phase("Cavalry:5,Spearman:6,Archer:2,Shielder:3,Archer:3", "HitAndRun,Shockwave", 290f, 7, 0.55f),
            new Phase("Shielder:9,Cavalry:5,Ballista:4,Archer:6,Healer:2", "Shockwave,HitAndRun", 730f, 14, 0.2f)),
        new Plan("공성 행렬", "조이기", Counter.Melee, 13, 20f, false,
            "Worker:5,BaseArcher:1,Archer:3,Worker:2,Shielder:2",
            new Phase("Archer:6,Shielder:5", "FireArrow", 9999f, 99, 0.5f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 340f, 13, 0.25f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 730f, 15, 0.25f)),
        new Plan("깃발 아래 총진군", "속결", Counter.Flying, 10, 7f, false,
            "Worker:3,BaseArcher:1,Spearman:2,Archer:2",
            new Phase("Swordsman:4,Spearman:3,Archer:3", "", 330f, 99, 0.5f),
            new Phase("Swordsman:5,Spearman:4,Archer:5,FlagBearer:1,Healer:1", "Protection,Fury", 520f, 13, 0.2f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 730f, 15, 0.25f)),
        new Plan("일꾼 대폭발", "속결", Counter.AntiAir, 19, 18f, true,
            "Worker:4,Swordsman:3,Worker:6",
            new Phase("Swordsman:4,Shielder:2,Archer:3", "IronWall", 9999f, 99, 0.5f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 480f, 14, 0.3f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 730f, 14, 0.2f)),
        new Plan("일꾼 사냥", "속결", Counter.Ranged, 15, 10f, true,
            "Worker:4,Assassin:2,Swordsman:3,Worker:8",
            new Phase("Assassin:4,Swordsman:3,Shielder:3,Archer:3", "Assassination,Fury", 190f, 10, 0.2f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 340f, 13, 0.25f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 730f, 15, 0.25f)),
        new Plan("수비와 일꾼", "균형", Counter.Melee, 16, 16f, true,
            "Worker:3,BaseArcher:1,Spearman:3,Worker:4",
            new Phase("Spearman:4,Archer:3,Shielder:2", "IronWall", 500f, 12, 0.4f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 500f, 14, 0.35f),
            new Phase("Shielder:4,Ballista:4,Mage:4,Archer:5", "HUMAN_DEF_1,HUMAN_DEF_2,ElectricArrow,LavaHell", 730f, 15, 0.2f)),
    };

    public static readonly Plan[] Demonic =
    {
        new Plan("심연의 군세", "속결", Counter.Ranged, 8, 5f, true,
            "Slave:2,Skirmisher:4",
            new Phase("Skirmisher:10", "Frenzy", 90f, 4, 0.2f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 320f, 8, 0.2f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 730f, 10, 0.1f)),
        new Plan("고르곤의 시선", "말려 죽이기", Counter.Flying, 14, 12f, true,
            "Slave:4,BaseCorpse:1,Harpooner:2,Slave:2",
            new Phase("Corpse:4,Corpse:2", "EnhancedHarpoon", 300f, 8, 0.55f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 360f, 13, 0.5f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 735f, 13, 0.4f)),
        new Plan("세이렌의 악몽", "말려 죽이기", Counter.Melee, 18, 30f, false,
            "Slave:4,BaseCorpse:1,Slave:3",
            new Phase("Corpse:3,Succubus:2,Harpooner:2", "Harvest,Mining_1", 240f, 99, 0.5f),
            new Phase("Giant:3,Gargoyle:5,Medusa:3,Corpse:4", "GiantGrowth_1,ROCK_THROW,CrystalShatter,DIVE", 430f, 11, 0.35f),
            new Phase("Harpooner:5,Succubus:5,Corpse:2,Harpooner:4,Giant:1", "CrystalShatter", 730f, 12, 0.4f)),
        new Plan("언데드 군단", "조이기", Counter.AntiAir, 18, 14f, true,
            "Slave:3,BaseCorpse:1,Corpse:4,Slave:2",
            new Phase("Corpse:6,Gluttony:2,Harpooner:5", "RottenStench", 300f, 11, 0.4f),
            new Phase("Corpse:6,Harpooner:4,Medusa:2", "RottenStench", 580f, 12, 0.3f),
            new Phase("Gluttony:4,Gluttony:4,Corpse:4,Medusa:2,Giant:2,Harpooner:3", "SkeletonMastery,ViperVenom", 730f, 12, 0.25f)),
        new Plan("거인의 행진", "한 방", Counter.Melee, 14, 22f, false,
            "Slave:5,BaseCorpse:1,Corpse:3,Slave:3",
            new Phase("Corpse:6,Harpooner:2", "Mining_1", 9999f, 99, 0.5f),
            new Phase("Giant:3,Necromancer:2,Corpse:5,Harpooner:2", "Mining_1,GiantGrowth_1", 540f, 9, 0.25f),
            new Phase("Giant:5,Necromancer:3,Corpse:4,Trumpeter:1,Harpooner:2", "GiantGrowth_2,SlaughterHorn", 730f, 9, 0.15f)),
        new Plan("자폭 기습", "속결", Counter.AntiAir, 14, 4f, true,
            "Slave:2,Bomber:2,Skirmisher:2",
            new Phase("Bomber:5,Skirmisher:4,Corpse:3", "Kamikaze", 120f, 5, 0.05f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 320f, 11, 0.05f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 730f, 13, 0.1f)),
        new Plan("탐식의 파도", "조이기", Counter.Ranged, 14, 16f, false,
            "Slave:4,Gluttony:2,Slave:2",
            new Phase("Gluttony:4,Corpse:3,Corpse:2", "Omnivore", 9999f, 99, 0.5f),
            new Phase("Giant:3,Gargoyle:5,Medusa:3,Corpse:4", "GiantGrowth_1,ROCK_THROW,CrystalShatter,DIVE", 430f, 11, 0.35f),
            new Phase("Giant:3,Gargoyle:5,Medusa:3,Corpse:4", "GiantGrowth_1,ROCK_THROW,CrystalShatter,DIVE", 730f, 13, 0.2f)),
        new Plan("번식하는 둥지", "조이기", Counter.AntiAir, 18, 30f, false,
            "Slave:8,Corpse:1,Slave:4",
            new Phase("Corpse:3,Harpooner:2", "", 9999f, 99, 0.5f),
            new Phase("Giant:3,Corpse:5,Harpooner:2", "Mining_1,GiantGrowth_1", 540f, 3, 0.25f),
            new Phase("Giant:4,Corpse:6,Harpooner:4,Medusa:3", "BLOOD_PACT,GiantGrowth_1,RottenStench,ViperVenom", 730f, 15, 0.2f)),
        new Plan("노예 사냥", "사냥", Counter.Ranged, 15, 10f, true,
            "Slave:3,Skirmisher:4,Slave:6",
            new Phase("Skirmisher:8,Bomber:2,Harpooner:4", "Frenzy", 120f, 11, 0.2f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 320f, 8, 0.2f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 1020f, 16, 0.2f)),
        new Plan("썩은 울타리", "말려 죽이기", Counter.Melee, 16, 27f, false,
            "Slave:4,BaseCorpse:1,Corpse:2,Slave:3",
            new Phase("Corpse:4,Harpooner:3", "RottenStench", 360f, 7, 0.4f),
            new Phase("Giant:3,Corpse:3,Harpooner:2", "Mining_1,GiantGrowth_1", 540f, 3, 0.25f),
            new Phase("Corpse:6,Harpooner:4,Medusa:3", "ViperVenom,SlaughterHorn", 730f, 14, 0.25f)),
    };

    public static readonly Plan[] Angelic =
    {
        new Plan("성전의 창", "속결", Counter.Ranged, 8, 7f, true,
            "AngelServant:2,Warden:3",
            new Phase("Warden:8", "LEAP_SEAL", 150f, 4, 0.25f),
            new Phase("Warden:8,Choir:2", "LEAP_SEAL,ANGEL_ATK_1", 330f, 6, 0.3f),
            new Phase("Warden:7,Phantom:4,Choir:2", "GUARD_BLINK,ANGEL_ATK_2", 730f, 8, 0.2f)),
        new Plan("잔영 사냥", "속결", Counter.Melee, 13, 11f, false,
            "AngelServant:4,Sentinel:1,Warden:2,AngelServant:2",
            new Phase("Warden:4,Phantom:3", "DEEP_SHADOW", 270f, 4, 0.7f),
            new Phase("Phantom:7,Warden:5", "LIGHT_FOUNDATION,DEEP_SHADOW,SHADOW_SWAP", 360f, 6, 0.55f),
            new Phase("Phantom:8,Warden:4,Choir:2", "RETURN_LIGHT,ANGEL_ATK_1", 735f, 9, 0.45f)),
        new Plan("빛의 성벽", "한 방", Counter.AntiAir, 12, 30f, false,
            "AngelServant:4,Sentinel:1,Warden:5,AngelServant:2",
            new Phase("Bulwark:3,Radiant:3", "IRON_VOW", 180f, 99, 0.5f),
            new Phase("Ark:3,Warden:4,Radiant:3", "ANGEL_SHIELD_1,ANGEL_SHIELD_2,ARK_WINGS", 540f, 8, 0.35f),
            new Phase("Warden:7,Phantom:4,Choir:2", "SHADOW_SWAP,SERAPH_FLAME,GUARD_BLINK,ANGEL_ATK_2", 730f, 8, 0.2f)),
        new Plan("광휘 포열", "속결", Counter.Melee, 11, 10f, false,
            "AngelServant:4,Warden:2,AngelServant:2,Radiant:2",
            new Phase("Radiant:5,Warden:3", "FOCUS_LIGHT", 9999f, 99, 0.5f),
            new Phase("Radiant:7,Warden:3,Arbiter:2,Choir:2", "FOCUS_LIGHT,GRAND_CHORD", 330f, 6, 0.3f),
            new Phase("Radiant:7,Arbiter:3,Luminar:2,Warden:4,Choir:2,Guardian:1", "SERAPH_FLAME,LINGERING_LIGHT,WIDE_JUDGMENT,CRYSTAL_SIGHT,RAMPART_CRACK,ANGEL_ATK_2", 730f, 13, 0.2f)),
        new Plan("하늘의 성가", "한 방", Counter.Ranged, 13, 22f, false,
            "AngelServant:4,Sentinel:1,Warden:2,AngelServant:3",
            new Phase("Warden:4,Radiant:3", "", 9999f, 99, 0.5f),
            new Phase("Ark:3,Radiant:5,Warden:4", "ARK_WINGS,ANGEL_ATK_1,FOCUS_LIGHT", 500f, 11, 0.5f),
            new Phase("Ark:3,Radiant:5,Warden:4", "ARK_WINGS,ANGEL_ATK_1,FOCUS_LIGHT", 760f, 10, 0.25f)),
        new Plan("천검의 제공권", "조이기", Counter.Flying, 13, 12f, false,
            "AngelServant:4,Warden:2,Radiant:2,AngelServant:2",
            new Phase("Radiant:5,Warden:3,Bulwark:2", "ANGEL_ATK_1", 240f, 99, 0.5f),
            new Phase("SkyBlade:3,Radiant:4,Warden:4,Bulwark:3", "CHASING_BLADE", 360f, 4, 0.55f),
            new Phase("Ark:3,SkyBlade:2,Radiant:4,Warden:4,Bulwark:3", "SWORD_FLIGHT,ARK_WINGS", 740f, 13, 0.25f)),
        new Plan("세라핌 강림", "한 방", Counter.Melee, 14, 16f, true,
            "AngelServant:5,Sentinel:1,Warden:3,AngelServant:3",
            new Phase("Warden:5,Radiant:3,Guardian:3", "SHIELD_CYCLE", 9999f, 99, 0.5f),
            new Phase("Bulwark:4,Guardian:2,Radiant:4", "SHIELD_CYCLE,ANGEL_SHIELD_1,GUARD_BLINK", 600f, 10, 0.3f),
            new Phase("Seraph:3,Bulwark:4,Guardian:2,Radiant:3,Luminar:2", "SERAPH_FLAME,COCOON_WARMTH,CRYSTAL_SIGHT,Mining_1", 730f, 13, 0.2f)),
        new Plan("성소의 번영", "성장", Counter.AntiAir, 22, 18f, true,
            "AngelServant:3,Warden:3,AngelServant:6",
            new Phase("Warden:4,Radiant:3", "SHIELD_CYCLE", 9999f, 99, 0.5f),
            new Phase("Ark:3,Radiant:5,Warden:4", "ARK_WINGS,ANGEL_ATK_1,FOCUS_LIGHT", 480f, 10, 0.3f),
            new Phase("Ark:3,Radiant:5,Warden:4", "ARK_WINGS,ANGEL_ATK_1,FOCUS_LIGHT", 730f, 13, 0.2f)),
        new Plan("조용한 사냥", "사냥", Counter.Ranged, 9, 9f, true,
            "AngelServant:3,Warden:3",
            new Phase("Warden:6,Sentinel:2", "ANGEL_SHIELD_1,AFTERGLOW", 220f, 6, 0.3f),
            new Phase("Ark:3,Warden:4,Radiant:3", "ANGEL_SHIELD_1,ANGEL_SHIELD_2,ARK_WINGS", 540f, 6, 0.35f),
            new Phase("Warden:4,Phantom:7,Choir:2,Sentinel:5,Seraph:4", "ANGEL_ATK_1", 730f, 8, 0.2f)),
        new Plan("성채와 봉사", "균형", Counter.Melee, 16, 16f, false,
            "AngelServant:4,Sentinel:1,Warden:3,AngelServant:3",
            new Phase("Warden:4,Radiant:3", "IRON_VOW", 360f, 6, 0.4f),
            new Phase("Seraph:2,Radiant:5,Warden:5", "SERAPH_FLAME,ANGEL_ATK_1,ANGEL_SHIELD_1", 500f, 11, 0.35f),
            new Phase("Seraph:2,Radiant:5,Warden:5", "SERAPH_FLAME,ANGEL_ATK_1,ANGEL_SHIELD_1", 730f, 13, 0.25f)),
    };

    // 보통 난이도가 쓰는 차상위 10종. 같은 계열(이름)에서 위 표 다음으로 성적이 좋았던 조합이다.
    public static readonly Plan[] HumanicSecond =
    {
        new Plan("광전사 러시", "속결", Counter.Ranged, 11, 4f, true,
            "Worker:2,Swordsman:4",
            new Phase("Swordsman:10", "Fury", 100f, 8, 0.15f),
            new Phase("Assassin:5,Cavalry:4,Swordsman:6,Shielder:4,Archer:5,Healer:2,Shielder:4", "Assassination,HitAndRun", 340f, 13, 0.25f),
            new Phase("Ballista:6,Cavalry:6,Swordsman:6", "ElectricArrow,WAR_DRUM,SIEGE_BOLT,HitAndRun", 730f, 14, 0.2f)),
        new Plan("철벽 방진", "말려 죽이기", Counter.AntiAir, 12, 16f, true,
            "Worker:3,BaseArcher:1,Swordsman:1,Shielder:1,Worker:3",
            new Phase("Swordsman:4,Shielder:3,Archer:4", "IronWall", 9999f, 99, 0.5f),
            new Phase("Assassin:5,Cavalry:4,Swordsman:6,Shielder:4,Archer:5,Healer:2", "Assassination,HitAndRun", 340f, 13, 0.25f),
            new Phase("Shielder:5,Cavalry:5,Archer:6,Healer:1,FlagBearer:1,Ballista:2,Swordsman:4", "Assassination,CHAIN_KILL,Protection,Shockwave", 740f, 16, 0.3f)),
        new Plan("그림자와 하늘", "속결", Counter.Melee, 14, 12f, false,
            "Worker:4,BaseArcher:1,Assassin:2,Worker:2",
            new Phase("Assassin:4,Archer:3,Assassin:2,Shielder:3", "Assassination", 240f, 8, 0.6f),
            new Phase("Balloon:4,Assassin:4,Shielder:3,Archer:3,Shielder:2,Archer:2", "Assassination", 340f, 11, 0.55f),
            new Phase("Balloon:5,Assassin:5,Shielder:3,Archer:4,Archer:2,Ballista:2", "LavaHell,SMOKE,CrashLanding,HitAndRun", 735f, 14, 0.45f)),
        new Plan("원소 재앙", "한 방", Counter.Flying, 16, 10f, true,
            "Worker:3,Swordsman:4,BaseArcher:1,Worker:3",
            new Phase("Archer:5,Swordsman:4,Shielder:2", "FireArrow", 240f, 99, 0.5f),
            new Phase("Swordsman:4,Shielder:2,Ballista:3,Mage:3,Archer:4", "FireArrow,CLEAVE,ElectricArrow", 700f, 12, 0.3f),
            new Phase("Shielder:2,Ballista:4,Mage:4,Archer:5", "HUMAN_DEF_1,HUMAN_DEF_2,ElectricArrow,LavaHell", 730f, 15, 0.2f)),
        new Plan("빛의 창", "조이기", Counter.Ranged, 11, 11f, false,
            "Worker:3,Spearman:3,BaseArcher:1,Worker:2",
            new Phase("Spearman:7,Archer:3,Shielder:2", "Shockwave", 360f, 5, 0.55f),
            new Phase("Cavalry:5,Spearman:6,Archer:2,Shielder:3,Archer:3", "Fury,CLEAVE,HitAndRun,Shockwave", 410f, 7, 0.55f),
            new Phase("Cavalry:5,Spearman:5,Ballista:3,Archer:4,Shielder:3,Healer:2", "ElectricArrow,HitAndRun", 740f, 14, 0.35f)),
        new Plan("공성 행렬", "조이기", Counter.Melee, 13, 20f, false,
            "Worker:5,BaseArcher:1,Archer:3,Worker:2,Shielder:2",
            new Phase("Archer:9,Shielder:5", "FireArrow", 9999f, 99, 0.5f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 340f, 13, 0.25f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 730f, 15, 0.25f)),
        new Plan("깃발 아래 총진군", "한 방", Counter.Flying, 10, 9f, false,
            "Worker:3,BaseArcher:1,Spearman:2,Archer:2",
            new Phase("Swordsman:4,Spearman:3,Archer:3", "Protection", 9999f, 99, 0.5f),
            new Phase("Swordsman:5,Spearman:4,Archer:5,FlagBearer:1,Healer:1", "Protection,Fury", 520f, 15, 0.2f),
            new Phase("Swordsman:6,Spearman:4,Archer:6,FlagBearer:2,Healer:2", "Shockwave,FireArrow", 730f, 18, 0.1f)),
        new Plan("일꾼 대폭발", "속결", Counter.AntiAir, 19, 18f, true,
            "Worker:4,Swordsman:3,Worker:6",
            new Phase("Swordsman:4,Shielder:2,Archer:3", "IronWall", 9999f, 99, 0.5f),
            new Phase("Cavalry:3,Shielder:4,Archer:6,Ballista:5,Healer:1,Ballista:3", "FIELD_WORKS,Protection", 480f, 14, 0.3f),
            new Phase("Shielder:6,Cavalry:5,Ballista:4,Archer:6,Healer:2", "Shockwave,HitAndRun", 730f, 14, 0.2f)),
        new Plan("일꾼 사냥", "속결", Counter.Ranged, 15, 10f, true,
            "Worker:4,Assassin:2,Swordsman:1,Worker:8",
            new Phase("Assassin:4,Swordsman:3,Shielder:3,Archer:3", "Assassination,Fury", 190f, 10, 0.2f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6", "ElectricArrow,SIEGE_BOLT,HitAndRun", 410f, 13, 0.25f),
            new Phase("Ballista:5,Cavalry:6,Swordsman:6,Archer:2", "ElectricArrow,SIEGE_BOLT,HitAndRun", 730f, 15, 0.25f)),
        new Plan("수비와 일꾼", "균형", Counter.Melee, 16, 16f, true,
            "Worker:3,BaseArcher:1,Spearman:3,Worker:4",
            new Phase("Spearman:4,Archer:3,Shielder:2", "IronWall", 360f, 8, 0.4f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 700f, 14, 0.35f),
            new Phase("Balloon:6,Ballista:4,Shielder:3,Cavalry:3", "CrashLanding,PARATROOPER,FireArrow", 730f, 18, 0.25f)),
    };

    public static readonly Plan[] DemonicSecond =
    {
        new Plan("심연의 군세", "속결", Counter.Ranged, 8, 4f, true,
            "Slave:2,Skirmisher:4",
            new Phase("Skirmisher:10", "Frenzy", 90f, 4, 0.2f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 320f, 8, 0.2f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 730f, 10, 0.1f)),
        new Plan("고르곤의 시선", "말려 죽이기", Counter.Flying, 16, 12f, true,
            "Slave:4,BaseCorpse:1,Harpooner:2,Slave:2",
            new Phase("Corpse:4,Corpse:2", "EnhancedHarpoon", 300f, 8, 0.55f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "DIVE,DEMON_ATK_1", 320f, 8, 0.2f),
            new Phase("Harpooner:4,Medusa:4,Trumpeter:1,Giant:3,Giant:2", "DEMON_HP_1,DEMON_HP_2,SlaughterHorn,Frenzy", 620f, 13, 0.4f)),
        new Plan("세이렌의 악몽", "말려 죽이기", Counter.Melee, 18, 20f, false,
            "Slave:4,BaseCorpse:1,Slave:3",
            new Phase("Corpse:3,Succubus:2,Harpooner:2", "Harvest", 9999f, 99, 0.5f),
            new Phase("Succubus:5,Gargoyle:2,Corpse:2,Harpooner:3,Corpse:2", "EnhancedHarpoon,HOOK,Harvest,CrystalShatter", 460f, 9, 0.7f),
            new Phase("Gargoyle:5,Succubus:5,Corpse:2,Harpooner:4,Giant:1", "CrystalShatter", 730f, 12, 0.4f)),
        new Plan("언데드 군단", "조이기", Counter.AntiAir, 18, 18f, false,
            "Slave:3,Corpse:4,Slave:2",
            new Phase("Corpse:6,Gluttony:2,Harpooner:5", "RottenStench", 300f, 11, 0.4f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 480f, 12, 0.3f),
            new Phase("Gargoyle:8,Medusa:3,Corpse:4", "CrystalShatter,DIVE,DEMON_ATK_1", 730f, 12, 0.25f)),
        new Plan("거인의 행진", "한 방", Counter.Melee, 16, 22f, false,
            "Slave:5,BaseCorpse:1,Corpse:3,Slave:3",
            new Phase("Corpse:6,Harpooner:2", "Mining_1,DOCTRINE_UNDYING", 9999f, 99, 0.5f),
            new Phase("Giant:3,Corpse:5,Harpooner:2", "Mining_1,GiantGrowth_1", 540f, 11, 0.25f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 730f, 13, 0.2f)),
        new Plan("자폭 기습", "속결", Counter.AntiAir, 14, 4f, true,
            "Slave:2,Bomber:2,Skirmisher:2",
            new Phase("Bomber:5,Skirmisher:4,Corpse:3", "Kamikaze", 120f, 5, 0.05f),
            new Phase("Bomber:5,Skirmisher:6,Corpse:2,Harpooner:3,Corpse:3", "DOCTRINE_UNDYING,BONE_WALL,Kamikaze,Frenzy", 320f, 11, 0.05f),
            new Phase("Bomber:6,Skirmisher:5,Trumpeter:1,Corpse:3,Harpooner:4,Giant:1", "SlaughterHorn", 730f, 13, 0.1f)),
        new Plan("탐식의 파도", "조이기", Counter.Ranged, 14, 16f, false,
            "Slave:4,Gluttony:2,Slave:2",
            new Phase("Gluttony:4,Corpse:3,Corpse:2", "CHARGE_HORN,Omnivore", 9999f, 99, 0.35f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 430f, 15, 0.35f),
            new Phase("Gluttony:5,Corpse:5,Succubus:3,Medusa:3", "Omnivore,BONE_SPIT,Harvest,RottenStench,CORPSE_BURST", 730f, 13, 0.2f)),
        new Plan("번식하는 둥지", "조이기", Counter.AntiAir, 18, 30f, false,
            "Slave:8,BaseCorpse:1,Corpse:1,Slave:4",
            new Phase("Corpse:3,Harpooner:2", "", 9999f, 99, 0.5f),
            new Phase("Giant:3,Corpse:5,Harpooner:2", "GiantGrowth_1", 540f, 7, 0.25f),
            new Phase("Giant:4,Corpse:6,Harpooner:4,Medusa:3", "GiantGrowth_1,RottenStench,ViperVenom", 730f, 15, 0.2f)),
        new Plan("노예 사냥", "사냥", Counter.Ranged, 15, 10f, true,
            "Slave:3,Skirmisher:4,Slave:6",
            new Phase("Skirmisher:8,Bomber:2,Corpse:4", "Frenzy", 170f, 11, 0.2f),
            new Phase("Succubus:5,Gargoyle:5,Corpse:6", "Harvest,NIGHTMARE,CrystalShatter,DIVE", 340f, 13, 0.25f),
            new Phase("Succubus:5,Gargoyle:5,Corpse:6", "Harvest,NIGHTMARE,CrystalShatter,DIVE", 730f, 16, 0.2f)),
        new Plan("썩은 울타리", "말려 죽이기", Counter.Melee, 16, 27f, false,
            "Slave:4,BaseCorpse:1,Corpse:2,Slave:3",
            new Phase("Corpse:4,Harpooner:3", "RottenStench", 360f, 7, 0.4f),
            new Phase("Giant:3,Corpse:3,Harpooner:2", "GiantGrowth_1", 540f, 3, 0.35f),
            new Phase("Gluttony:4,Gluttony:4,Corpse:4,Medusa:2,Giant:2,Harpooner:3", "SkeletonMastery,ViperVenom", 730f, 12, 0.25f)),
    };

    public static readonly Plan[] AngelicSecond =
    {
        new Plan("성전의 창", "속결", Counter.Ranged, 8, 6f, true,
            "AngelServant:2,Warden:3",
            new Phase("Warden:8", "LEAP_SEAL", 150f, 4, 0.25f),
            new Phase("Radiant:6,Warden:5,Bulwark:3,Choir:2", "IRON_VOW,ANGEL_ATK_1,ANGEL_ATK_2,GRAND_CHORD", 330f, 6, 0.3f),
            new Phase("Radiant:6,Warden:5,Bulwark:3,Choir:2", "IRON_VOW,ANGEL_ATK_1,ANGEL_ATK_2,GRAND_CHORD", 730f, 8, 0.2f)),
        new Plan("잔영 사냥", "속결", Counter.Melee, 13, 11f, false,
            "AngelServant:4,Sentinel:1,Warden:2,AngelServant:1",
            new Phase("Warden:4,Phantom:3", "DEEP_SHADOW", 270f, 4, 0.7f),
            new Phase("Phantom:7,Warden:5", "LIGHT_FOUNDATION,CRYSTAL_SIGHT,DEEP_SHADOW,SHADOW_SWAP", 360f, 4, 0.55f),
            new Phase("Phantom:8,Warden:4,Choir:2", "RETURN_LIGHT,ANGEL_ATK_1", 735f, 9, 0.45f)),
        new Plan("빛의 성벽", "한 방", Counter.AntiAir, 12, 30f, true,
            "AngelServant:4,Sentinel:1,Warden:5,AngelServant:2",
            new Phase("Bulwark:3,Radiant:3,Choir:2", "IRON_VOW", 180f, 99, 0.5f),
            new Phase("Ark:3,Warden:4,Radiant:3", "ARK_WINGS", 540f, 8, 0.5f),
            new Phase("Warden:7,Phantom:4,Choir:2", "SHADOW_SWAP,SERAPH_FLAME,GUARD_BLINK,ANGEL_ATK_2", 730f, 8, 0.2f)),
        new Plan("광휘 포열", "속결", Counter.Melee, 11, 10f, false,
            "AngelServant:4,Warden:2,AngelServant:2,Radiant:2",
            new Phase("Radiant:5,Warden:3", "FOCUS_LIGHT", 9999f, 99, 0.5f),
            new Phase("Ark:3,Radiant:5,Warden:4", "ARK_WINGS,ANGEL_ATK_1,FOCUS_LIGHT", 330f, 6, 0.3f),
            new Phase("Ark:3,Radiant:5,Warden:4", "ARK_WINGS,ANGEL_ATK_1,FOCUS_LIGHT", 730f, 13, 0.2f)),
        new Plan("하늘의 성가", "한 방", Counter.Ranged, 13, 22f, true,
            "AngelServant:4,Sentinel:1,Warden:2,AngelServant:3",
            new Phase("Warden:4,Radiant:3", "LINGERING_LIGHT", 9999f, 99, 0.4f),
            new Phase("Bulwark:3,Radiant:5,Choir:2", "ANGEL_ATK_1", 500f, 11, 0.5f),
            new Phase("Seraph:2,Bulwark:4,Radiant:4,Arbiter:3,Guardian:2", "ANGEL_SHIELD_1,FOCUS_LIGHT,WIDE_JUDGMENT,DAZZLE", 730f, 13, 0.2f)),
        new Plan("천검의 제공권", "조이기", Counter.Flying, 13, 12f, false,
            "AngelServant:4,Warden:2,Radiant:2,AngelServant:2",
            new Phase("Radiant:5,Warden:5,Bulwark:2", "ANGEL_ATK_1", 240f, 99, 0.5f),
            new Phase("SkyBlade:3,Radiant:4,Warden:4,Bulwark:3,Arbiter:4", "CHASING_BLADE", 360f, 4, 0.55f),
            new Phase("Ark:3,SkyBlade:2,Radiant:3,Warden:4,Bulwark:3", "SWORD_FLIGHT,ANGEL_SHIELD_1,ARK_WINGS", 740f, 13, 0.25f)),
        new Plan("세라핌 강림", "한 방", Counter.Melee, 14, 16f, true,
            "AngelServant:5,Sentinel:1,Warden:3,AngelServant:3",
            new Phase("Warden:5,Radiant:3,Guardian:3", "SHIELD_CYCLE", 9999f, 99, 0.5f),
            new Phase("Bulwark:4,Guardian:2,Radiant:4", "Mining_1,SHIELD_CYCLE,ANGEL_SHIELD_1,GUARD_BLINK", 600f, 10, 0.3f),
            new Phase("Seraph:3,Bulwark:4,Guardian:2,Radiant:3,Luminar:2", "SERAPH_FLAME,COCOON_WARMTH,CRYSTAL_SIGHT,Mining_1", 730f, 13, 0.2f)),
        new Plan("성소의 번영", "성장", Counter.AntiAir, 22, 18f, true,
            "AngelServant:3,Warden:3,AngelServant:6",
            new Phase("Warden:4,Radiant:3", "SHIELD_CYCLE", 9999f, 99, 0.5f),
            new Phase("Bulwark:3,Radiant:3,Guardian:2,Guardian:2", "SHIELD_CYCLE,IRON_VOW", 480f, 6, 0.3f),
            new Phase("Seraph:2,Bulwark:4,Radiant:4,Arbiter:3,Guardian:2", "ANGEL_SHIELD_1,FOCUS_LIGHT,WIDE_JUDGMENT,DAZZLE", 730f, 13, 0.2f)),
        new Plan("조용한 사냥", "사냥", Counter.Ranged, 9, 9f, true,
            "AngelServant:3,Warden:3",
            new Phase("Warden:6,Sentinel:2", "SHIELD_CYCLE,DOCTRINE_SOLITUDE,ANGEL_SHIELD_1,AFTERGLOW", 220f, 6, 0.3f),
            new Phase("Warden:5,Phantom:5,Sentinel:3,Choir:1", "DEEP_SHADOW,SHADOW_SWAP", 360f, 12, 0.55f),
            new Phase("Warden:6,Phantom:7,Choir:2,Sentinel:4", "ANGEL_ATK_1", 730f, 8, 0.2f)),
        new Plan("성채와 봉사", "균형", Counter.Melee, 16, 16f, true,
            "AngelServant:4,Sentinel:1,Warden:3,AngelServant:3",
            new Phase("Warden:4,Radiant:3", "IRON_VOW", 360f, 6, 0.4f),
            new Phase("Bulwark:3,Radiant:5,Warden:3,Choir:2", "ANGEL_ATK_1", 700f, 9, 0.35f),
            new Phase("Bulwark:4,Radiant:4,Arbiter:2,Luminar:2,Guardian:2,Choir:2", "ANGEL_SHIELD_1,WIDE_JUDGMENT,DOCTRINE_BOND,RAMPART_CRACK,CRYSTAL_SIGHT,ANGEL_ATK_2", 730f, 13, 0.25f)),
    };

    // 그 난이도의 BOT이 고르는 전략표. 보통은 차상위 10종, 쉬움과 어려움은 상위 10종에서 고른다.
    public static Plan[] For(UnitRace race, Difficulty.Level level) =>
        level != Difficulty.Level.Normal && level != Difficulty.Level.Expert ? Of(race) : race == UnitRace.Demonic ? DemonicSecond : race == UnitRace.Angelic ? AngelicSecond : HumanicSecond;

    public static Plan[] Of(UnitRace race) => race == UnitRace.Demonic ? Demonic : race == UnitRace.Angelic ? Angelic : Humanic;

    // For가 돌려준 표에서 고를 번호. 쉬움과 어려움은 보통 난이도의 다른 종족 모의 대전(전략마다 80판, 2026-12-25)에서 많이 진 셋과 많이 이긴 넷이다.
    // 전략 자체는 바꾸지 않는다. 어려움은 상대에 맞춰 갈아탈 때도 이 넷 안에서만 고른다.
    public static int[] Pool(UnitRace race, Difficulty.Level level)
    {
        bool demonic = race == UnitRace.Demonic, angelic = race == UnitRace.Angelic;
        if (level <= Difficulty.Level.Novice) return angelic ? new[] { 4, 6, 8 } : demonic ? new[] { 2, 6, 8 } : new[] { 2, 4, 6 };
        if (level == Difficulty.Level.Hard) return angelic ? new[] { 1, 3, 5, 7 } : demonic ? new[] { 0, 4, 7, 9 } : new[] { 3, 5, 7, 9 };
        return new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
    }

    // 첫 빌드 글에 쓰는 일꾼 유닛 이름. 0 휴머닉, 1 데모닉, 2 엔젤릭.
    public static string WorkerKey(int race) => race == 1 ? "Slave" : race == 2 ? "AngelServant" : "Worker";

    public static int PhaseAt(float seconds) => seconds < MID_START ? 0 : seconds < LATE_START ? 1 : 2;

    // "Swordsman:4,Healer:2" 형태를 읽는다.
    public static List<KeyValuePair<UnitType, int>> Parse(string text)
    {
        var list = new List<KeyValuePair<UnitType, int>>();
        foreach (var part in text.Split(','))
        {
            var pair = part.Split(':');
            list.Add(new KeyValuePair<UnitType, int>((UnitType)Enum.Parse(typeof(UnitType), pair[0]), int.Parse(pair[1])));
        }
        return list;
    }

    public static UpgradeData Upgrade(string name) =>
        UpgradeManager.I != null ? UpgradeManager.I.allUpgrades.Find(u => u != null && u.name == "Upgrade_" + name) : null;

    public static BotStrategyData Build(Plan plan, int index, UnitRace race, bool midGame = false)
    {
        var phase = plan.phases[index];
        // 중반과 후반에는 종족 강화와 교리도 연구한다. 이미 끝났거나 못 여는 것은 봇이 건너뛴다.
        string common = index == 0 || PartBot.Owns(plan) ? "" : race == UnitRace.Demonic ? (index == 1 ? ",DEMON_HP_1,CORPSE_FEAST" : ",DEMON_ATK_1,DOCTRINE_RAMPAGE")
                      : race == UnitRace.Angelic ? (index == 1 ? ",SHIELD_CYCLE" : ",ANGEL_SHIELD_1,DOCTRINE_BOND")
                      : (index == 1 ? ",HUMAN_ATK_1,LOGISTICS" : ",HUMAN_DEF_1,DOCTRINE_PHALANX");
        var data = ScriptableObject.CreateInstance<BotStrategyData>();
        data.name = $"{plan.name} {(index == 0 ? "초반" : index == 1 ? "중반" : "후반")}";
        data.strategyRace = race;
        data.strategyDescription = plan.finisher;
        data.switchOnAttackFailure = false;
        data.openingBuildOrder = new List<BuildStep>();
        data.midGameComposition = new List<BuildStep>();
        data.attackWaves = new List<AttackWave>();

        var mix = Parse(phase.mix);
        if (index == 0 && !midGame) // 도중에 갈아탈 때는 첫 빌드를 다시 밟지 않는다
            foreach (var step in Parse(plan.opening)) data.openingBuildOrder.Add(Unit(step.Key, step.Value, 1f));
        else // 단계를 넘기면 주력 몇 기를 먼저 뽑고 시작한다.
            data.openingBuildOrder.Add(Unit(mix[0].Key, 2, 1f));

        foreach (var entry in mix) data.midGameComposition.Add(Unit(entry.Key, 1, entry.Value * 10f));

        // 연구는 병력 몇 기 뒤에 순서대로 넣는다. 이미 끝낸 것은 봇이 건너뛴다.
        foreach (var name in (phase.upgrades + common).Split(','))
        {
            var upgrade = Upgrade(name);
            if (upgrade == null) continue;
            var step = new BuildStep { stepType = BuildStepType.Upgrade, upgradeData = upgrade, weight = 15f };
            data.openingBuildOrder.Add(step);
            data.midGameComposition.Add(step);
        }

        data.attackWaves.Add(new AttackWave
        {
            timing = phase.attackAt, requiredArmy = phase.army, retreatThreshold = phase.retreat,
            requiredUnits = new List<UnitCountPair>()
        });
        data.repeatWaveInterval = plan.finisher == "말려 죽이기" ? 45f : plan.finisher == "한 방" ? 100f : 60f;
        data.idealWorkerCount = plan.workers;
        data.expansionBaseWeight = plan.expand;
        data.expansionSensitivity = 0.5f;
        data.expansionPolicy = plan.forward ? ExpansionPolicy.ForwardBase : ExpansionPolicy.SafeExpand;
        return data;
    }

    private static BuildStep Unit(UnitType type, int count, float weight) =>
        new BuildStep { stepType = BuildStepType.Unit, unitType = type, count = count, weight = Mathf.Min(100f, weight) };
}
