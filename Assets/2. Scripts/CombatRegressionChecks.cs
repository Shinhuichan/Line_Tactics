#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run during Play Mode, before choosing a race. All fixtures are temporary.
internal static class CombatRegressionChecks
{
    private const string Menu = "Line Tactics/Run Combat Checks";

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
        var randomState = Random.state;
        int initialCount = UnitController.activeUnits.Count;
        var root = new GameObject("Temporary combat fixtures");
        var data = ScriptableObject.CreateInstance<UnitData>();
        int count = 0;
        void Check(bool result, string label)
        {
            if (!result) throw new System.InvalidOperationException("Combat check failed: " + label);
            count++;
        }

        T Create<T>(UnitType type, string team) where T : UnitAbility
        {
            var obj = new GameObject(type.ToString());
            obj.transform.SetParent(root.transform, false);
            obj.SetActive(false);
            var ability = obj.AddComponent<T>();
            var unit = obj.AddComponent<UnitController>();
            obj.SetActive(true);
            data.type = type;
            unit.Initialize(data, team);
            return ability;
        }

        try
        {
            root.transform.position = new Vector3(5000, 5000, 0);
            data.hp = 100f;
            data.attackDamage = 20f;
            data.attackCooldown = 1f;
            data.moveSpeed = 2f;
            var glutton = Create<GluttonyAbility>(UnitType.Gluttony, "Player");
            var archer = Create<ArcherAbility>(UnitType.Archer, "Enemy");
            var defender = archer.owner;
            defender.currentHP = 15f;
            defender.defense = 50f;
            defender.currentShield = 10f;
            glutton.OnAttack(defender.gameObject);
            Check(defender.currentShield == 0f && defender.currentHP == 15f, "exact shield absorption");
            Check(glutton.owner.maxHP == 100f, "shield prevents growth");
            glutton.OnAttack(defender.gameObject);
            Check(defender.currentHP == 5f && glutton.owner.maxHP == 100f, "armor prevents false kill");

            glutton.owner.AddDevouredHp(20f);
            glutton.owner.RecalculateStats();
            Check(glutton.owner.maxHP == 120f, "growth survives stat recalculation");
            data.type = UnitType.Gluttony;
            glutton.owner.Initialize(data, "Player");
            Check(glutton.owner.maxHP == 100f, "growth resets on reuse");

            archer.isCastingFire = true;
            defender.gameObject.SetActive(false);
            defender.gameObject.SetActive(true);
            Check(!archer.IsBusy, "interrupted fire arrow");
            var spear = Create<SpearmanAbility>(UnitType.Spearman, "Player");
            spear.isCasting = true;
            spear.gameObject.SetActive(false);
            spear.gameObject.SetActive(true);
            Check(!spear.IsBusy, "interrupted shockwave");

            var knight = Create<CavalryAbility>(UnitType.Cavalry, "Player");
            knight.isCharging = knight.hasAttacked = true;
            knight.owner.Initialize(data, "Player");
            Check(!knight.IsBusy && !knight.hasAttacked, "charge reset");

            var master = Create<NecromancerAbility>(UnitType.Necromancer, "Enemy");
            var skeleton = Create<SkeletonAbility>(UnitType.Skeleton, "Enemy");
            skeleton.SetMaster(master.owner);
            Check(skeleton.BelongsTo(master.owner), "master assigned");
            data.type = UnitType.Necromancer;
            master.owner.Initialize(data, "Enemy");
            Check(!skeleton.BelongsTo(master.owner), "recycled master rejected");
        }
        finally
        {
            root.SetActive(false);
            Object.Destroy(root);
            Object.Destroy(data);
            Random.state = randomState;
        }
        Check(UnitController.activeUnits.Count == initialCount, "temporary units removed");
        Debug.Log($"Line Tactics: {count} combat checks passed.");
    }
}
#endif
