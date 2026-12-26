using System;
using System.Linq;
using UnityEngine;

// 플레이어의 명령을 한 줄짜리 글로 바꾸고, 어느 편이든 같은 통로로 실행한다.
// 상대 PC는 자기 화면에서 아무것도 바꾸지 않고 이 글만 호스트에 보낸다. 계산은 모두 호스트가 한다.
public struct NetCommand
{
    // 번호가 곧 통신 규격이다. 새 명령은 맨 끝에 더한다.
    public enum Kind
    {
        Produce, CancelProduce, Research, Outpost, RoadWork, Surrender,
        Tower, Advance, Retreat, Lane, Siege, Expand, Demolish, Defense,
        SquadAssign, SquadRemove, SquadAll, SquadDisband, SquadOrder, SquadLane, Stance,
        RallyBase, RallyTower, Hold, HoldSet,
        WorkerPlus, WorkerMinus, WorkerTask, Repair, WorkersAll, Pause, Ping, WorkerPost, SquadWorker, WorkerTake, SquadMove
    }

    public Kind kind;
    public int number;   // 유닛 종류, 대기열 칸, 자리 번호(NetPlace), 분대 번호
    public int extra;    // 두 번째 값: 유닛 종류, 분대 명령, 일꾼 할 일
    public string id;    // 연구 id

    public static NetCommand Of(Kind kind, int number = 0, int extra = 0, string id = "") =>
        new NetCommand { kind = kind, number = number, extra = extra, id = id };

    public string Encode() => $"{(int)kind} {number} {extra} {id}";

    // 상대가 보낸 글은 믿지 않는다. 형식이 틀리면 false.
    public static bool TryDecode(string line, out NetCommand command)
    {
        command = default;
        if (string.IsNullOrEmpty(line) || line.Length > 128) return false;
        var part = line.Split(' ');
        if (part.Length < 3 || !int.TryParse(part[0], out int kind) || !int.TryParse(part[1], out int number) || !int.TryParse(part[2], out int extra)) return false;
        if (!Enum.IsDefined(typeof(Kind), kind)) return false;
        command = Of((Kind)kind, number, extra, part.Length > 3 ? part[3] : "");
        return true;
    }

    private static bool Squad(int index) => index >= 0 && index < ArmySquads.COUNT;

    // 그 편 사람이 다룰 수 있는 자기 거점. 팀전에서 아군 BOT의 거점은 뺀다.
    private static BaseController Mine(int place, string team)
    {
        var found = NetPlace.Own(place, team);
        return found != null && !TeamMate.Owns(found) ? found : null;
    }

