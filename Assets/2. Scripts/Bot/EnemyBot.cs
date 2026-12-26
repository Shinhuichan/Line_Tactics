using UnityEngine;

// 빨강 편 봇. 판단은 TeamBot 에 있다.
public class EnemyBot : TeamBot
{
    private static EnemyBot _instance;

    public static TacticalState enemyState => (_instance && _instance.tactics && !Versus.Puppet && !Versus.Human("Enemy")) ? _instance.tactics.currentState : TacticalState.Defend;
    public static BaseController enemyFrontLineBase => (_instance && _instance.tactics) ? _instance.tactics.currentFrontBase : null;
    public static Vector3 enemyFrontLinePos => (_instance && _instance.tactics) ? _instance.tactics.frontLinePos : Vector3.zero;

    public override int Team => 1;
    public override UnitRace Race => GameManager.I.enemyRace;
    public override int Iron => EnemyResourceManager.I != null ? EnemyResourceManager.I.currentIron : 0;
    public override int Oil => EnemyResourceManager.I != null ? EnemyResourceManager.I.currentOil : 0;
    public override TacticalState State => EnemyCommandManager.I != null ? EnemyCommandManager.I.currentState : TacticalState.Defend;
    public override void SetState(TacticalState state) { if (EnemyCommandManager.I != null) EnemyCommandManager.I.SetState(state); }
    public override bool CanPay(int iron, int oil) => EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(iron, oil);
    public override bool Spawn(int unitId) => SpawnManager.I.TrySpawnEnemyUnit(unitId);
    public override bool BuildOutpost(ExpansionPolicy policy) => ConstructionManager.I.TryBuildEnemyOutpost(policy);
    // 상대가 사람이면 일꾼도 그 사람이 직접 옮긴다.
    protected override bool Absent => Versus.Human(myTeamTag);

    void Awake()
    {
        _instance = this;
        myTeamTag = "Enemy";
        production = GetComponent<EnemyProductionManager>();
        tactics = GetComponent<EnemyTacticsManager>();
        scout = GetComponent<EnemyScoutManager>();

        if (EnemyCommandManager.I == null && GetComponent<EnemyCommandManager>() == null)
            gameObject.AddComponent<EnemyCommandManager>();
    }
}
