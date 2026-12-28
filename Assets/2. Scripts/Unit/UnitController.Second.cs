using System.Collections.Generic;
using UnityEngine;

// 휴머닉과 데모닉의 유닛별 두 번째 능력 (설계 문서 8장)
public partial class UnitController
{
    private float rescueReady, stillTime, skillReady, diveLast, speedBuffUntil, speedBuff, smokedUntil, safeUntil, stealthAt, stealthEnd;
    private bool planted, smoked, spat, boneArcher;
    private Vector3 lastSpot;

    private class Zone { public Vector3 where; public string team; public float until, radius, dps, armorBreak, next; }
    private static readonly List<Zone> zones = new List<Zone>();

    private void ResetSecond()
    {
        stillTime = speedBuffUntil = speedBuff = smokedUntil = safeUntil = stealthAt = stealthEnd = 0f;
        skillReady = Time.time + 4f; diveLast = -99f;
        rescueReady = 0f;
        planted = smoked = spat = boneArcher = nightmare = false;
    }

    private bool Ready(float cooldown)
    {
        if (Time.time < skillReady) return false;
        skillReady = Time.time + cooldown;
        return true;
    }

    public void Hasten(float amount, float seconds)
    {
        if (Time.time < speedBuffUntil && amount < speedBuff) return;
        speedBuff = amount; speedBuffUntil = Time.time + seconds;
    }

    public void Smoke() { smokedUntil = Time.time + 1.1f; }

    // RecalculateStats 끝에서 사거리를 다시 정할 때 쓴다.
    private void ApplySecondStats()
    {
        if (boneArcher) attackRange = 2.5f;
        if (planted) attackRange += 1f;
        if (smoked) attackRange = Mathf.Max(0.25f, attackRange - 1f);
        if (unitType == UnitType.Slave && Has("WHIP")) maxHP *= 0.85f;
    }

