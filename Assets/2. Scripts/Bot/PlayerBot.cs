using UnityEngine;

// 파랑 편 봇. 판단은 TeamBot 에 있다. 평소에는 사람이 직접 지휘하고, autoPlay 를 켜면 빨강과 똑같이 움직인다.
public class PlayerBot : TeamBot
{
    [Tooltip("켜면 플레이어 쪽도 봇이 생산과 지휘를 합니다. 시험용입니다.")]
    public bool autoPlay = false;

    private static PlayerBot _instance;
    public static bool AutoPlaying => _instance != null && _instance.autoPlay;
    public static TacticalState playerState => AutoPlaying && _instance.tactics && !Versus.Puppet ? _instance.tactics.currentState : TacticalState.Defend;
    public static BaseController playerFrontLineBase => _instance && _instance.tactics ? _instance.tactics.currentFrontBase : null;
    public static Vector3 playerFrontLinePos => _instance && _instance.tactics ? _instance.tactics.frontLinePos : Vector3.zero;

    public override int Team => 0;
    public override UnitRace Race => GameManager.I.playerRace;
    public override int Iron => ResourceManager.I != null ? ResourceManager.I.currentIron : 0;
    public override int Oil => ResourceManager.I != null ? ResourceManager.I.currentOil : 0;
    public override TacticalState State => TacticalCommandManager.I != null ? TacticalCommandManager.I.currentState : TacticalState.Defend;
    public override void SetState(TacticalState state) { if (TacticalCommandManager.I != null) TacticalCommandManager.I.SetState(state); }
    public override bool CanPay(int iron, int oil) => ResourceManager.I != null && ResourceManager.I.CheckCost(iron, oil);
    public override bool Spawn(int unitId) => SpawnManager.I.TrySpawnPlayerUnit(unitId);
    public override bool BuildOutpost(ExpansionPolicy policy) => ConstructionManager.I.TryBuildPlayerOutpost(policy);
    public override bool Driven => autoPlay;

    public override void Retreat()
    {
        if (autoPlay && tactics != null) tactics.Retreat();
        else SetState(TacticalState.Defend);
    }

    void Awake()
    {
        _instance = this;
        myTeamTag = "Player";
        production = GetComponent<PlayerProductionManager>() ?? gameObject.AddComponent<PlayerProductionManager>();
        tactics = GetComponent<PlayerTacticsManager>() ?? gameObject.AddComponent<PlayerTacticsManager>();
        scout = GetComponent<PlayerScoutManager>() ?? gameObject.AddComponent<PlayerScoutManager>();
    }
}
