using UnityEngine;

// 파랑 편 전술. 봇의 판단은 TeamTactics 에 있고, 여기에는 사람이 직접 지휘할 때의 일만 둔다.
public class PlayerTacticsManager : TeamTactics
{
    public override void Initialize(TeamBot bot)
    {
        base.Initialize(bot);
        if (!brain.Driven) SyncStartingRally();
    }

    // 시작할 때 사람의 집결지를 상대와 가장 가까운 내 거점에 맞춘다.
    private void SyncStartingRally()
    {
        GameObject foe = GameObject.FindGameObjectWithTag("Enemy");
        Vector3 targetPos = foe != null ? foe.transform.position : Vector3.zero;
        BaseController best = null;
        float minDst = Mathf.Infinity;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(brain.myTeamTag) || !b.isConstructed) continue;
            float dst = Vector3.Distance(b.transform.position, targetPos);
            if (dst < minDst) { minDst = dst; best = b; }
        }
        if (best == null) return;
        currentFrontBase = best;
        frontLinePos = best.transform.position;
        if (TacticalCommandManager.I != null && ConstructionManager.I != null) SyncRallyPointToFront(best);
    }

    void SyncRallyPointToFront(BaseController baseCtrl)
    {
        int bestIndex = -1;
        float minDist = 5.0f;

        for (int i = 0; i < ConstructionManager.I.tacticalPoints.Count; i++)
        {
            Transform point = ConstructionManager.I.tacticalPoints[i];
            if (point == null) continue;

            float dist = Vector3.Distance(point.position, baseCtrl.transform.position);
            if (dist < minDist)
            {
                minDist = dist;
                bestIndex = i;
            }
        }

        if (bestIndex != -1)
        {
            TacticalCommandManager.I.SetRallyPointAt(baseCtrl.transform.position);
        }
    }

    private float manualOrderTimer = 0f;
    // 직접 지휘 중에는 총공격 상태일 때만 새로 나온 병력에게도 공격 명령을 이어 준다.
    public override void OnManualUpdate()
    {
        manualOrderTimer += Time.deltaTime;
        if (manualOrderTimer < 1f) return;
        manualOrderTimer = 0f;
        if (TacticalCommandManager.I != null && TacticalCommandManager.I.currentState == TacticalState.Attack)
            SendArmy();
    }

    public void OrderAllOutAttack()
    {
        if (TacticalCommandManager.I == null) return;
        RecordWave(0.3f); // 도중에 자동으로 바꿔도 후퇴 판단이 되도록 기록한다.
        TacticalCommandManager.I.SetState(TacticalState.Attack);
        SendArmy();
    }

    void SendArmy()
    {
        // 우리 본진에서 가장 가까운 적 기지부터 친다.
        BaseController target = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || b.CompareTag(brain.myTeamTag)) continue;
            if (target == null || b.transform.position.y < target.transform.position.y) target = b;
        }
        if (target == null) return;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.isDead || !unit.CompareTag(brain.myTeamTag) || unit.mate) continue;
            if (UnitKinds.IsWorker(unit.unitType) ||
                UnitKinds.IsFixed(unit.unitType)) continue;
            unit.SetStateToAttackMove(target.transform.position);
        }
    }
}