    private UnitController NearestFoe(float within, System.Predicate<UnitController> fits = null)
    {
        UnitController best = null;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || u.CompareTag(tag) || u.isStealthed || u.IsStaticUnit || (fits != null && !fits(u))) continue;
            float d = Vector3.Distance(u.transform.position, transform.position);
            if (d < within) { within = d; best = u; }
        }
        return best;
    }

    // 둘레의 적에게 피해. 죽으면서 목록이 바뀌므로 복사해서 돈다.
    private void Blast(Vector3 where, float radius, float damage)
    {
        foreach (var u in activeUnits.ToArray())
            if (u != null && !u.isDead && !u.CompareTag(tag) && Vector3.Distance(u.transform.position, where) <= radius)
                u.TakeDamage(damage, false);
    }

    private void TickSecond()
    {
        bool still = (transform.position - lastSpot).sqrMagnitude < 0.0004f;
        lastSpot = transform.position;
        stillTime = still ? stillTime + Time.deltaTime : 0f;

        bool nowPlanted = UnitKinds.Origin(unitType) == UnitType.Archer && stillTime >= 3f && Has("STANCE_SHOT");
        bool nowSmoked = Time.time < smokedUntil;
        if (nowPlanted != planted || nowSmoked != smoked) { planted = nowPlanted; smoked = nowSmoked; RecalculateStats(); }

        if (stealthAt > 0f && Time.time >= stealthAt) { stealthAt = 0f; stealthEnd = Time.time + 2f; isStealthed = true; }
        if (stealthEnd > 0f && Time.time >= stealthEnd) { stealthEnd = 0f; isStealthed = false; }

        switch (unitType)
        {
            case UnitType.Spearman:
                if (stillTime >= 1.5f && Time.time >= skillReady && Has("BRACE"))
                {
                    var rider = NearestFoe(1.8f, u => { var c = u.GetComponent<CavalryAbility>(); return c != null && c.isCharging; });
                    if (rider != null) { skillReady = Time.time + 8f; rider.ApplyStun(1.5f); }
                }
                break;
            case UnitType.Harpooner:
                if (Has("HOOK") && Time.time >= skillReady)
                {
                    var prey = NearestFoe(4f, u => u.isRangedUnit && !u.IsStaticUnit && u.unitType != UnitType.Giant);
                    if (prey != null) { skillReady = Time.time + 12f; prey.ApplyPull(transform.position, 2f); }
                }
                break;
            case UnitType.Giant:
                if (Has("ROCK_THROW") && Time.time >= skillReady)
                {
                    var mark = NearestFoe(5f);
                    if (mark != null) { skillReady = Time.time + 8f; Blast(mark.transform.position, 1f, 60f); }
                }
                break;
            case UnitType.Trumpeter:
                if (Has("CHARGE_HORN") && Time.time >= skillReady && activeUnits.Exists(u => u != null && u.CompareTag(tag) && u.Advancing))
                {
                    skillReady = Time.time + 30f;
                    foreach (var u in activeUnits)
                        if (u != null && u.CompareTag(tag) && Vector3.Distance(u.transform.position, transform.position) <= 4f) u.Hasten(0.3f, 5f);
                }
                break;
            case UnitType.FlagBearer:
                if (Has("WAR_DRUM"))
                    foreach (var u in activeUnits)
                        if (u != null && u.CompareTag(tag) && Vector3.Distance(u.transform.position, transform.position) <= 3f) u.Hasten(0.15f, 0.5f);
                break;
            case UnitType.Gluttony:
                if (!spat && currentHP < maxHP * 0.5f && Has("BONE_SPIT") && NearestFoe(2.5f) != null)
                {
                    spat = true;
                    Blast(NearestFoe(2.5f).transform.position, 0.6f, 80f);
                }
                break;
        }
    }

    // 공격한 다음에 일어나는 일
    private void AfterStrike(GameObject target)
    {
        var foe = target != null ? target.GetComponent<UnitController>() : null;
        if (unitType == UnitType.Gargoyle && Has("DIVE"))
        {
            if (Time.time - diveLast > 5f && target != null) Blast(target.transform.position, 1.2f, 35f);
            diveLast = Time.time;
        }
        if (foe == null) return;
        if (unitType == UnitType.Skirmisher && !foe.isDead && Has("ANKLE_BITE")) foe.ApplySlow(0.2f);
        if (!foe.isDead || foe.IsSummon) return;
        if (unitType == UnitType.Swordsman && Has("CLEAVE")) Heal(maxHP * 0.15f, false);
        if (unitType == UnitType.Assassin && Has("CHAIN_KILL") && Ready(8f)) stealthAt = Time.time + 1f;
    }

    // 기마병 돌격이 뒤의 적까지 꿰뚫는다.
    public void Pierce(Vector3 where, float damage)
    {
        if (!Has("PIERCE")) return;
        Vector3 behind = where + (where - transform.position).normalized * 1.5f;
        var next = NearestFoe(3f, u => !u.isFlyingUnit && Vector3.Distance(u.transform.position, behind) <= 1f &&
                                        Vector3.Distance(u.transform.position, where) > 0.1f);
        if (next != null) next.TakeDamage(damage * 0.5f);
    }

    public float SiegeBoltBonus() => unitType == UnitType.Ballista && Has("SIEGE_BOLT") ? UnitKinds.MACHINE_BONUS : 1f;

    public void BecomeArcher()
    {
        boneArcher = isRangedUnit = true;
        baseAttackDamage = 10f;
        RecalculateStats();
    }

    // 방어력을 적용하기 전의 조정
    private float SecondGuard(float damage)
    {
        if (Time.time < safeUntil) return 0f;
        if (unitType == UnitType.Shielder && Has("SHIELD_WALL") &&
            activeUnits.Exists(u => u != null && u != this && !u.isDead && u.unitType == UnitType.Shielder && u.CompareTag(tag) &&
                                    Vector3.Distance(u.transform.position, transform.position) <= 1f) &&
            NearestFoe(1f) == null) damage *= 0.8f;
        foreach (var zone in zones)
            if (!Immune && !isFlyingUnit && zone.armorBreak > 0f && Time.time < zone.until && zone.team != gameObject.tag &&
                Vector3.Distance(zone.where, transform.position) <= zone.radius)
            {
                damage *= (50f + defense) / (50f + Mathf.Max(0f, defense - zone.armorBreak));
                break;
            }
        return damage;
    }

    // 치유병의 응급 처치
    private bool TryRescue()
    {
        foreach (var u in activeUnits)
        {
            if (u == null || u == this || u.isDead || u.unitType != UnitType.Healer || !u.CompareTag(tag)) continue;
            if (Vector3.Distance(u.transform.position, transform.position) > 3f || !u.Has("FIRST_AID") || Time.time < u.rescueReady) continue;
            u.rescueReady = Time.time + 30f;
            currentHP = 1f;
            safeUntil = Time.time + 2f;
            return true;
        }
        return false;
    }

    private void SecondOnFallen()
    {
        if (unitType == UnitType.Bomber && Has("ACID"))
            zones.Add(new Zone { where = transform.position, team = gameObject.tag, until = Time.time + 4f, radius = 1.5f, armorBreak = 10f });
        if (UnitKinds.Origin(unitType) == UnitType.Corpse && Has("CORPSE_BURST"))
            zones.Add(new Zone { where = transform.position, team = gameObject.tag, until = Time.time + 4f, radius = 1.5f, dps = 8f });
        if (unitType == UnitType.Balloon && Has("PARATROOPER")) Drop();
        if (isPetrified)
        {
            var caster = NearestFoe(12f, u => u.unitType == UnitType.Medusa && u.Has("STONE_AFTERMATH"));
            if (caster != null)
                foreach (var u in activeUnits)
                    if (u != null && u != this && !u.isDead && u.CompareTag(tag) && Vector3.Distance(u.transform.position, transform.position) <= 1.5f)
                        u.ApplySlow(0.3f);
        }
    }

    private void Drop()
    {
        var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(UnitType.Swordsman) : null;
        if (data == null || PoolManager.I == null) return;
        for (int i = -1; i <= 1; i += 2)
        {
            var go = PoolManager.I.Get(UnitType.Swordsman);
            if (go == null) continue;
            go.transform.position = transform.position + Vector3.right * (0.4f * i);
            var unit = go.GetComponent<UnitController>();
            unit.Initialize(data, gameObject.tag);
            unit.currentHP = unit.maxHP * 0.5f;
        }
    }

    // 잠에서 깨면 곁의 아군이 대신 잠든다. 한 번만 옮는다.
    private bool nightmare;
    private void PassNightmare()
    {
        if (nightmare) { nightmare = false; return; }
        var caster = NearestFoe(12f, u => u.unitType == UnitType.Succubus && u.Has("NIGHTMARE"));
        if (caster == null) return;
        foreach (var u in activeUnits)
            if (u != null && u != this && !u.isDead && !u.isSleeping && u.CompareTag(tag) &&
                Vector3.Distance(u.transform.position, transform.position) <= 1.5f)
            {
                u.ApplySleep(caster);
                u.nightmare = true;
                return;
            }
    }

    private static void TickZones()
    {
        for (int i = zones.Count - 1; i >= 0; i--)
        {
            var zone = zones[i];
            if (Time.time >= zone.until) { zones.RemoveAt(i); continue; }
            if (zone.dps <= 0f || Time.time < zone.next) continue;
            zone.next = Time.time + 0.5f;
            Lab.Actor = null; // 남은 구름은 주인이 없다
            foreach (var u in activeUnits.ToArray())
                if (u != null && !u.isDead && u.gameObject.tag != zone.team && !u.isFlyingUnit &&
                    Vector3.Distance(u.transform.position, zone.where) <= zone.radius)
                    u.TakeDamage(zone.dps * 0.5f, true);
        }
    }
}
