using UnityEngine;

public enum Difficulty { Easy, Normal, Hard }
public enum ProductionMode { Strategy, CustomMix, Manual }

// 플레이어가 고른 경기 설정. 재시작해도 남고, PlayerPrefs로 다음 실행에도 유지된다.
public static class MatchSettings
{
    public static ProductionMode production = ProductionMode.Strategy;
    public static bool autoTactics = true;
    public static bool autoWorkers = true;
    public static Difficulty difficulty = Difficulty.Normal;
    public static int strategyIndex = -1; // -1 = 무작위

    public static readonly int[] mixWeights = new int[256]; // UnitType별 목표 비율 (0~5)

    public static float EnemyIncomeMultiplier =>
        difficulty == Difficulty.Easy ? 0.75f : difficulty == Difficulty.Hard ? 1.35f : 1f;

    public static void Load()
    {
        production = (ProductionMode)PlayerPrefs.GetInt("lt.production", 0);
        autoTactics = PlayerPrefs.GetInt("lt.autoTactics", 1) == 1;
        autoWorkers = PlayerPrefs.GetInt("lt.autoWorkers", 1) == 1;
        difficulty = (Difficulty)PlayerPrefs.GetInt("lt.difficulty", 1);
        for (int i = 0; i < mixWeights.Length; i++) mixWeights[i] = PlayerPrefs.GetInt("lt.mix." + i, 0);
    }

    public static void Save()
    {
        PlayerPrefs.SetInt("lt.production", (int)production);
        PlayerPrefs.SetInt("lt.autoTactics", autoTactics ? 1 : 0);
        PlayerPrefs.SetInt("lt.autoWorkers", autoWorkers ? 1 : 0);
        PlayerPrefs.SetInt("lt.difficulty", (int)difficulty);
        for (int i = 0; i < mixWeights.Length; i++)
            if (mixWeights[i] > 0 || PlayerPrefs.HasKey("lt.mix." + i)) PlayerPrefs.SetInt("lt.mix." + i, mixWeights[i]);
        PlayerPrefs.Save();
    }
}
