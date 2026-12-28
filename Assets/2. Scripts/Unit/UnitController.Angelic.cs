using System.Collections.Generic;
using UnityEngine;

// 엔젤릭의 보호막과 유닛별 고유 동작 (설계 문서 7장, 8장)
public partial class UnitController
{
    public float maxShield;
    public bool isDecoy;                 // 잔영무사의 분신
    // 불려 나온 것(해골병, 빛날개, 분신)은 잡아도 처치 효과를 주지 않는다.
    public bool IsSummon => isDecoy || unitType == UnitType.Skeleton || UnitKinds.IsDrone(unitType);
    public int wings;                    // 살아 있는 빛날개 수
    private readonly System.Collections.Generic.List<UnitController> wingUnits = new System.Collections.Generic.List<UnitController>();
    private UnitController ark;          // 빛날개가 따르는 방주
    public int Life => life; // 풀에서 다시 나올 때마다 달라진다
    private int life, arkLife, arkSlot;         // 풀에서 다시 꺼낸 방주를 옛 빛날개가 따라가지 않게
    private bool wingsMade;
    public bool Cocooned => cocoonTimer > 0f;

    private float baseShield, blinkTimer, rayTimer, decoyTimer, decoyLife, wingTimer, wingDamage, cocoonTimer, auraTimer;
    private int rayStacks;
    private GameObject rayTarget;
    private bool reborn, swapped, firstStrike;
    private UnitController decoy;

    private bool Has(string key) => UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(key, gameObject.tag);
    private int Level(string key) => Has(key + "_3") ? 3 : Has(key + "_2") ? 2 : Has(key + "_1") ? 1 : 0;

    private void ResetAngel(UnitData data)
    {
        baseShield = maxShield = data.shield;
        isDecoy = reborn = swapped = firstStrike = false;
        dazzledUntil = 0f;
        blinkTimer = 0f; rayTimer = 0f; rayStacks = 0; rayTarget = null;
        decoyTimer = 4f; decoyLife = 0f; decoy = null;
        cocoonTimer = 0f; auraTimer = 0f; wingTimer = 0f; wingDamage = 0f;
        wings = 0; wingUnits.Clear(); wingsMade = false; ark = null; life++;
    }

    // 기본 강화 3단계: 공격은 전 종족, 방어는 휴머닉, 체력은 데모닉, 보호막은 엔젤릭
    private void ApplyRaceUpgrades()
    {
        ApplySecondStats();
        if (unitRace == UnitRace.Humanic)
        {
            attackDamage *= 1f + 0.08f * Level("HUMAN_ATK");
            defense += 4f * Level("HUMAN_DEF");
        }
        else if (unitRace == UnitRace.Demonic)
        {
            attackDamage *= 1f + 0.08f * Level("DEMON_ATK");
            maxHP *= 1f + 0.08f * Level("DEMON_HP");
            if (Has("BLOOD_PACT")) maxHP *= 0.975f;
        }
        else
        {
            attackDamage *= 1f + 0.08f * Level("ANGEL_ATK");
            maxShield = baseShield * (1f + 0.2f * Level("ANGEL_SHIELD"));
            if (unitType == UnitType.Luminar && Has("CRYSTAL_SIGHT"))
            {
                attackRange = Mathf.Max(attackRange, 8.5f);
                detectRange = Mathf.Max(detectRange, 8.5f);
            }
        }
    }

    private float dazzledUntil; // 눈부심: 이때까지 공격이 느리다

    // 광휘포는 기계에 1.5배.
    private float SiegeBonus => unitType == UnitType.Luminar ? UnitKinds.MACHINE_BONUS : 1f;

