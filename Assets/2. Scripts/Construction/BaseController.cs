using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using System; // Action 사용을 위해 추가

public enum BaseTask
{
    Iron, // 0 (Default)
    Oil,  // 1
    Idle  // 2
}

public class BaseController : MonoBehaviour
{
    // 📋 맵에 존재하는 모든 기지를 관리하는 정적 리스트
    public static List<BaseController> activeBases = new List<BaseController>();

    // 📢 [신규] 건설 완료 이벤트 (PlayerProductionManager 등에서 구독)
    public static event Action<BaseController> OnConstructionFinished;

    [Header("기지 종족 설정")]
    public UnitRace buildingRace = UnitRace.Humanic;

    [Header("기지 설정")]
    public float maxHP = 10000f; 
    public float currentHP;

    [Header("UI Info (Mouse Hover)")]
    public string baseName = "Base"; 
    public Sprite icon;              
    
    [Header("명령 상태")]
    public BaseTask currentTask = BaseTask.Iron; 

    [Header("방어 설정")]
    public float detectRange = 15.0f; 

    [Header("건설 설정 (Outpost 전용)")]
    public bool isOutpost = false;      
    public bool isConstructed = true;   
    public float constructionTime = 10f; 
    
    [Header("건설 상태 (Read Only)")]
    public float currentProgress = 0f;  

    [Header("건설 구역 참조")]
    public ConstructionSpot linkedSpot; 

    [Header("소속 노동자")]
    public List<WorkerAbility> assignedWorkers = new List<WorkerAbility>();
    public float resourceScanRange = 10.0f;

    [Header("농성/방어 병력 (Garrison)")]
    public List<UnitController> garrisonedUnits = new List<UnitController>();

    [Header("UI 연결")]
    public Slider hpSlider;
    public Slider constructionSlider; 
    public Image hpFillImage; 
    public Color colorHigh = Color.green;
    public Color colorMedium = Color.yellow;
    public Color colorLow = new Color(1f, 0.5f, 0f); 
    public Color colorCritical = Color.red;

    public Transform hitPoint;

    private bool isDestroyed = false;
    public bool IsDestroyed => isDestroyed;

    private float raceTraitTimer = 0f;
    private const float DEMONIC_REGEN_INTERVAL = 5.0f;
    private const float DEMONIC_REGEN_AMOUNT = 5.0f;

    private float repairShown;
    [System.NonSerialized] public float workerRepairAt = -10f; // 일꾼이 마지막으로 고친 때 (이름표 표시)

    public bool IsBeingRepaired
    {
        get
        {
            // 다른 거점에서 온 일꾼이 고칠 수도 있다.
            foreach (var u in UnitController.activeUnits)
            {
                if (u == null || u.isDead || !u.CompareTag(tag) || !UnitKinds.IsWorker(u.unitType)) continue;
                var w = u.GetComponent<WorkerAbility>();
                if (w != null && w.RepairSite == this) return true;
            }
            return false;
        }
    }

    // 둘레의 그 자원을 모두 캤는가
    public bool Exhausted(ResourceType type) => GetSurroundingResourceAmount(type) <= 0;

    public bool HasIronNear => GetAvailableResource(ResourceType.Iron) != null;
    public bool HasOilNear => GetAvailableResource(ResourceType.Oil) != null;

    void Awake()
    {
        activeBases.Add(this);
        currentHP = isConstructed ? maxHP : 100f; 
    }

    void OnDestroy()
    {
        activeBases.Remove(this);
        if (linkedSpot != null)
        {
            linkedSpot.FreeSpot();
        }
    }

    public static BaseController FindBaseWithResource(ResourceType type, string teamTag)
    {
        foreach (var baseCtrl in activeBases)
        {
            if (baseCtrl == null) continue;
            if (!baseCtrl.isConstructed) continue;
            if (!baseCtrl.CompareTag(teamTag)) continue;

            if (baseCtrl.GetNearestResourceNode(type) != null)
            {
                return baseCtrl;
            }
        }
        return null; 
    }

