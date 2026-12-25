using UnityEngine;

// 교전 방식. 집중: 같은 분대가 한 대상을 함께 친다. 분산: 가까운 적을 나눠 치고 서로 떨어진다.
// 자동: 가장 가까운 적을 치고, 넓게 터지는 공격을 하는 적이 가까우면 흩어진다. 봇은 늘 자동이다.
public enum Stance { Auto, Focus, Spread }

public partial class UnitController
{
    public static Stance PlayerStance = Stance.Auto, RivalStance = Stance.Auto; // RivalStance는 멀티 대전의 상대 편
    public static string StanceName(Stance s) => s == Stance.Focus ? "집중" : s == Stance.Spread ? "분산" : "자동";

    private const float SPLASH_SIGHT = 9f, ELBOW = 1.1f, SPREAD_SPEED = 1.4f, LOOK_EVERY = 0.25f;
    private static readonly UnitController[] focused = new UnitController[MARCHES]; // 분대별로 함께 치는 대상
    private float nextLook;
    private bool splashNear;
    private Vector3 elbow; // 서로 벌어지는 방향

    private Stance MyStance => mate ? MySeat?.stance ?? Stance.Auto :
        CompareTag("Player") ? PlayerBot.AutoPlaying ? Stance.Auto : PlayerStance : Versus.RivalHuman ? RivalStance : Stance.Auto;
    private bool Spreading => MyStance == Stance.Spread || MyStance == Stance.Auto && splashNear;

    private int FocusKey()
    {
        int key = MarchKey();
        return key >= 0 ? key : CompareTag("Player") ? 10 : 11;
    }

    private static bool Splashes(UnitType t) =>
        t == UnitType.Mage || t == UnitType.Balloon || t == UnitType.Bomber || t == UnitType.Giant || t == UnitType.Luminar;

    // 사거리 안에 우리 분대가 이미 치는 대상이 있으면 그 대상부터
    private bool IsFocus(UnitController target) => MyStance != Stance.Spread && target == focused[FocusKey()];

    private void Aim(GameObject target)
    {
        var unit = target.GetComponent<UnitController>();
        if (unit == null || UnitKinds.IsWork(unit.unitType) || MyStance == Stance.Spread) return;
        int key = FocusKey();
        var now = focused[key];
        float reach = attackRange + 0.6f;
        // 지금 대상이 없어졌거나 내 손이 닿지 않는 곳으로 갔으면 새로 정한다.
        if (now == null || now.isDead || !now.gameObject.activeInHierarchy || now.CompareTag(tag) ||
            (now.transform.position - transform.position).sqrMagnitude > reach * reach * 4f) focused[key] = unit;
    }

    // 싸우는 동안 겹쳐 서지 않고 벌어진다.
    private void KeepApart()
    {
        if (IsStaticUnit || UnitKinds.IsWorker(unitType) || UnitKinds.IsDrone(unitType) || isManualMove || isForcedMoving) return;
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + LOOK_EVERY;
            splashNear = false;
            bool foe = false;
            Vector3 away = Vector3.zero;
            foreach (var u in activeUnits)
            {
                if (u == null || u == this || u.isDead) continue;
                Vector3 gap = transform.position - u.transform.position;
                float d = gap.x * gap.x + gap.y * gap.y;
                if (u.CompareTag(tag))
                {
                    if (d < ELBOW * ELBOW && u.isFlyingUnit == isFlyingUnit && !u.IsStaticUnit)
                        away += d > 0.0001f ? new Vector3(gap.x, gap.y, 0f).normalized : new Vector3(Mathf.Cos(joinOrder * 2.4f), Mathf.Sin(joinOrder * 2.4f), 0f);
                }
                else if (d < SPLASH_SIGHT * SPLASH_SIGHT)
                {
                    foe = true;
                    if (Splashes(u.unitType)) splashNear = true;
                }
            }
            elbow = foe && Spreading && away.sqrMagnitude > 0.01f ? away.normalized : Vector3.zero;
        }
        if (elbow != Vector3.zero && !IsMarching) transform.position += elbow * SPREAD_SPEED * Time.deltaTime;
    }
    [System.NonSerialized] public float shelterTime; // 거점 안에서 지낸 시간

    // 거점 안에서는 체력과 보호막이 초당 최대치의 이 비율만큼 돌아온다.
    public const float SHELTER_REGEN = 0.05f;

    public bool HasAilment => isBurning || isPoisoned || isShocked || isSlowed || isStunned || isSleeping || isPetrified || isUnhealable;
    public bool Recovered => currentHP >= maxHP && currentShield >= maxShield;

    // 체력과 보호막을 dt만큼 서서히 채운다. 이번에 가득 찼으면 true. 회복 불가 상태에서는 풀릴 때까지 차지 않는다.
    public bool RegenInShelter(float dt)
    {
        if (isDead || isUnhealable || Recovered) return false;
        currentHP = Mathf.Min(maxHP, currentHP + maxHP * SHELTER_REGEN * dt);
        if (currentShield < maxShield)
        {
            currentShield = Mathf.Min(maxShield, currentShield + maxShield * SHELTER_REGEN * dt);
            UpdateShieldVisual(currentShield > 0f);
        }
        if (hpSlider != null) hpSlider.value = currentHP;
        UpdateHealthColor();
        return Recovered;
    }

    // 모든 상태 이상을 푼다. 풀 것이 있었으면 true.
    public bool CureAll()
    {
        if (isDead || !HasAilment) return false;
        isUnhealable = false; unhealableTimer = 0f;
        isBurning = false; burnTimer = 0f; burnTickTimer = 0f; currentBurnDps = 0f;
        isPoisoned = false; poisonTickTimer = 0f;
        isShocked = false; shockTimer = 0f; shockTickTimer = 0f;
        isSlowed = false; slowTimer = 0f; currentSlowIntensity = 0f;
        isStunned = false; stunTimer = 0f;
        isSleeping = false; // 안에서 깨는 것은 악몽을 옮기지 않는다
        if (isPetrified) Unpetrify(); // 숨는 순간 코루틴이 멈추므로 직접 되돌린다
        return true;
    }

    private void Unpetrify()
    {
        isPetrified = false;
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.color = defaultColor;
        var anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.speed = 1f;
        var body = GetComponent<Rigidbody2D>();
        if (body != null) body.bodyType = defaultBodyType;
    }
}
