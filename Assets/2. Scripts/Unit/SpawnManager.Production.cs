using System.Collections.Generic;
using UnityEngine;

// 생산 예약(대기열)과 인구. 플레이어와 봇이 같은 규칙을 쓴다.
public partial class SpawnManager
{
    public class Order
    {
        public UnitData data;
        public float total, remaining;
        public int iron, oil;
        public float Progress => total > 0f ? 1f - remaining / total : 1f;
    }

    private readonly List<Order> playerOrders = new List<Order>();
    private readonly List<Order> enemyOrders = new List<Order>();

    public float MatchSeconds { get; private set; }

    // 사람 팀원의 명령을 처리하는 동안 대기열, 수비병 값, 생산 왕성을 바꿔 끼운다(Seats).
    public void SwapSeat(string teamTag, List<Order> other, ref int defIron, ref int defOil)
    {
        var mine = teamTag == "Player" ? playerOrders : enemyOrders;
        var held = new List<Order>(mine);
        mine.Clear(); mine.AddRange(other);
        other.Clear(); other.AddRange(held);
        SwapDefense(teamTag, ref defIron, ref defOil);
        FindSpawnPoints();
    }

    // 사람 팀원의 대기열을 한 칸 진행한다. 바꿔 끼운 상태에서 부른다.
    public void ProduceSeat(string teamTag) => Produce(teamTag == "Player" ? playerOrders : enemyOrders, teamTag);

    public IReadOnlyList<Order> Orders(string teamTag) => teamTag == "Player" ? playerOrders : enemyOrders;
    public void DropOrders(string teamTag) => (teamTag == "Player" ? playerOrders : enemyOrders).Clear(); // 탈락

    public int QueuedCount(string teamTag, UnitType type)
    {
        int count = 0;
        foreach (var order in Orders(teamTag))
            if (order.data.type == type) count++;
        return count;
    }