    // 심판관의 빛기둥: 맞은 적 둘레의 다른 적에게도 피해.
    private void Splash(UnitController center, float damage)
    {
        Vector3 at = center.transform.position;
        float reach = Has("WIDE_JUDGMENT") ? 2f : 1.5f;
        bool dazzle = Has("DAZZLE");
        if (dazzle) center.Dazzle(2f);
        int hit = 0; // 둘레 피해는 한 번에 최대 6기
        for (int i = activeUnits.Count - 1; i >= 0 && hit < 6; i--)
        {
            var u = activeUnits[i];
            if (u == null || u == center || u.isDead || u.CompareTag(tag) || u.IsStaticUnit) continue;
            if ((u.transform.position - at).sqrMagnitude <= reach * reach) { u.TakeDamage(damage, false); if (dazzle) u.Dazzle(2f); hit++; }
        }
        Signals.Raise(Signals.Kind.Hit, at);
    }

    public void Dazzle(float seconds)
    {
        if (!Immune && !isDead) dazzledUntil = Time.time + seconds;
    }

    public bool Dazzled => Time.time < dazzledUntil;

    // 거인병은 덩치가 커서 공중만 베는 공격에도 맞는다.
    public static bool Tall(UnitController u) => UnitKinds.IsHuge(u.unitType, u.monarch); // 천검사의 대공 공격이 닿는 큰 유닛

    public const float GUARD_ZONE = 7.5f; // 거점 원(지름 15)의 반지름

    // 수비병은 자기 거점 원 안에 들어온 적만 친다.
    private bool OutsidePost(UnitController target) => IsStaticUnit && castleHome != null &&
        ((Vector2)(target.transform.position - castleHome.transform.position)).sqrMagnitude > GUARD_ZONE * GUARD_ZONE;

    public bool CanHit(UnitController target)
    {
        if (OutsidePost(target)) return false;
        if (UnitKinds.IsCastle(target.unitType)) return false; // 성채 유닛은 대상이 될 수 없다
        if (target.isFlyingUnit) return (isRangedUnit && unitType != UnitType.Luminar) || unitType == UnitType.SkyBlade;
        return unitType != UnitType.SkyBlade || Tall(target);
    }

    private int AlliesWithin(float radius)
    {
        int count = 0;
        foreach (var u in activeUnits)
            if (u != null && u != this && !u.isDead && u.CompareTag(tag) && !UnitKinds.IsWorker(u.unitType) &&
                Vector3.Distance(u.transform.position, transform.position) <= radius) count++;
        return count;
    }

    private void RegenShield()
    {
        if (currentShield >= maxShield) return;
        float delay = Has("SHIELD_CYCLE") ? 3f : 5f;
        bool returning = Has("RETURN_LIGHT") && RetreatOrdered;
        if (!returning && Time.time - lastDamageTime < delay) return;

        float rate = SHIELD_REGEN_RATE;
        if (Has("SANCTUARY"))
        {
            var home = FindNearestBase();
            if (home != null && Vector3.Distance(home.transform.position, transform.position) <= 6f) rate *= 2f;
        }
        if (Has("DOCTRINE_BOND") && AlliesWithin(2f) >= 2) rate *= 1.5f;
        currentShield = Mathf.Min(maxShield, currentShield + rate * Time.deltaTime);
    }

    // true면 이번 프레임의 나머지 행동을 건너뛴다.
    private bool TickAngel()
    {
        if (unitRace != UnitRace.Angelic) return false;
        if (unitType == UnitType.ArkWing) { TickWingUnit(); return true; }

        if (cocoonTimer > 0f)
        {
            cocoonTimer -= Time.deltaTime;
            StopMoving();
            if (Has("COCOON_WARMTH")) ShieldAllies(3f, 10f * Time.deltaTime);
            if (cocoonTimer <= 0f)
            {
                currentHP = maxHP * (Has("SERAPH_FLAME") ? 1f : 0.5f);
                currentShield = maxShield;
                if (hpSlider != null) hpSlider.value = currentHP;
                UpdateHealthColor();
            }
            return true;
        }

        if (isDecoy)
        {
            decoyLife -= Time.deltaTime;
            if (decoyLife <= 0f) { FinishDeath(); return true; }
            return false;
        }

        switch (unitType)
        {
            case UnitType.Warden: if (!monarch) TickBlink(); break; // 천신은 멀리서 싸운다.
            case UnitType.Phantom: TickPhantom(); break;
            case UnitType.Choir: TickChoir(); break;
            case UnitType.Guardian: ShieldAllies(3f, 16f * Time.deltaTime); break;
            case UnitType.Ark: TickWings(); break;
        }
        return false;
    }