    // team은 "Player" 또는 "Enemy". 보낸 사람이 누구인지는 호스트가 정하고, 명령 글에서 읽지 않는다.
    public bool Apply(string team)
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || game.IsGameOver) return false;
        // 멈춘 동안에도 명령은 받는다(혼자 할 때와 같다).
        var race = team == "Player" ? game.playerRace : game.enemyRace;
        var command = TacticalCommandManager.Of(team);
        var spawn = SpawnManager.I;
        switch (kind)
        {
            case Kind.Produce:
                int wanted = number;
                var units = spawn != null ? spawn.UnitsOf(race) : null;
                // 내 종족의 유닛만 뽑을 수 있다. 성채 유닛은 자리를 정하는 Defense로만 산다.
                if (units == null || UnitKinds.IsCastle((UnitType)number) || !units.Any(u => u != null && (int)u.type == wanted)) return false;
                return team == "Player" ? spawn.TrySpawnPlayerUnit(number) : spawn.TrySpawnEnemyUnit(number);
            case Kind.CancelProduce:
                // 보내는 사이에 대기열이 한 칸 당겨졌을 수 있다. 종류가 다르면 취소하지 않는다.
                if (spawn == null || number < 0 || number >= spawn.Orders(team).Count || (int)spawn.Orders(team)[number].data.type != extra) return false;
                spawn.CancelOrder(team, number);
                return true;
            case Kind.Research:
                var manager = UpgradeManager.I;
                string key = id;
                var upgrade = manager?.allUpgrades?.Find(u => u != null && u.id == key && (u.isCommonUpgrade || u.raceRequirement == race));
                if (upgrade == null || manager.IsResearching(upgrade, team) || manager.IsUnlocked(upgrade, team)) return false;
                manager.PurchaseUpgrade(upgrade, team);
                return manager.IsResearching(upgrade, team) || manager.IsUnlocked(upgrade, team);
            case Kind.Outpost:
                var spot = NetPlace.Spot(number, team);
                return spot != null && ConstructionManager.I.TryBuildAt(spot, team);
            case Kind.Expand:
                return ConstructionManager.I != null && ConstructionManager.I.Expand(team);
            case Kind.RoadWork:
                var road = NetPlace.Segment(number, team);
                return road != null && RoadWorks.Order(team, road);
            case Kind.Demolish:
                var old = NetPlace.Segment(number, team);
                if (old == null || !old.Occupied || !old.work.CompareTag(team)) return false;
                RoadWorks.Demolish(old);
                return true;
            case Kind.Defense:
                return spawn != null && spawn.BuyDefense(team, Mine(number, team));
            case Kind.Surrender:
                game.OnGameEnd(team != "Player");
                return true;

            case Kind.Tower: if (command == null) return false; command.ToggleTower(); return true;
            case Kind.Advance: if (command == null) return false; command.SetState(TacticalState.Defend); command.OrderAdvance(); return true;
            case Kind.Retreat: if (command == null) return false; command.SetState(TacticalState.Defend); command.OrderRetreat(); return true;
            case Kind.Lane: if (command == null) return false; command.ToggleLane(); return true;
            case Kind.Siege: if (command == null) return false; command.ToggleSiegeMode(); return true;

            case Kind.SquadAssign: if (!Squad(number)) return false; return ArmySquads.Assign(number, (UnitType)extra, team) > 0;
            case Kind.WorkerPost: return global::WorkerPost.Assign(NetPlace.Own(number, team), (UnitType)(extra / 8), extra % 2 == 1, team, extra / 2 % 4) > 0;
            case Kind.WorkerTake: return global::WorkerPost.Take(NetPlace.Own(number, team), extra, team);
            case Kind.SquadWorker: if (!Squad(number)) return false; return global::WorkerPost.Enlist(number, (UnitType)(extra / 2), extra % 2 == 1, team) > 0;
            case Kind.SquadMove:
                if (number < 0 || number > ArmySquads.COUNT || extra < 0) return false;
                int to = extra / 2 % 16 - 1;
                return to < ArmySquads.COUNT && ArmySquads.Move(number - 1, to, (UnitType)(extra / 32), extra % 2 == 1, team) > 0;
            case Kind.SquadRemove: if (!Squad(number)) return false; ArmySquads.RemoveOne(number, (UnitType)extra, team); return true;
            case Kind.SquadAll: if (!Squad(number)) return false; ArmySquads.AssignAll(number, team); return true;
            case Kind.SquadDisband: if (!Squad(number)) return false; ArmySquads.Disband(number, team); return true;
            case Kind.SquadOrder:
                if (!Squad(number) || !Enum.IsDefined(typeof(ArmySquads.Order), extra)) return false;
                ArmySquads.SetOrder(number, (ArmySquads.Order)extra, -1, team);
                return true;
            case Kind.SquadLane: if (!Squad(number)) return false; ArmySquads.SwitchLane(number, team); return true;
            case Kind.Stance:
                if (!Enum.IsDefined(typeof(Stance), number)) return false;
                if (team == "Player") UnitController.PlayerStance = (Stance)number; else UnitController.RivalStance = (Stance)number;
                return true;

            case Kind.RallyBase: return ProductionRally.Of(team).Choose(Mine(number, team));
            case Kind.RallyTower: return ProductionRally.Of(team).ChooseTower();
            case Kind.Hold: return LaneHold.Toggle(Mine(number, team));
            case Kind.HoldSet:
                LaneHold.SetAll(team, number != 0);
                return true;

            case Kind.WorkerPlus: return WorkerOrders.Add(NetPlace.Own(number, team));
            case Kind.WorkerMinus: return WorkerOrders.Remove(NetPlace.Own(number, team));
            case Kind.WorkerTask:
                return Enum.IsDefined(typeof(BaseTask), extra) && WorkerOrders.SetTask(Mine(number, team), (BaseTask)extra);
            case Kind.Repair: return WorkerOrders.Repair(Mine(number, team));
            case Kind.WorkersAll: return WorkerOrders.All(team, number);
            case Kind.Pause: return Versus.TogglePause(team);
        }
        return false;
    }
}