    // 살아 있는 유닛과 예약 중인 유닛을 모두 센다.
    public int UsedPopulation(string teamTag)
    {
        int used = 0;
        foreach (var unit in UnitController.activeUnits)
            if (unit != null && !unit.isDead && !unit.isDecoy && !unit.mate && !unit.monarch && !unit.bonus && unit.CompareTag(teamTag)) used += GameRules.Population(unit.unitType);
        // 거점 안에 들어간 병력도 인구를 차지한다.
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(teamTag))
                foreach (var unit in b.garrisonedUnits)
                    if (unit != null && !unit.isDead && !unit.mate && !unit.bonus) used += GameRules.Population(unit.unitType);
        foreach (var order in Orders(teamTag)) used += GameRules.Population(order.data.type);
        return used;
    }

    public int PopulationCap(string teamTag)
    {
        int cap = GameRules.BASE_POPULATION;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && !TeamMate.Owns(b) && b.CompareTag(teamTag)) cap += GameRules.OUTPOST_POPULATION;
        return Mathf.Min(cap, GameRules.MAX_POPULATION) + (teamTag == "Player" ? Expedition.Population : 0);
    }

    // 살아 있거나 안에 들어가 있거나 예약 중인 전투 병력의 인구
    private int ArmyPopulation(string teamTag)
    {
        int used = UsedPopulation(teamTag);
        foreach (var unit in UnitController.activeUnits)
            if (unit != null && !unit.isDead && !unit.mate && !unit.bonus && unit.CompareTag(teamTag) && IsWorker(unit.unitType)) used -= GameRules.Population(unit.unitType);
        foreach (var order in Orders(teamTag))
            if (IsWorker(order.data.type)) used -= GameRules.Population(order.data.type);
        return used;
    }

    private static bool IsWorker(UnitType type) => UnitKinds.IsWorker(type);

    public bool IsPopulationFull(string teamTag, UnitType type)
    {
        if ((teamTag == "Enemy" && !Versus.Human("Enemy") || Arena.Enabled || Versus.BotPlayer) && !IsWorker(type) && ArmyPopulation(teamTag) + GameRules.Population(type) > Difficulty.ArmyPopulationLimit(teamTag == "Enemy" ? 1 : 0))
            return true;
        if (!IsWorker(type) && ArmyPopulation(teamTag) + GameRules.Population(type) > Challenge.ArmyLimit(teamTag)) return true;
        return UsedPopulation(teamTag) + GameRules.Population(type) > PopulationCap(teamTag);
    }

    private bool Reserve(UnitData data, string teamTag)
    {
        bool isPlayer = teamTag == "Player";
        var orders = isPlayer ? playerOrders : enemyOrders;

        if (LaneMap.MainCastleDown(teamTag)) return Refuse(teamTag, "본진이 없습니다. 먼저 다시 지으세요");
        if (orders.Count >= GameRules.QUEUE_LIMIT) return Refuse(teamTag, $"예약은 {GameRules.QUEUE_LIMIT}칸까지입니다");
        if (IsPopulationFull(teamTag, data.type)) return Refuse(teamTag, "인구가 가득 찼습니다. 확장 기지를 지으세요");

        if (isPlayer)
        {
            if (ResourceManager.I == null) return false;
            if (!ResourceManager.I.CheckCost(data.ironCost, data.oilCost)) return Refuse(teamTag, "자원이 부족합니다");
            ResourceManager.I.SpendResource(data.ironCost, data.oilCost);
        }
        else
        {
            if (EnemyResourceManager.I == null || !EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost)) return Refuse(teamTag, "자원이 부족합니다");
            EnemyResourceManager.I.SpendResource(data.ironCost, data.oilCost);
        }

        float seconds = GameRules.BuildSeconds(data.type);
        if (!isPlayer && !UnitKinds.IsWorker(data.type)) seconds *= Challenge.BotBuildScale;
        if (isPlayer) seconds *= Expedition.BuildScale(data);
        if (UnitController.Researched("LOGISTICS", teamTag)) seconds *= 0.85f;
        if (UnitController.Researched("BLOOD_PACT", teamTag)) seconds *= 0.75f;
        seconds = GameRules.FloorBuild(seconds);
        orders.Add(new Order { data = data, total = seconds, remaining = seconds, iron = data.ironCost, oil = data.oilCost });
        if (Versus.Human(teamTag)) Versus.Cue(teamTag, Signals.Kind.Queue, Vector3.zero);
        return true;
    }

    // 봇 일꾼 예약: 지금 만드는 것 바로 다음 순서에 넣는다. 예약 칸이 가득하면 맨 뒤 병력을 취소한다.
    public bool ReserveWorkerFirst(UnitData data, string teamTag)
    {
        var orders = teamTag == "Player" ? playerOrders : enemyOrders;
        if (orders.Count >= GameRules.QUEUE_LIMIT && !IsWorker(orders[orders.Count - 1].data.type)) CancelOrder(teamTag, orders.Count - 1);
        if (!Reserve(data, teamTag)) return false;
        var order = orders[orders.Count - 1];
        orders.RemoveAt(orders.Count - 1);
        int at = Mathf.Min(1, orders.Count);
        while (at < orders.Count && IsWorker(orders[at].data.type)) at++;
        orders.Insert(at, order);
        return true;
    }

    // 봇이 지휘하는 편에는 아무 소리도 나지 않는다.
    private static bool Refuse(string teamTag, string message)
    {
        if (Seats.Acting < 0 && !Versus.Human(teamTag)) return false;
        Versus.Cue(teamTag, Signals.Kind.Refuse, Vector3.zero);
        Versus.Toast(teamTag, message);
        return false;
    }

    // ───────── 상대 PC와 관전 화면 ─────────
    public void MirrorClock(float seconds) => MatchSeconds = seconds;

    public void MirrorOrders(string teamTag, List<(UnitType type, float total, float remaining)> queue)
    {
        var orders = teamTag == "Player" ? playerOrders : enemyOrders;
        orders.Clear();
        foreach (var (type, total, remaining) in queue)
        {
            var data = GetUnitDataByType(type);
            if (data != null) orders.Add(new Order { data = data, total = total, remaining = remaining, iron = data.ironCost, oil = data.oilCost });
        }
    }

    public void MirrorDefense(string teamTag, int iron, int oil)
    {
        CheckAndRefreshCosts();
        if (teamTag == "Enemy") { enemyDefIronCost = iron; enemyDefOilCost = oil; return; }
        if (playerDefIronCost == iron && playerDefOilCost == oil) return;
        playerDefIronCost = iron;
        playerDefOilCost = oil;
        RefreshUnitButtons();
    }

    // 예약을 취소하면 낸 자원을 돌려준다.
    public void CancelOrder(string teamTag, int index)
    {
        var orders = teamTag == "Player" ? playerOrders : enemyOrders;
        if (index < 0 || index >= orders.Count) return;
        var order = orders[index];
        if (Versus.Relay(NetCommand.Kind.CancelProduce, index, (int)order.data.type)) return;
        orders.RemoveAt(index);
        if (Versus.Human(teamTag)) Versus.Cue(teamTag, Signals.Kind.Cancel, Vector3.zero);
        if (teamTag == "Player") ResourceManager.I.AddResource(order.iron, order.oil);
        else EnemyResourceManager.I.AddResource(order.iron, order.oil);
    }

    private void Update()
    {
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver || Versus.Puppet) return;
        MatchSeconds += Time.deltaTime;
        UnitController.TickRising();
        WorkerShelter.Tick();
        RepairCare.Tick();
        Produce(playerOrders, "Player");
        Produce(enemyOrders, "Enemy");
    }

    // 값과 인구 없이 본진 앞에 바로 내놓는다(도전 과제의 BOT 혜택).
    public UnitController Grant(UnitData data, string teamTag, int place)
    {
        if (playerSpawnPoint == null || enemySpawnPoint == null) FindSpawnPoints();
        Transform point = teamTag == "Player" ? playerSpawnPoint : enemySpawnPoint;
        if (data == null || point == null || PoolManager.I == null) return null;
        var unitObj = PoolManager.I.Get(data.type);
        if (unitObj == null) return null;
        unitObj.transform.position = point.position + new Vector3((place % 5 - 2) * 0.8f, (place / 5) * 0.8f, 0f);
        unitObj.transform.rotation = teamTag == "Player" ? Quaternion.identity : Quaternion.Euler(0, 0, 180);
        var unit = unitObj.GetComponent<UnitController>();
        if (unit != null) unit.Initialize(data, teamTag);
        return unit;
    }

    // 대기열의 맨 앞 하나만 만든다.
    private void Produce(List<Order> orders, string teamTag)
    {
        if (orders.Count == 0 || LaneMap.MainCastleDown(teamTag)) return; // 예약은 본진을 다시 지으면 이어진다
        orders[0].remaining -= Time.deltaTime;
        if (orders[0].remaining > 0f) return;

        if (playerSpawnPoint == null || enemySpawnPoint == null) FindSpawnPoints();
        Transform point = teamTag == "Player" ? playerSpawnPoint : enemySpawnPoint;
        if (point == null || PoolManager.I == null) return;

        var order = orders[0];
        orders.RemoveAt(0);
        GameObject unitObj = PoolManager.I.Get(order.data.type);
        if (unitObj == null) return;
        unitObj.transform.position = point.position;
        unitObj.transform.rotation = teamTag == "Player" ? Quaternion.identity : Quaternion.Euler(0, 0, 180);
        UnitController unit = unitObj.GetComponent<UnitController>();
        if (unit != null) unit.Initialize(order.data, teamTag);
    }
}
