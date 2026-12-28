using System.Collections.Generic;
using UnityEngine;

// 양 팀 공통 일꾼 방어 규칙.
// 거점이 밀리면 일꾼은 달아나지 않고 거점 근처에서 맞서 싸우고, 위험이 지나가면 하던 일로 돌아간다.
// 명령이 먼저다: 버티기를 건 거점의 일꾼은 안으로 숨고, 싸우는 일꾼에게 다른 일을 시키면 그 일을 한다.
public static class WorkerShelter
{
    private const float NEAR = 10f, CLEAR = 13f, LEASH = 10f;
    private static readonly HashSet<BaseController> pushed = new HashSet<BaseController>();
    private static float timer;

    public static void Reset() { pushed.Clear(); timer = 0f; }
    public static bool Pushed(BaseController b) => pushed.Contains(b);

    private static float Power(UnitController u) => u.currentHP * 0.1f + u.attackDamage;

    private static bool Fighter(UnitController u) =>
        u != null && !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType);

    private static float EnemyPower(BaseController b, float range)
    {
        float sum = 0f;
        foreach (var u in UnitController.activeUnits)
            if (Fighter(u) && !u.CompareTag(b.tag) && (u.transform.position - b.transform.position).sqrMagnitude < range * range) sum += Power(u);
        return sum;
    }

    private static float OwnPower(BaseController b)
    {
        float sum = 0f;
        foreach (var u in UnitController.activeUnits)
            if (Fighter(u) && u.CompareTag(b.tag) && (u.transform.position - b.transform.position).sqrMagnitude < NEAR * NEAR) sum += Power(u);
        foreach (var u in b.garrisonedUnits)
            if (Fighter(u)) sum += Power(u);
        return sum;
    }

    // 이 거점이 버티기 중인가: 병력이 들어가 있거나, 플레이어가 버티기를 건 거점
    public static bool Holding(BaseController b)
    {
        foreach (var u in b.garrisonedUnits)
            if (Fighter(u)) return true;
        if (LaneHold.IsHeld(b)) return true;
        string team = b.CompareTag("Enemy") ? "Enemy" : "Player";
        if (!Versus.Human(team) && team == "Enemy") return false;
        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            var slot = ArmySquads.Get(i, team);
            if (slot.order == ArmySquads.Order.Hold && slot.target == b) return true;
        }
        return false;
    }

    public static void Tick()
    {
        timer += Time.deltaTime;
        if (timer < 0.5f) return;
        timer = 0f;

        pushed.RemoveWhere(b => b == null);
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed) continue;
            // 적이 더 강하면 밀리는 것. 한번 밀리면 적이 물러가거나 아군이 확실히 앞설 때까지 유지한다.
            if (pushed.Contains(b))
            {
                float enemy = EnemyPower(b, CLEAR);
                if (enemy <= 0f || OwnPower(b) > enemy * 1.3f) pushed.Remove(b);
            }
            else
            {
                float enemy = EnemyPower(b, NEAR);
                if (enemy > 0f && enemy > OwnPower(b)) pushed.Add(b);
            }
        }

        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed) continue;
            bool losing = pushed.Contains(b), holding = !(b.CompareTag("Player") && TeamMate.Owns(b)) && Holding(b); // 내 버티기 명령은 아군 일꾼에게 닿지 않는다

            foreach (var w in b.assignedWorkers.ToArray())
            {
                if (w == null || w.owner == null || w.owner.isDead) continue;
                if (w.currentState == WorkerState.Building) continue;
                if (holding)
                {
                    w.StandDown(!losing);
                    w.shelter = b;
                    continue;
                }
                w.shelter = null;
                if (!w.gameObject.activeSelf) b.ReleaseWhere(u => u == w.owner);
                if (losing && Foe(b, w.owner) != null) w.Defend(b);
                else w.StandDown(!losing);
            }
        }
    }

    // 일꾼이 맞설 적: 거점 근처에서 일꾼이 때릴 수 있는 가장 가까운 적. 공중 적에게는 덤비지 않는다.
    public static UnitController Foe(BaseController b, UnitController worker)
    {
        UnitController best = null;
        float near = float.MaxValue;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.IsStaticUnit || u.CompareTag(b.tag) || !worker.CanHit(u) ||
                (u.transform.position - b.transform.position).sqrMagnitude >= LEASH * LEASH) continue;
            float d = (u.transform.position - worker.transform.position).sqrMagnitude;
            if (d < near) { near = d; best = u; }
        }
        return best;
    }
}