    private void Blink(Vector3 target)
    {
        Vector3 away = transform.position - target;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.down;
        transform.position = target + away * Mathf.Max(0.4f, attackRange * 0.8f);
    }

    private void TickBlink()
    {
        blinkTimer -= Time.deltaTime;
        if (blinkTimer > 0f || isManualMove || IsRetreating()) return;
        UnitController best = null;
        float bestDistance = 3f;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(enemyTag) || u.isStealthed || !CanHit(u)) continue;
            float d = Vector3.Distance(u.transform.position, transform.position);
            if (d > attackRange + 0.3f && d < bestDistance) { best = u; bestDistance = d; }
        }
        if (best == null) return;
        Blink(best.transform.position);
        blinkTimer = Has("LEAP_SEAL") ? 5f : 8f;
        if (Has("GUARD_BLINK")) currentShield = Mathf.Min(maxShield, currentShield + maxShield * 0.25f);
    }

    private void TickPhantom()
    {
        if (isStealthed && decoy == null) isStealthed = false;
        if (decoy != null)
        {
            if (decoy.isDead || !decoy.gameObject.activeSelf || !decoy.isDecoy) { decoy = null; isStealthed = false; }
            else if (Has("SHADOW_SWAP") && !swapped && currentHP < maxHP * 0.4f)
            {
                swapped = true;
                var mine = transform.position;
                transform.position = decoy.transform.position;
                decoy.transform.position = mine;
            }
        }
        decoyTimer -= Time.deltaTime;
        if (decoyTimer > 0f || !HasEnemyInDetectRange() || IsRetreating() || PoolManager.I == null || _linkedData == null) return;
        decoyTimer = 10f;

        var go = PoolManager.I.Get(unitType);
        if (go == null) return;
        go.transform.position = transform.position + (CompareTag("Player") ? Vector3.up : Vector3.down) * 1.2f;
        decoy = go.GetComponent<UnitController>();
        decoy.Initialize(_linkedData, tag);
        decoy.isDecoy = true;
        decoy.decoyLife = Has("DEEP_SHADOW") ? 5f : 3f;
        decoy.baseAttackDamage = 0f;
        decoy.RecalculateStats();
        isStealthed = true;
        decoyStealth = decoy.decoyLife;

        // 본체는 그 틈에 후열(원거리)로 파고든다.
        UnitController back = null;
        float bestDistance = 6f;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(enemyTag) || !u.isRangedUnit || u.isFlyingUnit || u.IsStaticUnit) continue;
            float d = Vector3.Distance(u.transform.position, transform.position);
            if (d < bestDistance) { back = u; bestDistance = d; }
        }
        if (back != null) Blink(back.transform.position);
    }

    private float decoyStealth;

    private void TickChoir()
    {
        auraTimer -= Time.deltaTime;
        if (auraTimer > 0f) return;
        auraTimer = 0.3f;
        float radius = Has("GRAND_CHORD") ? 4f : 3f;
        float lasting = Has("AFTERGLOW") ? 5f : 0.5f;
        foreach (var u in activeUnits)
            if (u != null && u != this && !u.isDead && u.CompareTag(tag) &&
                Vector3.Distance(u.transform.position, transform.position) <= radius)
                u.ApplyTemporaryAttackSpeedBuff(0.5f, lasting);
    }

    private void ShieldAllies(float radius, float amount)
    {
        foreach (var u in activeUnits)
            if (u != null && !u.isDead && u.CompareTag(tag) && u.currentShield < u.maxShield &&
                Vector3.Distance(u.transform.position, transform.position) <= radius)
                u.currentShield = Mathf.Min(u.maxShield, u.currentShield + amount);
    }

    // 방주는 직접 쏘지 않고 빛날개를 만들어 내보낸다. 빛날개는 따로 움직이는 유닛이라 방주가 잠들어도 싸운다.
    private void TickWings()
    {
        int max = Has("ARK_WINGS") ? 8 : 6;
        wingUnits.RemoveAll(w => w == null || w.isDead || !w.gameObject.activeSelf || w.ark != this);
        if (!wingsMade)
        {
            wingsMade = true;
            for (int i = 0; i < max; i++) MakeWing();
        }
        else if (wingUnits.Count >= max) wingTimer = 0f;
        else
        {
            wingTimer += Time.deltaTime;
            if (wingTimer >= (Has("ARK_REPAIR") ? 5f : 8f)) { wingTimer = 0f; MakeWing(); }
        }
        wings = wingUnits.Count;
    }

    private void MakeWing()
    {
        if (PoolManager.I == null || Angelic.Wing == null) return;
        var go = PoolManager.I.Get(UnitType.ArkWing);
        if (go == null) return;
        float angle = wingUnits.Count * 0.785f;
        go.transform.position = transform.position + new Vector3((float)System.Math.Cos(angle), (float)System.Math.Sin(angle), 0f);
        var wing = go.GetComponent<UnitController>();
        wing.Initialize(Angelic.Wing, tag);
        wing.ark = this;
        wing.arkLife = life;
        wing.arkSlot = wingUnits.Count;
        wingUnits.Add(wing);
    }

    private GameObject arkAim;   // 방주가 지금 겨누는 대상
    private float arkAimTime;

    private void MarkArkTarget(GameObject target)
    {
        arkAim = target;
        arkAimTime = Time.time;
    }

    // 방주가 겨누는 대상이 있으면 빛날개는 그것부터 친다. 석화한 적은 피해를 받지 않으므로 평소처럼 고른다.
    private GameObject ArkTarget()
    {
        var aim = ark.arkAim;
        if (aim == null || !aim.activeInHierarchy || aim.CompareTag(tag) || Time.time - ark.arkAimTime > 0.1f + Time.deltaTime * 2f) return null;
        var unit = aim.GetComponent<UnitController>();
        return unit != null && (unit.isDead || unit.isStealthed || unit.isPetrified || !CanHit(unit)) ? null : aim;
    }

    private void TickWingUnit()
    {
        if (ark == null || ark.isDead || ark.life != arkLife) { FinishDeath(); return; }
        const float LEASH = 7f; // 방주에서 이보다 멀리 쫓아가지 않는다
        Vector3 home = ark.transform.position;
        GameObject aimed = ArkTarget();
        UnitController foe = null;
        float near = float.MaxValue;
        foreach (var u in activeUnits)
        {
            if (aimed != null) break;
            if (u == null || u.isDead || u.CompareTag(tag) || u.isStealthed || !CanHit(u) || !FogOfWar.Sees(tag, u.transform.position) ||
                (u.transform.position - home).sqrMagnitude > LEASH * LEASH) continue;
            float d = (u.transform.position - transform.position).sqrMagnitude;
            if (d < near) { near = d; foe = u; }
        }
        GameObject target = aimed != null ? aimed : foe != null ? foe.gameObject : null;
        if (target == null)
            foreach (var b in BaseController.activeBases)
                if (b != null && !b.CompareTag(tag) && (b.transform.position - transform.position).sqrMagnitude <= attackRange * attackRange) { target = b.gameObject; break; }

        if (target != null && Vector3.Distance(target.transform.position, transform.position) <= attackRange + 0.5f)
        {
            AttemptAttack(target);
            return;
        }
        float spin = Time.time * 1.5f + (arkSlot % 8) * 0.785f;
        Vector3 goal = target != null ? target.transform.position : home + new Vector3((float)System.Math.Cos(spin), (float)System.Math.Sin(spin), 0f) * 1.2f;
        transform.position = Vector3.MoveTowards(transform.position, goal, moveSpeed * Time.deltaTime);
    }

    private void AngelStrike(UnitController target)
    {
        float damage = attackDamage;
        if (unitType == UnitType.Radiant || unitType == UnitType.Sentinel) // 수비 광휘병도 같은 광선. 광휘병 연구는 받지 않는다.
        {
            float step = unitType == UnitType.Radiant && Has("FOCUS_LIGHT") ? 1f : 2f;
            if (rayTarget != target.gameObject || Time.time - rayLast > 2f)
            {
                rayStacks = unitType == UnitType.Radiant && Has("LINGERING_LIGHT") ? rayStacks / 2 : 0;
                rayTarget = target.gameObject;
                rayTimer = Time.time;
                rayTimer -= rayStacks * step;
            }
            rayLast = Time.time;
            rayStacks = Mathf.Min(6, (int)((Time.time - rayTimer) / step));
            damage *= 1f + 0.25f * rayStacks;
        }
        else if (unitType == UnitType.SkyBlade && firstStrike) { damage *= 2f; firstStrike = false; }

        else if (unitType == UnitType.Luminar && target.isMechanical) damage *= SiegeBonus;

        bool alive = !target.isDead;
        target.TakeDamage(damage, false);
        if (unitType == UnitType.Arbiter) Splash(target, damage * 0.6f);

        // 천검사: 처치하면 다음 비행 적에게 점멸하고 보호막을 되찾는다.
        if (unitType != UnitType.SkyBlade || !alive || !target.isDead || target.IsSummon) return;
        currentShield = maxShield;
        if (Has("CHASING_BLADE")) firstStrike = true;
        UnitController next = null;
        float best = 8f;
        foreach (var u in activeUnits)
        {
            if (u == null || u.isDead || !u.CompareTag(enemyTag) || !(u.isFlyingUnit || Tall(u))) continue;
            float d = Vector3.Distance(u.transform.position, transform.position);
            if (d < best) { best = d; next = u; }
        }
        if (next != null) Blink(next.transform.position);
    }

    private float rayLast;

    // 방어력을 적용한 뒤, 보호막이 받기 전의 마지막 조정
    private float AngelGuard(float damage)
    {
        if (unitRace != UnitRace.Angelic) return damage;
        if (cocoonTimer > 0f)
        {
            cocoonHp -= damage;
            if (cocoonHp <= 0f) { cocoonTimer = 0f; Die(); }
            return 0f;
        }
        if (unitType == UnitType.Bulwark) damage = Mathf.Min(damage, Has("IRON_VOW") ? 10f : 15f);
        if (unitType == UnitType.SkyBlade && Has("SWORD_FLIGHT") && rb.linearVelocity.sqrMagnitude > 0.1f) damage *= 0.5f;
        if (Has("DOCTRINE_SOLITUDE") && AlliesWithin(2f) == 0) damage *= (50f + defense) / (60f + defense);
        return damage;
    }

    private float cocoonHp;

    private bool TryCocoon()
    {
        if (unitRace != UnitRace.Angelic) return false;
        if (unitType == UnitType.Seraph && !reborn)
        {
            reborn = true;
            cocoonTimer = 6f;
            cocoonHp = 300f;
            currentHP = 1f;
            currentShield = 0f;
            return true;
        }
        if (unitType == UnitType.Guardian && Has("LAST_BARRIER"))
            foreach (var u in activeUnits)
                if (u != null && u != this && !u.isDead && u.CompareTag(tag) &&
                    Vector3.Distance(u.transform.position, transform.position) <= 3f)
                    u.currentShield = Mathf.Min(u.maxShield, u.currentShield + u.maxShield * 0.5f);
        return false;
    }
}
