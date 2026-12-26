using System.Collections.Generic;
using UnityEngine;

// 사람이 지휘하는 편의 일꾼 배정. 새로 뽑은 일꾼은 대기 칸에서 기다리고,
// 사람이 거점이나 분대로 옮긴다. 옮긴 일꾼은 자동으로 다른 거점에 가지 않는다. 봇의 일꾼 규칙은 그대로다.
public static class WorkerPost
{
    private const float REPAIR_NEAR = 9f;

    // 그 편의 일꾼을 사람이 직접 다루는가
    public static bool Manual(string team) => Versus.Human(team == "Enemy" ? "Enemy" : "Player");

    // 경기를 시작할 때 받는 일꾼은 바로 일한다. 그 뒤에 뽑은 일꾼은 대기한다.
    public static bool StartsWaiting(UnitController unit) =>
        !unit.mate && Manual(unit.tag) && SpawnManager.I != null && SpawnManager.I.MatchSeconds > 3f;

    public static bool Waiting(WorkerAbility w) => w != null && w.assignedBase == null && w.owner != null && w.owner.squadSlot < 0;

    // 대기 중인 일꾼을 거점에 배정한다. all이 아니면 거점에서 가장 가까운 한 명.
    public static int Assign(BaseController home, UnitType type, bool all, string team = "Player", int job = 0)
    {
        if (home == null || !home.CompareTag(team) || WorkerOrders.Closed(home)) return 0;
        if (!home.isConstructed) { Versus.Toast(team, "다 지은 거점에만 일꾼을 배정할 수 있습니다"); return 0; }
        if (team == "Player" && Versus.Relay(NetCommand.Kind.WorkerPost, NetPlace.Of(home.transform.position), (int)type * 8 + job * 2 + (all ? 1 : 0))) return 0;
        if (job == 3 && TeamMate.Owns(home)) { Versus.Toast(team, "아군 거점은 아군이 수리합니다"); return 0; }
        if (job == 3 && (home.buildingRace != UnitRace.Humanic || !RepairCare.Needs(home, team))) { Versus.Toast(team, "고칠 것이 없습니다"); return 0; }
        if (job != 3)
        {
            // 다 캔 자원의 칸에는 넣지 않는다. 거점 줄에 놓았으면 남은 자원을 맡긴다.
            var wanted = job == 2 || job == 0 && home.currentTask == BaseTask.Oil ? ResourceType.Oil : ResourceType.Iron;
            if (home.Exhausted(wanted))
            {
                var other = wanted == ResourceType.Iron ? ResourceType.Oil : ResourceType.Iron;
                if (job != 0 || home.Exhausted(other)) { Versus.Toast(team, "이 자원은 다 캤습니다"); return 0; }
                job = other == ResourceType.Oil ? 2 : 1;
            }
        }
        var list = Waiters(type, team, home.transform.position);
        int moved = 0;
        foreach (var w in list)
        {
            w.TransferBase(home);
            w.job = job == 3 ? 0 : job;
            WorkerOrders.Lend(w, home, w.job);
            WorkerOrders.Apply(w, w.job == 1 ? BaseTask.Iron : w.job == 2 ? BaseTask.Oil : home.currentTask);
            if (job == 3) WorkerOrders.RepairBy(home, w);
            moved++;
            if (!all) break;
        }
        return moved;
    }

    // 대기 중인 일꾼을 분대에 넣는다. 분대의 일꾼은 싸우는 일꾼이다.
    public static int Enlist(int index, UnitType type, bool all, string team = "Player")
    {
        if (ArmySquads.Get(index, team) == null) return 0;
        if (team == "Player" && Versus.Relay(NetCommand.Kind.SquadWorker, index, (int)type * 2 + (all ? 1 : 0))) return 0;
        var list = Waiters(type, team, Vector3.zero);
        int moved = 0;
        foreach (var w in list)
        {
            w.owner.squadSlot = index;
            w.job = 0;
            w.SetStateToAttack();
            moved++;
            if (!all) break;
        }
        return moved;
    }

    // 거점의 칸에서 한 명을 끌어낸다. 빈손인 일꾼이 먼저. 끌어낸 일꾼은 대기한다.
    public static bool Take(BaseController home, int job, string team = "Player")
    {
        if (home == null || !home.CompareTag(team) || WorkerOrders.Closed(home)) return false;
        if (team == "Player" && Versus.Relay(NetCommand.Kind.WorkerTake, NetPlace.Of(home.transform.position), job)) return true;
        WorkerAbility leaving = null;
        foreach (var w in home.assignedWorkers)
            if (w != null && !w.IsMate && w.Doing == job && (leaving == null || w.currentLoad == 0)) leaving = w;
        if (leaving == null) return false;
        leaving.StopRepair();
        home.assignedWorkers.Remove(leaving);
        leaving.assignedBase = null;
        leaving.job = 0;
        leaving.SetStateToIdle();
        return true;
    }

    // 분대에서 나온 일꾼은 다시 대기한다.
    public static void Dismiss(UnitController unit)
    {
        unit.squadSlot = -1;
        var w = unit.GetComponent<WorkerAbility>();
        if (w == null) return;
        w.StopRepair();
        if (w.currentState != WorkerState.Building) w.SetStateToIdle();
    }

    private static List<WorkerAbility> Waiters(UnitType type, string team, Vector3 near)
    {
        var list = new List<WorkerAbility>();
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.mate || !u.CompareTag(team) || u.unitType != type) continue;
            var w = u.GetComponent<WorkerAbility>();
            if (Waiting(w) && w.currentState != WorkerState.Building) list.Add(w);
        }
        list.Sort((a, b) => (a.transform.position - near).sqrMagnitude.CompareTo((b.transform.position - near).sqrMagnitude));
        return list;
    }

    // 분대의 일꾼은 할 일이 없으면(서 있고 둘레에 적이 없으면) 가까운 상한 건물을 고친다. 수리비는 똑같이 든다.
    public static void TryRepair(WorkerAbility w)
    {
        var unit = w.owner;
        if (!w.CanRepair || unit.RecentlyHit || !Manual(unit.tag)) return;
        foreach (var other in UnitController.activeUnits)
            if (other != null && !other.isDead && !other.CompareTag(unit.tag) && (other.transform.position - unit.transform.position).sqrMagnitude < 64f) return;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(unit.tag) || b.buildingRace != UnitRace.Humanic || TeamMate.Owns(b) || b.IsBeingRepaired ||
                (b.transform.position - unit.transform.position).sqrMagnitude > REPAIR_NEAR * REPAIR_NEAR || !RepairCare.Needs(b, unit.tag)) continue;
            WorkerOrders.RepairBy(b, w);
            return;
        }
    }
}
