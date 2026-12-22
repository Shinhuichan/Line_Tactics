#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run before race selection. Inactive fixtures never register as scene singletons.
internal static class EconomyRegressionChecks
{
    private const string Menu = "Line Tactics/Run Economy Checks";

    [MenuItem(Menu, true)]
    private static bool Available()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "RTS") return false;
        var match = Object.FindFirstObjectByType<GameManager>();
        return match != null && !match.isGameStarted;
    }

    [MenuItem(Menu)]
    private static void Run()
    {
        if (!Available()) return;
        int count = 0;
        void Check(bool pass, string label)
        {
            if (!pass) throw new System.InvalidOperationException("Economy check failed: " + label);
            count++;
        }

        var fixture = new GameObject("Temporary economy checks");
        fixture.SetActive(false);
        var research = ScriptableObject.CreateInstance<UpgradeData>();
        try
        {
            var player = fixture.AddComponent<ResourceManager>();
            var enemy = fixture.AddComponent<EnemyResourceManager>();
            player.maxIron = enemy.maxIron = 100;
            player.currentIron = enemy.currentIron = 98;
            player.maxOil = enemy.maxOil = 50;
            player.currentOil = enemy.currentOil = 5;
            Check(player.Deposit(ResourceType.Iron, 15) == 2, "player partial deposit");
            Check(enemy.Deposit(ResourceType.Iron, 15) == 2, "enemy partial deposit");
            Check(player.Deposit(ResourceType.Iron, 13) == 0 && enemy.Deposit(ResourceType.Iron, 13) == 0,
                "full warehouse");
            player.SpendResource(20, 0);
            enemy.SpendResource(20, 0);
            Check(player.Deposit(ResourceType.Iron, 13) == 13 && enemy.Deposit(ResourceType.Iron, 13) == 13,
                "retry remaining cargo");
            Check(player.currentIron == 93 && enemy.currentIron == 93, "iron conserved");
            Check(player.Deposit(ResourceType.Oil, 100) == 45 && enemy.Deposit(ResourceType.Oil, 100) == 45,
                "independent oil limit");
            player.SpendResource(-1, 1);
            enemy.SpendResource(1, -1);
            Check(player.currentIron == 93 && enemy.currentIron == 93 &&
                player.currentOil == 50 && enemy.currentOil == 50, "negative cost rejected");
            player.SpendResource(94, 1);
            enemy.SpendResource(1, 51);
            Check(player.currentIron == 93 && enemy.currentIron == 93 &&
                player.currentOil == 50 && enemy.currentOil == 50, "no partial payment");

            var mine = fixture.AddComponent<ResourceNode>();
            mine.currentAmount = 10;
            Check(mine.Harvest(-5) == 0 && mine.currentAmount == 10, "negative mining");
            Check(mine.Harvest(3) == 3 && mine.currentAmount == 7, "single harvest");
            var unit = fixture.AddComponent<UnitController>();
            unit.unitType = UnitType.Archer;
            unit.currentHP = 100;
            unit.attackDamage = 20;
            unit.attackCooldown = 2;
            Check(Mathf.Approximately(BotCombatPower.Evaluate(unit), 35f), "combat power");
            unit.unitType = UnitType.Slave;
            Check(BotCombatPower.Evaluate(unit) == 0f, "worker excluded");
            unit.unitType = UnitType.BaseArcher;
            Check(BotCombatPower.Evaluate(unit) == 0f, "static defense excluded");

            var worker = fixture.AddComponent<WorkerAbility>();
            worker.owner = unit;
            foreach (var job in new[] { WorkerState.Building, WorkerState.Repairing })
            {
                worker.currentState = job;
                worker.SetStateToMine(ResourceType.Oil);
                Check(worker.currentState == job, "mining cannot interrupt " + job);
                worker.SetStateToAttack();
                Check(worker.currentState == job, "attack cannot interrupt " + job);
            }

            var upgrades = Object.FindFirstObjectByType<UpgradeManager>();
            Check(upgrades != null && upgrades.allUpgrades != null, "scene research catalog");
            research.id = "temporary_unregistered";
            research.isCommonUpgrade = true;
            Check(!upgrades.IsResearchable(research, "Player") && !upgrades.IsResearchable(research, "Enemy"),
                "unregistered research rejected");
            Check(!upgrades.TryPurchaseUpgrade(research, "Player"), "no purchase before match");
            foreach (var item in upgrades.allUpgrades)
            {
                Check(item != null && !string.IsNullOrWhiteSpace(item.id), "missing research id");
                Check(!upgrades.allUpgrades.Exists(other => other != null && other != item && other.id == item.id &&
                    (other.isCommonUpgrade || item.isCommonUpgrade || other.raceRequirement == item.raceRequirement)),
                    "ambiguous research id " + item.id);
                Check(item.preRequisites == null || item.preRequisites.TrueForAll(req =>
                    req != null && req != item && upgrades.allUpgrades.Contains(req)), "prerequisites " + item.id);
            }
        }
        finally
        {
            Object.Destroy(fixture);
            Object.Destroy(research);
        }
        Debug.Log($"Line Tactics: {count} economy checks passed.");
    }
}
#endif
