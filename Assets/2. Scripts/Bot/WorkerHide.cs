using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 지켜 줄 병력이 하나도 없이 밀리는 거점은 버티기를 걸어 일꾼을 숨긴다(보통·어려움 BOT).
// 사람이 누르는 버티기와 같은 것을 쓰고, 유닛의 행동은 바꾸지 않는다. 적이 물러가면 푼다.
public static class WorkerHide
{
    private const float NEAR = 10f;
    private static readonly HashSet<BaseController> hidden = new HashSet<BaseController>();

    public static void Reset() => hidden.Clear();

    private static float Power(UnitController u) => u.currentHP * 0.1f + u.attackDamage;

    public static bool Wants(int team, BaseController b)
    {
        if (Difficulty.Of(team) == Difficulty.Level.Easy || !b.isConstructed) return false;
        if (!WorkerShelter.Pushed(b)) { hidden.Remove(b); return false; }
        if (hidden.Contains(b)) return true;
        float army = 0f, theirs = 0f;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.IsStaticUnit || UnitKinds.IsWorker(u.unitType) ||
                (u.transform.position - b.transform.position).sqrMagnitude >= NEAR * NEAR) continue;
            if (u.CompareTag(b.tag)) army += Power(u);
            else if (!u.isDecoy) theirs += Power(u);
        }
        army += b.garrisonedUnits.Where(u => u != null && !UnitKinds.IsWorker(u.unitType)).Sum(u => Power(u));
        float workers = b.assignedWorkers.Where(w => w != null && w.owner != null && !w.owner.isDead).Sum(w => Power(w.owner));
        if (army > 0f || theirs <= workers) return false;
        hidden.Add(b);
        return true;
    }
}
