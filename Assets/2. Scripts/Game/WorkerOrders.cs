using UnityEngine;

// 사람이 거점마다 내리는 일꾼 명령: 더하기, 빼기, 할 일, 수리. 어느 편인지는 거점이 말해 준다.
// 화면의 일꾼 창과 멀티 대전의 상대 명령이 함께 쓴다.
public static class WorkerOrders
{
    public const int REPAIR_PRICE = 5;

    // 팀전의 아군 거점과 그 일꾼은 팀원의 것이다.
    private static bool Allys(BaseController home) => TeamMate.Owns(home); // 사람이 맡은 상대 편도 같다
    // 아군 것이라도 거점에는 내 일꾼을 보낼 수 있다. 할 일 바꾸기와 수리는 주인이 한다.
    public static bool Closed(BaseController home) => Allys(home) && !home.isOutpost;

    // 아군 거점에 보내는 일꾼은 그 거점의 명령이 아니라 맡긴 자원을 캔다. 돌아온 일꾼은 다시 거점 명령을 따른다.
    public static void Lend(WorkerAbility w, BaseController home, int job = 0)
    {
        bool away = Allys(home);
        if (away) w.job = job > 0 ? job : home.currentTask == BaseTask.Oil ? 2 : 1;
        else if (w.lent) w.job = job;
        w.lent = away;
    }

    // 이 거점에 일꾼 한 명을 더 배치한다. 소속 없는 일꾼이 먼저, 그다음 가까운 일꾼.
    public static bool Add(BaseController home)
    {
        if (home == null || !home.isConstructed || Closed(home)) return false;
        WorkerAbility best = null;
        float bestScore = Mathf.Infinity;
        foreach (var w in Object.FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None))
        {
            if (!w.CompareTag(home.tag) || w.IsMate || w.assignedBase == home || w.owner.squadSlot >= 0) continue;
            if (w.currentState == WorkerState.Repairing) continue; // 수리 중인 인원은 제외
            float score = Vector3.Distance(w.transform.position, home.transform.position);
            if (w.assignedBase != null) score += 10000f;
            if (score < bestScore) { bestScore = score; best = w; }
        }
        if (best == null) return false;
        if (best.assignedBase != null) best.assignedBase.assignedWorkers.Remove(best);
        best.assignedBase = home;
        home.assignedWorkers.Add(best);
        Lend(best, home);
        Apply(best, best.lent ? (best.job == 2 ? BaseTask.Oil : BaseTask.Iron) : home.currentTask);
        return true;
    }

    // 이 거점에서 한 명을 뺀다. 빈손인 일꾼이 먼저, 수리 중인 일꾼은 빼지 않는다.
    public static bool Remove(BaseController home)
    {
        if (home == null || Closed(home)) return false;
        // 빌려 온 아군 일꾼은 빼지 않는다.
        WorkerAbility leaving = null;
        foreach (var w in home.assignedWorkers)
        {
            if (w.IsMate || w.currentState == WorkerState.Repairing) continue;
            if (w.currentLoad == 0) { leaving = w; break; }
            if (leaving == null) leaving = w;
        }
        if (leaving == null) return false;
        home.assignedWorkers.Remove(leaving);
        leaving.assignedBase = null;
        leaving.SetStateToIdle();
        return true;
    }

    public static bool SetTask(BaseController home, BaseTask task)
    {
        if (home == null || !home.isConstructed || Allys(home)) return false;
        home.currentTask = task;
        foreach (var w in home.assignedWorkers)
            if (!w.IsMate) w.job = 0;
        foreach (var w in home.assignedWorkers)
            if (!w.IsMate && w.currentState != WorkerState.Repairing) Apply(w, task); // 수리하던 일꾼은 하던 일을 마친다
        return true;
    }

    // 수리 명령. 이미 고치는 중이면 거둔다.
    public static bool Repair(BaseController home)
    {
        if (home == null || Allys(home) || home.buildingRace != UnitRace.Humanic) return false;
        string team = home.tag;
        var command = TacticalCommandManager.Of(team);
        if (command != null && command.currentState == TacticalState.Siege) { Say(team, "농성 중에는 수리할 수 없습니다!"); return false; }
        if (RepairCare.Cancel(home, team)) { Versus.Toast(team, $"수리 중지: {BaseNames.Of(home)}"); return true; }
        if (!RepairCare.Needs(home, team)) return false;
        if (!Pay(team, false)) { Say(team, "자원이 부족합니다!"); return false; }

        WorkerAbility best = null;
        foreach (var w in home.assignedWorkers)
            if (!w.IsMate && w.currentState == WorkerState.Idle) { best = w; break; }
        if (best == null)
            foreach (var w in home.assignedWorkers)
                if (!w.IsMate && w.currentState != WorkerState.Building && w.currentState != WorkerState.Repairing) { best = w; break; }
        if (best == null) { Say(team, "가용한 노동병이 없습니다."); return false; }

        Pay(team, true); // 선불
        best.SetStateToRepair(home);
        Versus.Toast(team, RepairCare.Plan(home, team));
        return true;
    }

    // 모든 일꾼에게: 0 철, 1 기름, 2 공격. 건설 중인 일꾼은 건드리지 않는다.
    public static bool All(string team, int what)
    {
        if (what < 0 || what > 2) return false;
        foreach (var w in Object.FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None))
        {
            if (!w.CompareTag(team) || w.IsMate || w.currentState == WorkerState.Building || w.owner.squadSlot >= 0) continue;
            if (what == 2) w.SetStateToAttack();
            else if (w.assignedBase != null && w.assignedBase.Exhausted(what == 0 ? ResourceType.Iron : ResourceType.Oil)) continue; // 다 캔 자원으로는 보내지 않는다
            else w.SetStateToMine(what == 0 ? ResourceType.Iron : ResourceType.Oil);
        }
        return true;
    }

    private static bool Pay(string team, bool take)
    {
        if (team == "Enemy")
        {
            if (EnemyResourceManager.I == null || !EnemyResourceManager.I.CheckCost(REPAIR_PRICE, 0)) return false;
            if (take) EnemyResourceManager.I.SpendResource(REPAIR_PRICE, 0);
            return true;
        }
        if (ResourceManager.I == null || !ResourceManager.I.CheckCost(REPAIR_PRICE, 0)) return false;
        if (take) ResourceManager.I.SpendResource(REPAIR_PRICE, 0);
        return true;
    }

    // 분대의 일꾼이 스스로 하는 수리
    public static void RepairBy(BaseController home, WorkerAbility worker)
    {
        string team = home.tag;
        var command = TacticalCommandManager.Of(team);
        if (command != null && command.currentState == TacticalState.Siege) return;
        if (!Pay(team, true)) return;
        worker.SetStateToRepair(home);
        Versus.Toast(team, $"분대 일꾼이 {BaseNames.Of(home)} 수리를 시작했습니다");
    }

    public static void Apply(WorkerAbility worker, BaseTask task)
    {
        if (task == BaseTask.Iron) worker.SetStateToMine(ResourceType.Iron);
        else if (task == BaseTask.Oil) worker.SetStateToMine(ResourceType.Oil);
        else worker.SetStateToIdle();
    }

    private static void Say(string team, string message)
    {
        if (team == "Player" && FloatingTextManager.I != null) FloatingTextManager.I.ShowText(Vector3.zero, message, Color.white, 30);
        else Versus.Toast(team, message);
    }
}
