using UnityEngine;

// 멀티 대전: 호스트가 상대에게 보내는 유닛의 상태와, 받은 쪽(상대·관전 화면)에서 그대로 보여 주는 일.
// 받은 쪽의 유닛은 스스로 생각하거나 움직이지 않는다.
public partial class UnitController
{
    [System.NonSerialized] public int netId;   // 이번 생의 번호. 풀에서 다시 꺼내면 바뀐다
    [System.NonSerialized] public int strikes; // 공격한 횟수. 받은 쪽은 늘어난 것을 보고 때리는 동작을 한다
    private static int lastNetId;

    [System.Flags]
    public enum Mark
    {
        None = 0, Stealth = 1, Stunned = 2, Sleeping = 4, Petrified = 8, Poisoned = 16, Burning = 32, Shocked = 64, Slowed = 128,
        Unhealable = 256, Trumpet = 512, Decoy = 1024, Holding = 2048, Hurt = 4096, Building = 8192, Builder = 16384, Skill = 32768
    }

    private void NewLife()
    {
        netId = lastNetId = lastNetId >= 65000 ? 1 : lastNetId + 1;
        strikes = 0;
    }

    public Mark Marks
    {
        get
        {
            var m = Mark.None;
            if (isStealthed) m |= Mark.Stealth;
            if (isStunned) m |= Mark.Stunned;
            if (isSleeping) m |= Mark.Sleeping;
            if (isPetrified) m |= Mark.Petrified;
            if (isPoisoned) m |= Mark.Poisoned;
            if (isBurning) m |= Mark.Burning;
            if (isShocked) m |= Mark.Shocked;
            if (isSlowed) m |= Mark.Slowed;
            if (isUnhealable) m |= Mark.Unhealable;
            if (HasTrumpeterBuff) m |= Mark.Trumpet;
            if (Skill) m |= Mark.Skill;
            if (isDecoy) m |= Mark.Decoy;
            if (holding) m |= Mark.Holding;
            if (RecentlyHit) m |= Mark.Hurt;
            if (roadWork != null && BeingBuilt) m |= Mark.Building;
            if (roadWork != null && HasBuilder) m |= Mark.Builder;
            return m;
        }
    }

    public float WorkAge => workAge;
    private bool mirroredBuilder;

    // 기술을 쓰는 중인가. 받은 쪽에서는 그 동작을 보여 주기만 한다.
    private bool Skill
    {
        get => myAbility is SwordsmanAbility s ? s.isFuryActive : myAbility is CavalryAbility c ? c.isRetreating : myAbility is ShielderAbility g ? g.isStanceOn
             : myAbility is MageAbility m ? m.isCastingLava : myAbility is SpearmanAbility p ? p.isCasting : myAbility is ArcherAbility a && a.isCastingFire;
        set
        {
            if (myAbility is SwordsmanAbility s) s.isFuryActive = value;
            else if (myAbility is CavalryAbility c) c.isRetreating = value;
            else if (myAbility is ShielderAbility g) g.isStanceOn = value;
            else if (myAbility is MageAbility m) m.isCastingLava = value;
            else if (myAbility is SpearmanAbility p) p.isCasting = value;
            else if (myAbility is ArcherAbility a) a.isCastingFire = value;
        }
    }

    // 받은 상태를 그대로 놓는다. 자리와 방향은 NetMirror가 부드럽게 옮긴다.
    public void Mirror(Mark m, float hp, float topHp, float shield, float topShield, float size, int slot, int strikeCount)
    {
        if (!isDead && hp < currentHP - 0.5f)
        {
            Signals.Raise(Signals.Kind.Hit, transform.position);
            if (currentHP - hp >= BIG_HIT) Signals.Raise(Signals.Kind.Smash, transform.position);
            if (FloatingTextManager.I != null) FloatingTextManager.I.ShowText(transform.position, $"-{Mathf.RoundToInt(currentHP - hp)}", CompareTag("Player") ? Color.red : Color.white, 20);
        }
        maxHP = topHp;
        currentHP = hp;
        maxShield = topShield;
        currentShield = shield;
        if (unitRace != UnitRace.Angelic) UpdateShieldVisual(shield > 0f, racialShieldPrefab);
        squadSlot = slot;

        isStealthed = (m & Mark.Stealth) != 0;
        isStunned = (m & Mark.Stunned) != 0;
        isSleeping = (m & Mark.Sleeping) != 0;
        isPetrified = (m & Mark.Petrified) != 0;
        isPoisoned = (m & Mark.Poisoned) != 0;
        isBurning = (m & Mark.Burning) != 0;
        isShocked = (m & Mark.Shocked) != 0;
        isSlowed = (m & Mark.Slowed) != 0;
        isUnhealable = (m & Mark.Unhealable) != 0;
        isDecoy = (m & Mark.Decoy) != 0;
        Skill = (m & Mark.Skill) != 0;
        holding = (m & Mark.Holding) != 0;
        trumpeterBuffTimer = (m & Mark.Trumpet) != 0 ? 1f : 0f;
        if ((m & Mark.Hurt) != 0) lastDamageTime = Time.time;
        else if (RecentlyHit) lastDamageTime = 0f;
        if ((m & Mark.Building) != 0) builtAt = Time.time;
        mirroredBuilder = (m & Mark.Builder) != 0;

        // 거인의 크기는 연구를 확인해 그린다. 상대의 연구는 받지 않으므로 살짝 비켜 준다.
        if (Mathf.Abs(size - 1.5f) < 0.02f && unitType == UnitType.Giant && !Has("GIANT_GROWTH_2")) size = 1.49f;
        if (unitType == UnitType.Giant || unitType == UnitType.Gluttony) transform.localScale = Vector3.one * size;

        if (strikeCount == strikes) return;
        strikes = strikeCount;
        lastAttackTime = Time.time;
        Signals.Source = unitType;
        Signals.Raise(isRangedUnit ? Signals.Kind.Shot : Signals.Kind.Swing, transform.position);
    }

    public void MirrorWork(RoadWorks.Segment seg, float age)
    {
        roadWork = seg;
        workAge = age;
        if (seg != null) seg.work = this;
    }

    // 사라질 때: 쓰러진 것이면 쓰러지는 연출을 하고, 안개 속으로 들어간 것이면 조용히 치운다.
    public void MirrorGone(bool fell)
    {
        if (roadWork != null && roadWork.work == this) roadWork.work = null;
        roadWork = null;
        if (fell)
        {
            if (gameObject.activeInHierarchy) OnDied?.Invoke(this);
            isDead = true; // 꺼지는 순간 쓰러진 그림이 남는다
        }
        if (PoolManager.I != null) PoolManager.I.Return(unitType, gameObject);
        else Destroy(gameObject);
        isDead = true;
    }
}
