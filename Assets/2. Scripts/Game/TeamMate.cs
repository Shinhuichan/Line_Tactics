using System.Collections.Generic;
using UnityEngine;

// 2대2의 팀원 BOT. 편마다 본진이 아닌 갈래의 왕성을 맡아 자원, 생산 대기열, 인구를 따로 쓴다.
// 본진 갈래의 왕성은 내 편은 플레이어, 적은 기존 BOT이 맡는다. 위·아래는 판마다 무작위다. 업그레이드는 편이 함께 쓴다.
public class TeamMate : MonoBehaviour
{
    private int Lane => LaneMap.MateLane(team);
    private const int WORKERS_PER_OUTPOST = 6;

    private static readonly Dictionary<string, TeamMate> mates = new Dictionary<string, TeamMate>();

    public string team;
    public int iron, oil;
    private int maxIron, maxOil, regen, grown;
    private UnitRace race;
    private StrategyBook.Plan plan;
    private float regenEvery = 1f, regenTimer, think, left;
    private bool ready, attacking;
    private UnitData making;
    private Vector3 goal;

    public static TeamMate Of(string tag) => LaneMap.Team && mates.TryGetValue(tag, out var mate) && mate != null ? mate : null;
    // 팀원의 갈래에 있는가. 편을 주지 않으면 태그로 본다(태그 없는 거점 자리는 내 편 기준).
    // 한 자리가 탈락하면 편의 모든 갈래가 남은 쪽의 것이 된다.
    public static bool Owns(Component b, string side = null)
    {
        if (!LaneMap.Team || b == null) return false;
        side = side ?? (b.CompareTag("Enemy") ? "Enemy" : "Player");
        if (TeamOut.Mate(side)) return false;
        return TeamOut.Main(side) || LaneMap.LaneOf(b.transform.position.x) == LaneMap.MateLane(side);
    }
    public Vector3 Goal => goal;
    public bool Attacking => attacking;
    // 상대 PC와 준비 전에는 편의 종족으로 본다.
    public UnitRace Race => ready || GameManager.I == null ? race : team == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;
    public string PlanName => plan != null ? plan.name : "";
    // 관전 정보판이 읽는 값
    public int Used { get; private set; }
    public int Cap { get; private set; }
    public int MinedIron { get; private set; }
    public int MinedOil { get; private set; }
    public int WantedWorkers { get; private set; }
    public UnitData Making => making;
    public float Left => left;

    // 2대2에서 그 편 두 자리의 전략 이름(1번은 본진, 2번은 팀원). 탈락한 자리는 '탈락'.
    public static string PlanOf(string tag, bool mateSeat, string main) =>
        (mateSeat ? TeamOut.Mate(tag) : TeamOut.Main(tag)) ? "탈락" : mateSeat ? Of(tag)?.PlanName ?? "" : main;

    private int Side => team == "Player" ? 0 : 1;
    private int Seat => Seats.MateOf(team);
    // 온라인에서는 방장이 대기실에서 그 자리에 정한 것을 쓴다.
    private Difficulty.Level Level => Versus.Hosting ? NetBots.Level[Seat] : Arena.MateLevels[Side];
    private StrategyBook.Phase Phase => plan.phases[StrategyBook.PhaseAt(SpawnManager.I.MatchSeconds)];

    public static void Create()
    {
        mates.Clear();
        TeamOut.Begin();
        foreach (var tag in new[] { "Player", "Enemy" })
        {
            var mate = new GameObject("[TeamMate " + tag + "]").AddComponent<TeamMate>();
            mate.team = tag;
            mates[tag] = mate;
        }
    }

    private float Forward => team == "Player" ? 1f : -1f;
    private Transform Castle => LaneMap.CastleOf(team, Lane);

