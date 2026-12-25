using System;
using System.Collections.Generic;

// 2대2 온라인의 네 자리. 0 = 방장, 1 = 상대 편 대표, 2 = 방장의 팀원, 3 = 상대 편의 팀원.
// 편마다 대표는 본진 갈래를, 팀원은 반대 갈래를 맡는다(위·아래는 판마다 무작위).
// 사람이 맡은 팀원 자리의 명령, 생산, 화면 전송은 그 동안만 팀원의 지갑·대기열·분대를
// 대표의 자리에 바꿔 끼워 처리한다. 덕분에 대표와 똑같은 규칙과 화면을 그대로 쓴다.
public static class Seats
{
    public const int COUNT = 4;
    public static string Team(int seat) => seat % 2 == 0 ? "Player" : "Enemy";
    public static bool IsMate(int seat) => seat >= 2;
    public static int Captain(string team) => team == "Enemy" ? 1 : 0;
    public static int MateOf(string team) => team == "Enemy" ? 3 : 2;

    // 방장 PC에서: 지금 사람이 맡고 있는 자리. 방장(0)은 늘 사람이다.
    public static readonly bool[] Human = new bool[COUNT];
    // 사람 팀원의 자리를 바꿔 끼운 동안 그 자리. 소리와 알림은 그리로만 간다. 아니면 -1
    public static int Acting { get; private set; } = -1;

    // 사람 팀원이 대표와 따로 가지는 것. 지갑은 TeamMate가 갖는다.
    public class State
    {
        public List<SpawnManager.Order> orders = new List<SpawnManager.Order>();
        public int defIron, defOil;
        public ArmySquads.Slot[] slots = ArmySquads.NewSlots();
        public ProductionRally.Point rally;
        public TacticalCommandManager command;
        public Stance stance = Stance.Auto;
    }

    private static readonly State[] mates = new State[2];

    public static void Reset()
    {
        Array.Clear(mates, 0, mates.Length);
        Array.Clear(Human, 0, Human.Length);
        Acting = -1;
    }

    // 사람이 맡은 팀원 자리의 상태. BOT이 맡았으면 null
    public static State Mate(string team) =>
        LaneMap.Team && Versus.Hosting && Human[MateOf(team)] ? mates[Captain(team)] : null;

    // 왕성과 거점을 모두 잃어 탈락한 자리인가(바꿔 끼우지 않은 때에 부른다)
    public static bool Out(int seat) => IsMate(seat) ? TeamOut.Mate(Team(seat)) : TeamOut.Main(Team(seat));
    // 같은 편의 다른 자리
    public static int Partner(int seat) => (seat + 2) % COUNT;

    // 방장: 팀원 자리를 사람에게 맡긴다. 끊겼다 돌아오면 쓰던 것을 이어 쓴다.
    public static void Take(int seat)
    {
        if (!IsMate(seat)) { Human[seat] = true; return; }
        string team = Team(seat);
        var state = mates[Captain(team)];
        if (state == null)
        {
            state = mates[Captain(team)] = new State();
            state.rally = ProductionRally.New(team);
            state.command = TacticalCommandManager.Remote(team);
            var data = SpawnManager.I.GetBaseDefenseData(team);
            if (data != null) { state.defIron = data.ironCost; state.defOil = data.oilCost; }
        }
        Human[seat] = true;
    }

    // 방장: 팀원이 나갔다. 예약한 자원을 돌려주고 분대를 풀어 BOT이 이어받는다.
    public static void Release(int seat)
    {
        if (!IsMate(seat) || !Human[seat]) return;
        var state = Mate(Team(seat));
        var mate = TeamMate.Of(Team(seat));
        if (state != null && mate != null)
        {
            foreach (var order in state.orders) mate.Deposit(order.iron, order.oil);
            state.orders.Clear();
            state.slots = ArmySquads.NewSlots();
            foreach (var u in ArmySquads.All(Team(seat)))
                if (u != null && u.mate && u.CompareTag(Team(seat))) u.squadSlot = -1;
        }
        Human[seat] = false;
    }

    // seat의 자리에서 act를 한다. 팀원 자리를 사람이 맡지 않았으면 아무것도 하지 않는다.
    public static void Run(int seat, Action act)
    {
        if (!IsMate(seat)) { act(); return; }
        string team = Team(seat);
        if (Mate(team) == null || TeamMate.Of(team) == null) return;
        Acting = seat;
        Swap(team);
        try { act(); }
        finally
        {
            Swap(team);
            Acting = -1;
        }
        if (SpawnManager.I != null) SpawnManager.I.RefreshUnitButtons();
    }

    private static bool swapped;

    // 대표의 것과 팀원의 것을 맞바꾼다. 두 번 부르면 처음으로 돌아온다.
    private static void Swap(string team)
    {
        var state = mates[Captain(team)];
        var mate = TeamMate.Of(team);
        swapped = !swapped;
        TeamOut.Swap(team);

        // 유닛: 팀원의 것이 잠시 "내 것"이 된다.
        var seen = new HashSet<UnitController>();
        foreach (var u in ArmySquads.All(team))
            if (u != null && u.CompareTag(team) && seen.Add(u)) u.mate = !u.mate;
        if (team == "Enemy") LaneMap.EnemyMain = 1 - LaneMap.EnemyMain;
        else LaneMap.PlayerMain = 1 - LaneMap.PlayerMain;

        if (team == "Enemy" && EnemyResourceManager.I != null)
        {
            var wallet = EnemyResourceManager.I;
            int iron = wallet.currentIron, oil = wallet.currentOil;
            wallet.Mirror(mate.iron, mate.oil);
            mate.iron = iron; mate.oil = oil;
        }
        else if (team == "Player" && ResourceManager.I != null)
        {
            var wallet = ResourceManager.I;
            int iron = wallet.currentIron, oil = wallet.currentOil;
            wallet.Mirror(mate.iron, mate.oil);
            mate.iron = iron; mate.oil = oil;
        }

        SpawnManager.I.SwapSeat(team, state.orders, ref state.defIron, ref state.defOil);
        ArmySquads.Swap(team, ref state.slots);
        ProductionRally.Swap(team, ref state.rally);
        TacticalCommandManager.Acting = swapped ? state.command : null;
        if (team == "Enemy") (UnitController.RivalStance, state.stance) = (state.stance, UnitController.RivalStance);
        else (UnitController.PlayerStance, state.stance) = (state.stance, UnitController.PlayerStance);
    }
}
