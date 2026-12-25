using System.Collections.Generic;
using UnityEngine;

// 양 팀 봇 일꾼 배분. 거점의 자원이 바닥나면 남은 자원으로 돌리고, 팀 전체의 철재·기름 인원 비율은 지킨다.
// 둘 다 바닥난 거점의 일꾼은 자원이 남은 가까운 거점으로 옮긴다.
public static class WorkerBalance
{
    private static readonly float[] next = new float[2];

    public static void Run(string team)
    {
        int index = team == "Enemy" ? 1 : 0;
        if (SpawnManager.I == null) return;
        float now = SpawnManager.I.MatchSeconds;
        if (now < next[index] && next[index] - now < 10f) return;
        next[index] = now + 3f;

        var iron = new Dictionary<BaseController, bool>();
        var oil = new Dictionary<BaseController, bool>();
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || TeamMate.Owns(b) || !b.CompareTag(team)) continue;
            iron[b] = b.HasIronNear;
            oil[b] = b.HasOilNear;
        }

        var workers = new List<WorkerAbility>();
        int wantOil = 0;
        foreach (var b in iron.Keys)
            foreach (var w in b.assignedWorkers)
            {
                if (w == null || w.owner == null || w.owner.isDead || !w.gameObject.activeSelf || w.shelter != null || w.evacuatedFrom != null ||
                    w.currentState == WorkerState.Building || w.currentState == WorkerState.Repairing || w.currentState == WorkerState.Attack) continue;
                workers.Add(w);
                if (w.targetResourceType == ResourceType.Oil) wantOil++;
            }

        // 창고가 가득 찬 쪽은 더 캐도 버려지므로 다른 쪽에 사람을 보낸다.
        bool enemy = index == 1;
        bool oilFull = enemy ? EnemyResourceManager.I != null && EnemyResourceManager.I.currentOil >= EnemyResourceManager.I.maxOil
                             : ResourceManager.I != null && ResourceManager.I.currentOil >= ResourceManager.I.maxOil;
        if (oilFull) wantOil = 0;

        var plan = new Dictionary<WorkerAbility, ResourceType>();
        int haveOil = 0;
        foreach (var w in workers)
        {
            var home = w.assignedBase;
            if (home == null || !iron.ContainsKey(home)) continue;
            if (!iron[home] && !oil[home])
            {
                // 다 캔 거점: 자원이 남은 가장 가까운 거점으로
                BaseController best = null;
                foreach (var b in iron.Keys)
                    if ((iron[b] || oil[b]) && (best == null || (b.transform.position - home.transform.position).sqrMagnitude <
                                                                 (best.transform.position - home.transform.position).sqrMagnitude)) best = b;
                if (best == null) continue;
                w.TransferBase(best);
                home = best;
            }
            var type = w.targetResourceType;
            if (type == ResourceType.Iron && !iron[home]) type = ResourceType.Oil;
            else if (type == ResourceType.Oil && !oil[home]) type = ResourceType.Iron;
            plan[w] = type;
            if (type == ResourceType.Oil) haveOil++;
        }

        // 한쪽이 바닥나 바뀐 만큼, 둘 다 남은 거점에서 반대로 돌려 비율을 맞춘다.
        foreach (var w in workers)
        {
            if (!plan.TryGetValue(w, out var type) || !iron[w.assignedBase] || !oil[w.assignedBase]) continue;
            if (haveOil > wantOil && type == ResourceType.Oil) { plan[w] = ResourceType.Iron; haveOil--; }
            else if (haveOil < wantOil && type == ResourceType.Iron) { plan[w] = ResourceType.Oil; haveOil++; }
        }

        foreach (var pair in plan)
            if (pair.Key.targetResourceType != pair.Value || pair.Key.currentState == WorkerState.Idle) pair.Key.SetStateToMine(pair.Value);
    }
}