    private void Setup()
    {
        ready = true;
        // 온라인: 사람이 맡은 자리는 편의 종족, BOT 자리는 방장이 고른 종족(고르지 않았으면 편의 종족).
        bool person = Versus.Hosting && Seats.Human[Seat];
        int chosenRace = !Versus.Hosting ? Arena.MateRace[Side] : person ? -1 : NetBots.Race[Seat];
        race = chosenRace >= 0 ? (UnitRace)chosenRace : !Versus.Hosting ? (UnitRace)Random.Range(0, 3)
             : team == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;
        int chosenPlan = !Versus.Hosting ? Arena.MatePlan[Side] : person ? -1 : NetBots.Plan[Seat];
        var plans = StrategyBook.Of(race);
        var pool = StrategyBook.Pool(race, Level);
        plan = plans[chosenPlan >= 0 ? chosenPlan % plans.Length : pool[Random.Range(0, pool.Length)]];
        // 팀원의 왕성은 팀원 종족의 것이다.
        if (Castle != null && ConstructionManager.I != null) ConstructionManager.I.ApplyBaseData(Castle.GetComponent<BaseController>(), race, team);
        var mine = ResourceManager.I;
        var foe = EnemyResourceManager.I;
        bool player = team == "Player";
        maxIron = player ? mine.maxIron : foe.maxIron;
        maxOil = player ? mine.maxOil : foe.maxOil;
        iron = player ? mine.currentIron : foe.currentIron;
        oil = player ? mine.currentOil : foe.currentOil;
        regen = player ? mine.ironRegenAmount : foe.ironRegenAmount;
        regenEvery = player ? mine.ironRegenInterval : foe.regenInterval;
        goal = Castle != null ? Castle.position : Vector3.zero;
        // 시작할 때 이미 팀원 왕성 곁에 있는 유닛은 팀원의 것이다.
        foreach (var u in UnitController.activeUnits)
            if (u != null && u.CompareTag(team) && LaneMap.LaneOf(u.transform.position.x) == Lane) { u.mate = true; u.botLane = Lane; }
    }

    public void Deposit(int gainedIron, int gainedOil)
    {
        MinedIron += gainedIron;
        MinedOil += gainedOil;
        iron = Mathf.Min(maxIron, iron + gainedIron);
        oil = Mathf.Min(maxOil, oil + gainedOil);
    }

    private void Update()
    {
        var game = GameManager.I;
        // 상대 PC: 계산은 방장이 한다. 건설 버튼의 글자(본진 재건)만 맞춘다.
        if (Versus.Puppet)
        {
            if (team != "Player" || Versus.Watching || ConstructionManager.I == null || (think -= Time.unscaledDeltaTime) > 0f) return;
            think = 1f;
            ConstructionManager.I.UpdateBuildButtonUI();
            return;
        }
        if (game == null || !game.isGameStarted || game.IsGameOver || ResourceManager.I == null || EnemyResourceManager.I == null) return;
        if (!ready) Setup();
        regenTimer += Time.deltaTime;
        if (regenTimer >= regenEvery) { regenTimer = 0f; MatchStats.Gather(team, regen, 0); Deposit(regen, 0); }
        if (TeamOut.Mate(team))
        {
            making = null;
            Seats.Mate(team)?.orders.Clear();
            if ((think -= Time.deltaTime) <= 0f) { think = 1f; Commander(); }
            return;
        }
        if (Seats.Mate(team) != null) { Drive(); return; }
        if (making != null && (left -= Time.deltaTime) <= 0f) Spawn();
        think -= Time.deltaTime;
        if (think > 0f) return;
        think = Difficulty.Level.Easy == Level ? 2f : Level == Difficulty.Level.Hard ? 0.5f : 1f;
        Rebuild();
        Economy();
        Command();
    }

    // 사람이 맡은 동안: 대표와 같은 방식으로 예약을 만들고 분대를 챙긴다. 짓고 싸우는 것은 그 사람이 정한다.
    private void Drive()
    {
        if (making != null) { iron += making.ironCost; oil += making.oilCost; making = null; } // BOT이 만들던 것은 값을 돌려받는다
        Seats.Run(Seats.MateOf(team), () =>
        {
            SpawnManager.I.ProduceSeat(team);
            ArmySquads.Tick(team);
            ArmySquads.ClearEmpty(team);
        });
        // 대표가 BOT이면 그 본진의 재건은 그대로 챙긴다.
        if ((think -= Time.deltaTime) > 0f) return;
        think = 1f;
        Commander();
    }

    // 무너진 왕성을 다시 짓는다. 적 편은 기존 BOT의 본진도 여기서 챙긴다. 플레이어의 건설 버튼 글자도 맞춘다.
    private void Rebuild()
    {
        var build = ConstructionManager.I;
        if (build == null) return;
        Commander();
        if (Castle != null || build.CastleSite(team, Lane) != null) return;
        var cost = build.GetOutpostData(Race);
        if (cost == null || iron < cost.ironCost || oil < cost.oilCost || !build.BuildCastle(team, Lane, race)) return;
        iron -= cost.ironCost;
        oil -= cost.oilCost;
    }

