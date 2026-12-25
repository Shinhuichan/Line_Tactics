using UnityEngine;

// 할 일 표시: 대신 눌러 주지 않고, 놓치고 있는 것만 단추 위 작은 점으로 알린다. 설정에서 끈다.
public static class Todo
{
    public const float IDLE = 8f;     // 생산 예약이 이만큼 비어 있으면
    public const int LOOSE_ARMY = 10; // 분대에 들지 않은 병력이 이만큼이면
    private const string KEY = "lt.todo";

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(KEY, 1) == 1;
        set => PlayerPrefs.SetInt(KEY, value ? 1 : 0);
    }

    public static bool Production, Population, Research, Squads;
    private static float idleSince = -1f;

    public static void Reset()
    {
        Production = Population = Research = Squads = false;
        idleSince = -1f;
    }

    public static void Check()
    {
        bool playing = GameManager.I != null && GameManager.I.isGameStarted && !GameManager.I.IsGameOver;
        if (!playing || !Enabled || Spectator.Active || Practice.Active || Lab.Active || PlayerBot.AutoPlaying ||
            SpawnManager.I == null || ResourceManager.I == null) { Reset(); return; }

        int used = SpawnManager.I.UsedPopulation("Player"), cap = SpawnManager.I.PopulationCap("Player");
        Population = used >= cap;

        if (SpawnManager.I.Orders("Player").Count > 0 || Population || !CanProduce()) idleSince = -1f;
        else if (idleSince < 0f) idleSince = Time.time;
        Production = idleSince >= 0f && Time.time - idleSince >= IDLE;

        Research = false;
        var upgrades = UpgradeManager.I;
        if (upgrades != null)
        {
            bool busy = false, affordable = false;
            foreach (var u in upgrades.allUpgrades)
            {
                if (u == null || !u.isCommonUpgrade && u.raceRequirement != GameManager.I.playerRace) continue;
                if (upgrades.IsResearching(u, "Player")) busy = true;
                else if (upgrades.IsResearchable(u, "Player") && ResourceManager.I.CheckCost(u.ironCost, u.oilCost)) affordable = true;
            }
            Research = !busy && affordable;
        }

        int loose = 0;
        foreach (var u in UnitController.activeUnits)
            if (ArmySquads.IsArmy(u) && u.squadSlot < 0) loose++;
        Squads = loose >= LOOSE_ARMY;
    }

    // 지금 자원으로 뽑을 수 있는 병사가 있는가(일꾼 제외)
    private static bool CanProduce()
    {
        var list = SpawnManager.I.UnitsOf(GameManager.I.playerRace);
        if (list == null) return false;
        foreach (var d in list)
            if (d != null && !UnitKinds.IsWorker(d.type) && d.type != UnitType.Skeleton && ResourceManager.I.CheckCost(d.ironCost, d.oilCost))
                return true;
        return false;
    }
}
