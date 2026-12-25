using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// 경기 결과를 한 줄씩 기록한다(밸런스 확인용). F9로 내 편도 봇에게 맡겨 봇 대 봇으로 돌린다.
public class MatchLog : MonoBehaviour
{
    private bool written, auto, studied;

    public static string FilePath => Path.Combine(Application.persistentDataPath, "match_log.csv");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[MatchLog]", typeof(MatchLog));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || Versus.Active || Lab.Active) return; // 멀티 대전은 봇 기록과 도감에 남기지 않는다
        var bot = FindFirstObjectByType<PlayerBot>();

        if (Input.GetKeyDown(KeyCode.F9) && bot != null && !Spectator.Locked && !LaneMap.Team)
        {
            bot.autoPlay = !bot.autoPlay;
            if (UIManager.I != null) UIManager.I.ShowToast(bot.autoPlay ? "봇 대 봇: 켬" : "봇 대 봇: 끔");
        }
        if (bot != null && bot.autoPlay) auto = true;

        // 직접 싸운 판만 전략 도감에 남긴다. 봇에게 맡긴 판, 관전, 연습은 뺀다.
        if (!studied && game.IsGameOver && !auto && !Spectator.Locked && !Practice.Active && !LaneMap.Team) // 도감은 혼자 이긴 판만
        {
            studied = true;
            StrategyDex.Record(game.enemyRace, StrategyDirector.EnemyPlanName, game.PlayerWon);
            if (!Challenge.Active && !Modes.Active) Achievements.Strategist();
        }

        if (game.IsGameOver && Arena.Enabled) Forecast.Settle(game.PlayerWon); // 고른 것이 없으면 아무것도 안 한다

        if (written || !game.IsGameOver || Challenge.Active || Practice.Active || Modes.Active) return;
        written = true;
        try
        {
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, "\uFEFF시각,난이도,내 종족,내 조작,적 전략,승자,경기 초\n");
            string mine = (auto ? "봇:" + StrategyDirector.PlayerPlanName : "직접") + (LaneMap.Team ? " 2대2" : "");
            int seconds = SpawnManager.I != null ? (int)SpawnManager.I.MatchSeconds : 0;
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm},{Difficulty.Label},{game.playerRace},{mine}," +
                                         $"{StrategyDirector.EnemyPlanName},{(game.PlayerWon ? "나" : "적")},{seconds}\n");
            Debug.Log($"경기 기록: {FilePath}");
        }
        catch (IOException e) { Debug.LogWarning("경기 기록 실패: " + e.Message); }
    }
}