    // 본진 쪽에서 챙길 것: BOT이 맡은 본진의 재건과 플레이어의 건설 단추 글자.
    private void Commander()
    {
        var build = ConstructionManager.I;
        if (build == null) return;
        if (team == "Enemy" && !Versus.Human(team) || PlayerBot.AutoPlaying) build.RebuildBotCastle(team); // 사람이 맡은 편은 직접 다시 짓는다
        if (team == "Player") build.UpdateBuildButtonUI();
    }

    private void Spawn()
    {
        var castle = Castle;
        var data = making;
        if (castle == null || PoolManager.I == null) return;
        making = null;
        var made = PoolManager.I.Get(data.type);
        if (made == null) return;
        made.transform.position = castle.position;
        made.transform.rotation = team == "Player" ? Quaternion.identity : Quaternion.Euler(0, 0, 180);
        var unit = made.GetComponent<UnitController>();
        if (unit == null) return;
        unit.Initialize(data, team);
        unit.mate = true;
        unit.botLane = Lane;
    }

    private void Economy()
    {
        int workers = 0, army = 0, used = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || !u.mate || !u.CompareTag(team)) continue;
            used += GameRules.Population(u.unitType);
            if (!UnitKinds.IsWorker(u.unitType)) { army++; continue; }
            workers++;
            var worker = u.GetComponent<WorkerAbility>();
            if (worker == null || worker.currentState != WorkerState.Idle) continue;
            var type = workers % 4 == 0 ? ResourceType.Oil : ResourceType.Iron;
            var home = BaseController.FindNearestBaseWithResource(type, team, u.transform.position);
            if (home == null) continue;
            if (home != worker.assignedBase) worker.TransferBase(home);
            worker.SetStateToMine(type);
        }

        int outposts = 0;
        bool building = false;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team)) continue;
            // 버티기나 피난으로 거점 안에 있는 팀원 유닛도 인구를 차지한다.
            foreach (var u in b.garrisonedUnits)
                if (u != null && !u.isDead && u.mate) used += GameRules.Population(u.unitType);
            if (!b.isOutpost || !Owns(b)) continue;
            outposts++;
            if (!b.isConstructed) building = true;
        }
        if (making != null) used += GameRules.Population(making.type);
        int cap = Mathf.Min(GameRules.BASE_POPULATION + outposts * GameRules.OUTPOST_POPULATION, GameRules.MAX_POPULATION);

        Used = used;
        Cap = cap;
        WantedWorkers = plan.workers + outposts * WORKERS_PER_OUTPOST;
        int limit = Level == Difficulty.Level.Easy ? 1 : 6;
        if (!building && outposts < limit && workers >= 10 && ConstructionManager.I != null) Expand();
        if (Level != Difficulty.Level.Easy) Research();
        if (making != null || Castle == null) return;

        var units = SpawnManager.I.UnitsOf(Race);
        UnitData next = null;
        if (workers < plan.workers + outposts * WORKERS_PER_OUTPOST) next = units.Find(d => d != null && UnitKinds.IsWorker(d.type));
        if (next == null)
        {
            if (Level == Difficulty.Level.Easy && army >= Difficulty.EASY_ARMY_POPULATION / 2) return;
            // 전략의 조합에서 비율에 비해 가장 모자란 종류를 뽑는다.
            float least = float.MaxValue;
            foreach (var part in StrategyBook.Parse(Phase.mix))
            {
                var data = units.Find(d => d != null && d.type == part.Key);
                if (data == null || UnitKinds.IsCastle(data.type) || data.ironCost > maxIron || data.oilCost > oil) continue;
                float share = Count(data.type) / (float)part.Value;
                if (share < least) { least = share; next = data; }
            }
            if (next == null) // 조합의 유닛을 살 수 없으면(기름 부족 등) 살 수 있는 병력이라도 뽑는다.
                next = units.Find(d => d != null && !UnitKinds.IsWorker(d.type) && !UnitKinds.IsCastle(d.type) && !UnitKinds.IsDrone(d.type) &&
                                       d.ironCost <= maxIron && d.oilCost <= oil);
            if (next == null) return;
        }
        if (used + GameRules.Population(next.type) > cap || iron < next.ironCost || oil < next.oilCost) return;
        iron -= next.ironCost;
        oil -= next.oilCost;
        making = next;
        left = GameRules.BuildSeconds(next.type);
    }

    private int Count(UnitType type)
    {
        int count = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.mate && u.unitType == type && u.CompareTag(team)) count++;
        return count;
    }

    // 본진과 종족이 다르면 편 공용 연구에 내 종족 것이 없으므로 내 돈으로 연구한다.
    private void Research()
    {
        if (UpgradeManager.I == null || !TeamOut.Main(team) && race == (team == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace)) return;
        foreach (var name in Phase.upgrades.Split(','))
        {
            var upgrade = StrategyBook.Upgrade(name);
            if (upgrade == null || iron < upgrade.ironCost + 100 || oil < upgrade.oilCost) continue;
            if (!UpgradeManager.I.StartPaid(upgrade, team)) continue;
            iron -= upgrade.ironCost;
            oil -= upgrade.oilCost;
            return;
        }
    }

    // 자기 갈래의 빈 거점 자리를 왕성에서 가까운 순서로, 가운데까지 넓힌다.
    private void Expand()
    {
        var data = ConstructionManager.I.GetOutpostData(Race);
        var home = LaneMap.HomeOf(team, Lane);
        if (data == null || Castle == null || iron < data.ironCost + 150 || oil < data.oilCost) return;
        ConstructionSpot best = null;
        foreach (var spot in ConstructionManager.I.constructionSpots)
        {
            if (spot == null || spot.isOccupied || !spot.Allows(team)) continue;
            Vector3 p = spot.transform.position;
            if (!TeamOut.Main(team) && LaneMap.LaneOf(p.x) != Lane || p.y * Forward > 1f || Threat(p, 12f)) continue;
            if (best == null || Vector3.Distance(p, home) < Vector3.Distance(best.transform.position, home)) best = spot;
        }
        if (best == null || !ConstructionManager.I.BuildFor(best, team, data)) return;
        iron -= data.ironCost;
        oil -= data.oilCost;
    }

    private bool Threat(Vector3 at, float range)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isDecoy && !u.CompareTag(team) && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType) &&
                (u.transform.position - at).sqrMagnitude <= range * range) return true;
        return false;
    }

    // 1. 우리 편 건물이 공격받으면 누구 것이든 돕는다. 2. 병력이 모이면 자기 갈래로 공격한다. 3. 아니면 맨 앞 거점에 모인다.
    private void Command()
    {
        int army = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.mate && u.CompareTag(team) && !UnitKinds.IsWorker(u.unitType)) army++;
        var phase = Phase;
        // 전략이 공격하지 않는 때(army 99)에도 병력이 아주 많아지면 나간다. 실패할 때마다 조금 더 모은다.
        int wave = Level == Difficulty.Level.Easy ? Difficulty.EASY_ATTACK_ARMY : Mathf.Min(Mathf.Min(phase.army, 24) + grown, 30);
        bool time = SpawnManager.I.MatchSeconds >= Mathf.Min(phase.attackAt, StrategyBook.LATE_START);
        if (!attacking && army >= wave && time) attacking = true;
        else if (attacking && army <= 2) { attacking = false; grown = Mathf.Min(grown + 2, 8); }

        BaseController help = null, front = null, target = null, outpost = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || b.IsDestroyed) continue;
            Vector3 p = b.transform.position;
            if (b.CompareTag(team))
            {
                if (Threat(p, 10f) && (help == null || Owns(b) && !Owns(help))) help = b;
                if (b.isConstructed && Owns(b) && (front == null || p.y * Forward > front.transform.position.y * Forward)) front = b;
            }
            // 공격 목표는 상대 왕성. 내 갈래의 것이 먼저다.
            else if (!b.isOutpost) { if (target == null || Owns(b)) target = b; }
            else if (outpost == null || Vector3.Distance(b.transform.position, goal) < Vector3.Distance(outpost.transform.position, goal)) outpost = b;
        }
        if (target == null) target = outpost; // 왕성이 없으면 남은 거점을 친다
        if (help != null) goal = help.transform.position;
        else if (attacking && target != null) goal = target.transform.position;
        else if (front != null) goal = front.transform.position + Vector3.up * (Forward * 4f);
    }
}
