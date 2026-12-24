using System.Collections.Generic;
using UnityEngine;

// 2대2의 팀원 BOT. 편마다 본진이 아닌 갈래의 왕성을 맡아 자원, 생산 대기열, 인구를 따로 쓴다.
// 본진 갈래의 왕성은 내 편은 플레이어, 적은 기존 BOT이 맡는다. 위·아래는 판마다 무작위다. 업그레이드는 편이 함께 쓴다.
public class TeamMate : MonoBehaviour
{
    private int Lane => LaneMap.MateLane(team);
    private const int WORKERS = 14, WORKERS_PER_OUTPOST = 6, FIRST_WAVE = 8, WAVE_STEP = 3;

    private static readonly Dictionary<string, TeamMate> mates = new Dictionary<string, TeamMate>();

    public string team;
    public int iron, oil;
    private int maxIron, maxOil, regen, wave = FIRST_WAVE, pick;
    private float regenEvery = 1f, regenTimer, think, left;
    private bool ready, attacking;
    private UnitData making;
    private Vector3 goal;

    public static TeamMate Of(string tag) => LaneMap.Team && mates.TryGetValue(tag, out var mate) && mate != null ? mate : null;
    // 팀원의 갈래에 있는가. 편을 주지 않으면 태그로 본다(태그 없는 거점 자리는 내 편 기준).
    public static bool Owns(Component b, string side = null) => LaneMap.Team && b != null &&
        LaneMap.LaneOf(b.transform.position.x) == LaneMap.MateLane(side ?? (b.CompareTag("Enemy") ? "Enemy" : "Player"));
    public Vector3 Goal => goal;
    public bool Attacking => attacking;

    public static void Create()
    {
        mates.Clear();
        foreach (var tag in new[] { "Player", "Enemy" })
        {
            var mate = new GameObject("[TeamMate " + tag + "]").AddComponent<TeamMate>();
            mate.team = tag;
            mates[tag] = mate;
        }
    }

    private float Forward => team == "Player" ? 1f : -1f;
    private Transform Castle => LaneMap.CastleOf(team, Lane);
    private UnitRace Race => team == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;

    private void Setup()
    {
        ready = true;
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
        if (Seats.Mate(team) != null) { Drive(); return; }
        if (making != null && (left -= Time.deltaTime) <= 0f) Spawn();
        think -= Time.deltaTime;
        if (think > 0f) return;
        think = 1f;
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
        if ((think -= Time.deltaTime) > 0f || ConstructionManager.I == null) return;
        think = 1f;
        if (team == "Enemy" && !Versus.Human(team)) ConstructionManager.I.RebuildBotCastle(team);
        if (team == "Player") ConstructionManager.I.UpdateBuildButtonUI();
    }

    // 무너진 왕성을 다시 짓는다. 적 편은 기존 BOT의 본진도 여기서 챙긴다. 플레이어의 건설 버튼 글자도 맞춘다.
    private void Rebuild()
    {
        var build = ConstructionManager.I;
        if (build == null) return;
        // BOT이 맡은 본진도 여기서 챙긴다. 사람이 맡은 편은 직접 다시 짓는다.
        if (team == "Enemy" && !Versus.Human(team) || PlayerBot.AutoPlaying) build.RebuildBotCastle(team);
        if (team == "Player") build.UpdateBuildButtonUI();
        if (Castle != null || build.CastleSite(team, Lane) != null) return;
        var cost = build.GetOutpostData(Race);
        if (cost == null || iron < cost.ironCost || oil < cost.oilCost || !build.BuildCastle(team, Lane)) return;
        iron -= cost.ironCost;
        oil -= cost.oilCost;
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

        if (!building && workers >= 10 && ConstructionManager.I != null) Expand();
        if (making != null || Castle == null) return;

        var units = SpawnManager.I.UnitsOf(Race);
        UnitData next = null;
        if (workers < WORKERS + outposts * WORKERS_PER_OUTPOST) next = units.Find(d => d != null && UnitKinds.IsWorker(d.type));
        if (next == null)
        {
            var fighters = units.FindAll(d => d != null && !UnitKinds.IsWorker(d.type) && !UnitKinds.IsCastle(d.type) && !UnitKinds.IsDrone(d.type));
            if (fighters.Count == 0) return;
            // 차례대로 고르되, 비싸서 오래 못 사는 종류는 건너뛴다.
            for (int i = 0; i < fighters.Count && next == null; i++)
            {
                var candidate = fighters[(pick + i) % fighters.Count];
                if (candidate.ironCost <= maxIron && candidate.oilCost <= oil) next = candidate;
            }
            if (next == null) return;
        }
        if (used + GameRules.Population(next.type) > cap || iron < next.ironCost || oil < next.oilCost) return;
        iron -= next.ironCost;
        oil -= next.oilCost;
        making = next;
        left = GameRules.BuildSeconds(next.type);
        if (!UnitKinds.IsWorker(next.type)) pick++;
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
            if (spot == null || spot.isOccupied) continue;
            Vector3 p = spot.transform.position;
            if (LaneMap.LaneOf(p.x) != Lane || p.y * Forward > 1f || Threat(p, 12f)) continue;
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
        if (!attacking && army >= wave) attacking = true;
        else if (attacking && army <= 2) { attacking = false; wave = Mathf.Min(wave + WAVE_STEP, 24); }

        BaseController help = null, front = null, target = null;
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
            else if (!b.isOutpost && (target == null || Owns(b))) target = b;
        }
        if (help != null) goal = help.transform.position;
        else if (attacking && target != null) goal = target.transform.position;
        else if (front != null) goal = front.transform.position + Vector3.up * (Forward * 4f);
    }
}
