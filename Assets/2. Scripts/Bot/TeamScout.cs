using UnityEngine;
using System.Collections.Generic;

// 두 편 봇의 정찰
public abstract class TeamScout : MonoBehaviour
{
    private TeamBot brain;
    private string Foe => brain.Team == 0 ? "Enemy" : "Player";

    [Header("상대 정보")]
    public float enemyTotalPower = 0f;
    public int enemyUnitCount = 0;
    public int enemyBaseCount = 0;
    public Vector3 primaryTargetPos;

    [Header("내 정보 (AI)")]
    public int myBaseCount = 0; 

    private float scanTimer = 0f;
    private const float SCAN_INTERVAL = 1.0f;

    public void Initialize(TeamBot bot)
    {
        this.brain = bot;
    }

    public void OnUpdate()
    {
        scanTimer += Time.deltaTime;
        if (scanTimer >= SCAN_INTERVAL)
        {
            scanTimer = 0f;
            AnalyzeBattlefield();
        }
    }

    void AnalyzeBattlefield()
    {
        ResetData();

        // 1. 유닛 분석. 전투력은 안개 속에서 본 병력만 센다.
        float myAir = ArmyPower.Air(brain.myTeamTag);
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.CompareTag(Foe) && !unit.isDead)
            {
                enemyUnitCount++;
                if (ArmyPower.Counts(unit) && FogOfWar.Remembers(brain.Team, unit)) enemyTotalPower += ArmyPower.Of(unit, myAir);
            }
        }

        // 2. 기지 분석
        bool judged = AttackJudge.Uses(brain.Team);
        if (judged)
        {
            AttackJudge.Observe(brain.Team);
            enemyTotalPower = AttackJudge.Known(brain.Team);
        }
        BaseController[] allBases = FindObjectsByType<BaseController>(FindObjectsSortMode.None);
        
        Vector3 myMainBasePos = transform.position; // 봇 위치
        // 본 거점만 목표로 하고, 거리는 전선(없으면 왕성)에서 잰다.
        if (judged && (AttackJudge.Parts & 8) != 0)
        {
            var from = brain.tactics != null ? brain.tactics.currentFrontBase : null;
            if (from == null) from = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag(brain.myTeamTag));
            if (from != null) myMainBasePos = from.transform.position;
        }
        float minDist = Mathf.Infinity;
        BaseController mainTarget = null;

        foreach (var baseCtrl in allBases)
        {
            if (baseCtrl.CompareTag(brain.myTeamTag))
            {
                myBaseCount++;
            }
            else if (baseCtrl.CompareTag(Foe) && (!judged || (AttackJudge.Parts & 8) == 0 || FogOfWar.Knows(brain.Team, baseCtrl)))
            {
                enemyBaseCount++;
                float d = Vector3.Distance(myMainBasePos, baseCtrl.transform.position);
                if (d < minDist)
                {
                    minDist = d;
                    mainTarget = baseCtrl;
                }
            }
        }

        // 타겟 설정
        if (mainTarget != null)
        {
            primaryTargetPos = mainTarget.transform.position;
        }
        else
        {
            UnitController closestUnit = GetNearestEnemyUnit(myMainBasePos);
            if (closestUnit != null) primaryTargetPos = closestUnit.transform.position;
        }
    }

    UnitController GetNearestEnemyUnit(Vector3 fromPos)
    {
        UnitController nearest = null;
        float minDst = Mathf.Infinity;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit.CompareTag(Foe) && !unit.isDead)
            {
                float d = Vector3.Distance(fromPos, unit.transform.position);
                if (d < minDst)
                {
                    minDst = d;
                    nearest = unit;
                }
            }
        }
        return nearest;
    }

    void ResetData()
    {
        enemyTotalPower = 0f;
        enemyUnitCount = 0;
        enemyBaseCount = 0;
        myBaseCount = 0; 
    }
}