    public static BaseController FindNearestBaseWithResource(ResourceType type, string teamTag, Vector3 fromPos)
    {
        BaseController bestBase = null;
        float minDst = Mathf.Infinity;

        foreach (var baseCtrl in activeBases)
        {
            if (baseCtrl == null) continue;
            if (!baseCtrl.isConstructed) continue;
            if (!baseCtrl.CompareTag(teamTag)) continue;

            if (baseCtrl.GetNearestResourceNode(type) != null)
            {
                float dst = Vector3.Distance(fromPos, baseCtrl.transform.position);
                if (dst < minDst)
                {
                    minDst = dst;
                    bestBase = baseCtrl;
                }
            }
        }
        return bestBase;
    }

    public ResourceNode GetNearestResourceNode(ResourceType type)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, resourceScanRange);
        float minDst = Mathf.Infinity;
        ResourceNode bestNode = null;

        foreach (var hit in hits)
        {
            ResourceNode node = hit.GetComponent<ResourceNode>();
            if (node != null && node.resourceType == type && node.currentAmount > 0)
            {
                float d = Vector3.Distance(transform.position, node.transform.position);
                if (d < minDst)
                {
                    minDst = d;
                    bestNode = node;
                }
            }
        }
        return bestNode;
    }

    public int GetSurroundingResourceAmount(ResourceType type)
    {
        int totalAmount = 0;
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, resourceScanRange);
        
        foreach (var hit in hits)
        {
            ResourceNode node = hit.GetComponent<ResourceNode>();
            if (node != null && node.resourceType == type)
            {
                totalAmount += node.currentAmount;
            }
        }
        return totalAmount;
    }

    public void Initialize(UnitData data, string teamTag)
    {
        if (data == null) return;

        this.baseName = data.unitName;
        this.maxHP = data.hp;
        armor = data.defense;
        baseShield = data.race == UnitRace.Angelic ? data.shield : 0f;
        if (isConstructed) currentShield = MaxShield;
        this.constructionTime = data.constructionTime; 
        this.buildingRace = data.race;
        this.icon = data.icon; 

        if (data.worldSprite != null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = data.worldSprite;
            }
        }

        this.gameObject.tag = teamTag;

        if (isConstructed)
        {
            currentHP = maxHP; 
            currentProgress = 1f;
            if (hpSlider != null) hpSlider.maxValue = maxHP;
            UpdateUI();
        }
    }

    void Start()
    {
        currentTask = BaseTask.Iron;

        if (string.IsNullOrEmpty(baseName))
        {
            baseName = isOutpost ? "거점" : "본진";
        }

        if (Versus.Puppet) return; // 체력과 공사 상태는 호스트가 보낸 것을 쓴다

        if (isConstructed)
        {
            currentHP = maxHP;
            currentProgress = 1f;
            if (constructionSlider != null) constructionSlider.gameObject.SetActive(false);
        }
        else
        {
            currentHP = maxHP * 0.1f; 
            currentProgress = 0f;
            if (constructionSlider != null) 
            {
                constructionSlider.gameObject.SetActive(true);
                constructionSlider.value = 0f;
            }
        }
        
        if (hpSlider != null) hpSlider.maxValue = maxHP;
        UpdateUI();
    }

    void Update()
    {
        UpdateUI(); // 체력, 최대 체력이 바뀌어도 막대의 길이와 색이 늘 맞게
        if (Versus.Puppet)
        {
            foreach (var u in garrisonedUnits) if (u != null) u.shelterTime += Time.deltaTime; // 상태가 풀리기까지 남은 시간 표시
            return;
        }
        TickShield();
        TickBurn();
        if (!isConstructed) CallBuilder();
        if (isConstructed)
        {
            HandleRaceTraits();
        }

        sallyTimer -= Time.deltaTime;
        if (sallyTimer <= 0f) { sallyTimer = 0.25f; JudgeSally(); }
        if (Sallying && garrisonedUnits.Count > 0)
        {
            bool all = Struck; // 본진이 맞는 중에는 회복하던 병력도 나온다
            if (all) foreach (var u in garrisonedUnits) if (u != null && !UnitKinds.IsWorker(u.unitType)) u.EndRecovery();
            ReleaseWhere(u => !UnitKinds.IsWorker(u.unitType) && (all || !u.recovering));
        }

        if (garrisonedUnits.Count > 0) RecoverGarrison();

        if (garrisonedUnits.Count > 0 && !IsTeamInSiege())
        {
            ReleaseUnheld();
        }
    }

    // 안의 유닛은 체력과 보호막이 초당 5%씩 돌아오고, 3초를 버티면 상태 이상이 모두 풀린다.
    public const float SHELTER_RECOVER = 3f;
    public static int RecoverTeams = 3; // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적
    public int Recoveries { get; private set; } // 모의 시험에서 센다: 상태가 풀리거나 가득 찬 횟수

    private void RecoverGarrison()
    {
        if ((RecoverTeams & (CompareTag("Player") ? 1 : 2)) == 0) return;
        bool any = false;
        foreach (var unit in garrisonedUnits)
        {
            if (unit == null || unit.isDead) continue;
            if (unit.RegenInShelter(Time.deltaTime)) { any = true; Recoveries++; }
            if (unit.shelterTime < SHELTER_RECOVER)
            {
                unit.shelterTime += Time.deltaTime;
                if (unit.shelterTime >= SHELTER_RECOVER && unit.CureAll()) { any = true; Recoveries++; }
            }
            if (unit.recovering && unit.RecoveryDone) unit.EndRecovery();
        }
        if (!any) return;
        // 효과는 병력마다가 아니라 건물마다 한 번
        LineTacticsArt.LTMotion.Recover(transform.position);
        // 상대의 회복 소리는 관전할 때만 낸다.
        if (CompareTag("Player") || Arena.Enabled) Signals.Raise(Signals.Kind.Recover, transform.position);
        else Versus.Cue(tag, Signals.Kind.Recover, transform.position);
    }

    // 상태 이상이 남은 병력 가운데 가장 먼저 풀리기까지 남은 시간. 없으면 0
    public float CureLeft
    {
        get
        {
            float left = 0f;
            foreach (var u in garrisonedUnits)
                if (u != null && u.shelterTime < SHELTER_RECOVER && u.HasAilment &&
                    (left <= 0f || SHELTER_RECOVER - u.shelterTime < left)) left = SHELTER_RECOVER - u.shelterTime;
            return left;
        }
    }

    // 안의 병력이 모두 회복된 정도(0~1). 회복할 병력이 없으면 1
    public float ShelterHealth
    {
        get
        {
            float now = 0f, full = 0f;
            foreach (var u in garrisonedUnits)
                if (u != null && !u.isDead) { now += u.currentHP + Mathf.Min(u.currentShield, u.maxShield); full += u.maxHP + u.maxShield; }
            return full <= 0f ? 1f : Mathf.Clamp01(now / full);
        }
    }

    // 버티기 중이라도 이길 만한 적이 오면 숨지 않고 나가서 싸운다.
    public bool Sallying { get; private set; }
    // 본진이 실제로 맞고 있는가. 그동안은 전력이 밀려도 숨지 않는다(본진을 잃으면 숨어 있어도 진다).
    public bool Struck => !isOutpost && Time.time - struckAt < 3f;
    private float struckAt = -10f;
    private float sallyTimer;
    private const float SALLY_RANGE = 10f, SALLY_CHASE = 13f;

    public void JudgeSally()
    {
        float range = Sallying ? SALLY_CHASE : SALLY_RANGE; // 나간 뒤에는 조금 멀어져도 다시 숨지 않는다
        float theirs = 0f, mine = 0f;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || UnitKinds.IsWorker(u.unitType) ||
                (u.transform.position - transform.position).sqrMagnitude > range * range) continue;
            if (!u.CompareTag(tag)) { if (!u.IsStaticUnit) theirs += u.currentHP * 0.1f + u.attackDamage; }
            else mine += u.IsStaticUnit ? u.attackDamage : u.currentHP * 0.1f + u.attackDamage; // 성채 유닛은 화력만
        }
        foreach (var u in garrisonedUnits)
            if (u != null && !u.isDead && !UnitKinds.IsWorker(u.unitType)) mine += u.currentHP * 0.1f + u.attackDamage;
        // 비슷하거나 앞서면 나가고, 한번 나간 뒤에는 확실히 밀릴 때만 다시 들어간다.
        Sallying = theirs > 0f && (Struck || mine >= theirs * (Sallying ? 0.8f : 1.05f));
    }

    public UnitController NearestInvader(UnitController hunter)
    {
        UnitController best = null;
        float near = SALLY_CHASE * SALLY_CHASE;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.CompareTag(tag) || u.isStealthed || !hunter.CanHit(u) ||
                (u.transform.position - transform.position).sqrMagnitude > SALLY_CHASE * SALLY_CHASE) continue;
            float d = (u.transform.position - hunter.transform.position).sqrMagnitude;
            if (best == null || d < near) { best = u; near = d; }
        }
        return best;
    }

    private float builderTimer;

    // 짓던 일꾼이 죽거나 다른 일을 맡으면 다른 일꾼을 부른다. 그러지 않으면 공사가 영영 멈춘다.
    private void CallBuilder()
    {
        builderTimer += Time.deltaTime;
        if (builderTimer < 3f) return;
        builderTimer = 0f;
        WorkerAbility nearest = null;
        float best = float.MaxValue;
        foreach (var worker in FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None))
        {
            if (!worker.CompareTag(tag) || LaneMap.Team && worker.IsMate != TeamMate.Owns(this)) continue;
            if (worker.currentState == WorkerState.Building)
            {
                if (worker.targetConstructionSite == this) return;
                continue;
            }
            float d = Vector3.Distance(worker.transform.position, transform.position) + (worker.owner.squadSlot >= 0 ? 10000f : 0f);
            if (d < best) { best = d; nearest = worker; }
        }
        if (nearest != null) nearest.SetStateToBuild(this);
    }

    bool IsTeamInSiege()
    {
        if (CompareTag("Enemy") && !Versus.Human("Enemy")) return EnemyBot.enemyState == TacticalState.Siege;
        var command = TacticalCommandManager.Of(tag);
        return command != null && command.currentState == TacticalState.Siege;
    }

    void HandleRaceTraits()
    {
        if (buildingRace == UnitRace.Demonic)
        {
            if (currentHP < maxHP)
            {
                raceTraitTimer += Time.deltaTime;
                if (raceTraitTimer >= DEMONIC_REGEN_INTERVAL)
                {
                    raceTraitTimer = 0f;
                    Repair(DEMONIC_REGEN_AMOUNT);
                }
            }
            else
            {
                raceTraitTimer = 0f;
            }
        }
    }

    public void GarrisonUnit(UnitController unit)
    {
        if (!garrisonedUnits.Contains(unit))
        {
            garrisonedUnits.Add(unit);
            unit.MarkShelter();
            unit.shelterTime = 0f;
            unit.sheltered = true;
            unit.gameObject.SetActive(false);
        }
    }

    // 버티기가 풀린 갈래의 병력만 내보낸다.
    private void ReleaseUnheld()
    {
        for (int i = garrisonedUnits.Count - 1; i >= 0; i--)
        {
            UnitController unit = garrisonedUnits[i];
            if (unit != null && UnitKinds.IsWorker(unit.unitType)) continue; // 일꾼은 WorkerShelter가 내보낸다
            bool stays = unit != null && (LaneHold.IsHeld(this) || unit.recovering);
            if (unit != null && unit.HeldByOrder) stays = true;
            if (stays) continue;
            garrisonedUnits.RemoveAt(i);
            if (unit != null) Release(unit);
        }
    }

    private void Release(UnitController unit)
    {
        unit.holdBase = null;
        unit.holding = false;
        unit.gameObject.SetActive(true);
        unit.MarkSortie();
        unit.transform.position = transform.position + (Vector3)UnityEngine.Random.insideUnitCircle * 3.0f;
        unit.RecalculateStats(); // 농성 중에 끝난 업그레이드 반영
    }

    public void ReleaseWhere(System.Predicate<UnitController> leaves)
    {
        for (int i = garrisonedUnits.Count - 1; i >= 0; i--)
        {
            UnitController unit = garrisonedUnits[i];
            if (unit == null || !leaves(unit)) continue;
            garrisonedUnits.RemoveAt(i);
            Release(unit);
        }
    }

    public void ReleaseAllGarrisoned()
    {
        for (int i = garrisonedUnits.Count - 1; i >= 0; i--)
        {
            UnitController unit = garrisonedUnits[i];
            if (unit != null) Release(unit);
        }
        garrisonedUnits.Clear();
    }

    public void Construct(float workAmount)
    {
        if (isConstructed) return;

        float progressIncrease = workAmount / constructionTime * (Practice.Active ? GameRules.LESSON_BUILD_SPEED : 1f);
        if (UnitController.Researched("FIELD_WORKS", tag)) progressIncrease *= 2f;
        currentProgress += progressIncrease;

        float hpIncrease = maxHP * progressIncrease;
        currentHP += hpIncrease;
        if (currentHP > maxHP) currentHP = maxHP;

        if (currentProgress >= 1.0f)
        {
            currentProgress = 1.0f;
            isConstructed = true;
            OnConstructionComplete();
        }

        UpdateUI();
    }

    void OnConstructionComplete()
    {
        Versus.Cue(tag, Signals.Kind.Build, transform.position);
        if (constructionSlider != null) constructionSlider.gameObject.SetActive(false);
        if (currentTask == BaseTask.Idle) currentTask = BaseTask.Iron;

        Debug.Log($"{gameObject.name} 건설 완료! 현재 명령: {currentTask}");

        if (FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(transform.position, "건설 완료!", Color.cyan, 30);

        // 🌟 [핵심] 건설 완료 이벤트 발생 (PlayerProductionManager가 듣고 있음)
        OnConstructionFinished?.Invoke(this);
    }

    private float crackedUntil;
    public bool Cracked => Time.time < crackedUntil || Challenge.Sealed(this); // 성벽 균열: 수리와 회복이 안 된다
    public void Crack(float seconds) => crackedUntil = Time.time + seconds;

    public void Repair(float amount)
    {
        if (currentHP >= maxHP || Cracked) return;

        currentHP += amount;
        if (currentHP > maxHP) currentHP = maxHP;

        UpdateUI();

        // 조금씩 고치는 동안 글자가 쏟아지지 않게 모아서 띄운다.
        repairShown += amount;
        if (FloatingTextManager.I != null && (amount >= 1f && amount <= DEMONIC_REGEN_AMOUNT ? repairShown >= 25f : repairShown >= 250f || currentHP >= maxHP))
        {
            FloatingTextManager.I.ShowText(transform.position, $"+{Mathf.RoundToInt(repairShown)}", Color.green, 25);
            repairShown = 0f;
        }
    }

    // 엔젤릭 건물 보호막: 유닛과 같은 규칙으로 다시 찬다(UnitController.RegenShield). 수리로는 차지 않는다.
    private float baseShield;
    [System.NonSerialized] public float currentShield;
    private float shieldHit = -100f;
    private bool shieldRaised, foundationRaised;

    public float MaxShield
    {
        get
        {
            int level = UnitController.Researched("ANGEL_SHIELD_3", tag) ? 3 : UnitController.Researched("ANGEL_SHIELD_2", tag) ? 2 :
                        UnitController.Researched("ANGEL_SHIELD_1", tag) ? 1 : 0;
            return baseShield * (1f + 0.2f * level);
        }
    }

    private void TickShield()
    {
        if (baseShield <= 0f) return;
        if (!isConstructed)
        {
            // 빛의 토대: 짓는 중에도 보호막 절반
            if (!foundationRaised && UnitController.Researched("LIGHT_FOUNDATION", tag)) { foundationRaised = true; currentShield = 1000f; }
            return;
        }
        if (!shieldRaised) { shieldRaised = true; currentShield = MaxShield; return; }
        float wait = UnitController.Researched("SHIELD_CYCLE", tag) ? 3f : 5f;
        if (Time.time - shieldHit < wait || Challenge.Sealed(this)) return;
        // 성역: 건물은 거점 자신이 6칸 안이라 늘 2배다.
        float rate = UnitController.SHIELD_REGEN_RATE * (UnitController.Researched("SANCTUARY", tag) ? 2f : 1f);
        currentShield = Mathf.Min(MaxShield, currentShield + rate * Time.deltaTime);
    }

    private float Cover(float damage)
    {
        shieldHit = Time.time;
        float absorbed = Mathf.Min(currentShield, damage);
        currentShield -= absorbed;
        return damage - absorbed;
    }

    private float armor; // 자료의 방어력. 유닛과 같은 식으로 피해를 줄인다.
    public float Armor => armor + (isOutpost && UnitController.Researched("FIELD_WORKS", tag) ? FIELD_WORKS_ARMOR : 0f);
    private const float FIELD_WORKS_ARMOR = 20f;

    public void TakeDamage(float damage)
    {
        if (isDestroyed) return;


        // 20분이 지나면 본진과 거점이 점점 약해져 긴 경기가 끝나게 된다.
        if (SpawnManager.I != null) damage *= GameRules.CastleDamageMultiplier(SpawnManager.I.MatchSeconds, isOutpost);
        damage *= 50f / (50f + Armor);
        Hurt(damage);
    }

    // 화상: 본진과 거점은 기계라 초당 15를 3초 받는다. 다시 붙으면 남은 시간만 새로 채우고 겹치지 않는다. 방어력은 무시하고 보호막이 먼저 막는다.
    private int burnTicks;
    private float burnClock;
    public bool IsBurning => burnTicks > 0;

    public void ApplyBurn()
    {
        if (isDestroyed) return;
        if (burnTicks <= 0) burnClock = 0f;
        burnTicks = Mathf.RoundToInt(UnitController.BURN_DURATION);
        if (FloatingTextManager.I != null) FloatingTextManager.I.ShowText(transform.position, "Burn", new Color(1f, 0.5f, 0f), 20);
    }

    private void TickBurn()
    {
        if (burnTicks <= 0 || isDestroyed) return;
        burnClock += Time.deltaTime;
        if (burnClock < 1f) return;
        burnClock -= 1f;
        burnTicks--;
        float damage = UnitController.BURN_DAMAGE_PER_SEC * UnitKinds.MACHINE_BURN;
        if (SpawnManager.I != null) damage *= GameRules.CastleDamageMultiplier(SpawnManager.I.MatchSeconds, isOutpost);
        Hurt(damage);
    }

    // 방어력까지 따진 뒤의 피해를 실제로 입힌다.
    private void Hurt(float damage)
    {
        if (Lab.Active) Lab.Hit(this, Mathf.Min(damage, currentHP + currentShield));
        damage = Cover(damage);
        if (damage > 0f) struckAt = Time.time;
        MatchStats.Damage(tag, Mathf.Min(damage, currentHP));
        currentHP -= damage;
        ShowDamageText(damage);
        UpdateUI();

        // 뼈의 성벽: 왕성 체력이 처음 절반 아래로 떨어지면 해골병이 일어난다(움막은 파괴될 때).
        if (!isOutpost && !boneRaised && currentHP > 0 && currentHP <= maxHP * 0.5f
            && buildingRace == UnitRace.Demonic && UnitController.Researched("BONE_WALL", tag))
        {
            boneRaised = true;
            RaiseBoneWall();
        }

        if (currentHP <= 0)
        {
            DestroyBase();
        }
    }

    private bool boneRaised;

    private void RaiseBoneWall()
    {
        for (int i = 0; i < 6; i++)
            UnitController.RaiseSkeleton(transform.position + (Vector3)UnityEngine.Random.insideUnitCircle * 2f, tag);
    }

    void DestroyBase()
    {
        isDestroyed = true;
        Signals.Mine = CompareTag("Player");
        Signals.Raise(Signals.Kind.BaseDown, transform.position);

        for (int i = assignedWorkers.Count - 1; i >= 0; i--)
        {
            if (assignedWorkers[i] != null)
            {
                assignedWorkers[i].assignedBase = null;
                assignedWorkers[i].SetStateToIdle();
            }
        }
        assignedWorkers.Clear();

        if (Protect.Active) Protect.Bury(this); // 건물이 부서지면 안의 병력도 잃는다
        ReleaseAllGarrisoned(); 

        // 이 거점의 성채 유닛은 거점과 함께 무너진다(무적이라 다른 방법으로는 사라지지 않는다).
        foreach (var u in UnitController.activeUnits.ToArray())
            if (u != null && u.IsStaticUnit && u.castleHome == this) u.Collapse();

        // 왕성이 무너지면 그대로 패배이므로 여기서는 움막만 해골병을 남긴다.
        if (isOutpost && buildingRace == UnitRace.Demonic && UnitController.Researched("BONE_WALL", tag))
            RaiseBoneWall();

        Debug.Log($"{gameObject.name} 파괴됨!");
        if (isOutpost) MatchStats.OutpostLost(tag, transform.position);

        // 본진이 파괴되면 게임 종료 (확장 기지는 해당 없음)
        // 팀전은 두 자리가 모두 탈락해야 진다(TeamOut이 판정한다).
        bool standing = LaneMap.Team && activeBases.Exists(b => b != null && b != this && !b.isDestroyed && b.CompareTag(tag) && !TeamMate.Owns(b));
        if (standing && !isOutpost && CompareTag("Player") && !TeamMate.Owns(this) && UIManager.I != null)
            UIManager.I.ShowToast("본진이 무너졌습니다. 건설 버튼으로 다시 지을 수 있습니다");
        if (LaneMap.Team) TeamOut.Fallen(tag);
        else if (!isOutpost && GameManager.I != null)
        {
            GameManager.I.OnGameEnd(CompareTag("Enemy"));
        }

        Destroy(gameObject);
    }

    // ───────── 상대 PC와 관전 화면: 호스트가 보낸 상태를 그대로 보여 준다 ─────────
    public void Mirror(bool constructed, bool seen, float hp, float shield, float progress, BaseTask task, bool mended, bool sally)
    {
        isConstructed = constructed;
        if (constructionSlider != null) constructionSlider.gameObject.SetActive(!constructed);
        Sallying = sally;
        if (!seen) return; // 안개에 가린 거점은 마지막으로 본 체력을 남긴다
        if (mirrored && hp < currentHP - 0.5f) ShowDamageText(currentHP - hp);
        mirrored = true;
        currentHP = hp;
        currentShield = shield;
        currentProgress = progress;
        currentTask = task;
        if (mended) workerRepairAt = Time.time;
        UpdateUI();
    }

    private bool mirrored;

    public void MirrorLeave(UnitController unit)
    {
        garrisonedUnits.Remove(unit);
        if (unit == null || unit.isDead) return;
        unit.holdBase = null;
        unit.holding = false;
        unit.gameObject.SetActive(true);
        unit.MarkSortie();
    }

    public void MirrorRaze()
    {
        if (isDestroyed) return;
        isDestroyed = true;
        currentHP = 0f;
        Signals.Mine = CompareTag("Player");
        Signals.Raise(Signals.Kind.BaseDown, transform.position);
        foreach (var worker in assignedWorkers) if (worker != null && worker.assignedBase == this) worker.assignedBase = null;
        assignedWorkers.Clear();
        activeBases.Remove(this);
        if (linkedSpot != null) linkedSpot.FreeSpot();
        linkedSpot = null; // 같은 자리에 곧바로 다시 지을 수 있다
        Destroy(gameObject);
    }

    void UpdateUI()
    {
        if (hpSlider != null)
        {
            hpSlider.maxValue = maxHP; 
            hpSlider.value = currentHP;
        }

        if (constructionSlider != null && !isConstructed)
        {
            constructionSlider.value = currentProgress;
        }
        UpdateHealthColor();
    }

    void UpdateHealthColor()
    {
        if (hpFillImage == null) return;
        float ratio = currentHP / maxHP;

        if (ratio > 0.75f) hpFillImage.color = colorHigh;
        else if (ratio > 0.5f) hpFillImage.color = colorMedium;
        else if (ratio > 0.25f) hpFillImage.color = colorLow;
        else hpFillImage.color = colorCritical;
    }

    void ShowDamageText(float damage)
    {
        if (FloatingTextManager.I == null) return;
        Vector3 spawnPos = hitPoint != null ? hitPoint.position : transform.position + Vector3.up * 1.5f;
        FloatingTextManager.I.ShowText(spawnPos, $"-{Mathf.RoundToInt(damage)}", Color.red, 20);
    }

    public ResourceNode GetAvailableResource(ResourceType type)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, resourceScanRange);
        float minDst = Mathf.Infinity;
        ResourceNode bestNode = null;

        foreach (var hit in hits)
        {
            ResourceNode node = hit.GetComponent<ResourceNode>();
            if (node != null && node.resourceType == type && node.currentAmount > 0)
            {
                float d = Vector3.Distance(transform.position, node.transform.position);
                if (d < minDst)
                {
                    minDst = d;
                    bestNode = node;
                }
            }
        }
        return bestNode;
    }

    // 🌟 [신규 추가] 특정 위치(targetPos)에서 가장 가까운 건설 완료된 아군 기지를 찾는 함수
    public static BaseController FindNearestConstructedBase(Vector3 targetPos, string teamTag)
    {
        BaseController bestBase = null;
        float minDst = Mathf.Infinity;

        foreach (var baseCtrl in activeBases)
        {
            if (baseCtrl == null) continue;
            if (!baseCtrl.isConstructed) continue; // 건설 중인 기지는 제외
            if (!baseCtrl.CompareTag(teamTag)) continue;

            float dst = Vector3.Distance(targetPos, baseCtrl.transform.position);
            if (dst < minDst)
            {
                minDst = dst;
                bestBase = baseCtrl;
            }
        }
        return bestBase;
    }

    private void OnMouseEnter()
    {
        // 적 거점의 체력, 주둔, 일꾼 수는 지금 보고 있을 때만 알려 준다.
        if (FogView.Active && (!FogOfWar.Knows(0, this) || (CompareTag("Enemy") && !FogOfWar.Sees(0, transform.position)))) return;
        if (UnitInfoPanel.I != null && icon != null)
        {
            UnitInfoPanel.I.ShowBaseInfo(this);
        }
    }

    private void OnMouseExit()
    {
        if (UnitInfoPanel.I != null)
        {
            UnitInfoPanel.I.HideInfo();
        }
    }
}