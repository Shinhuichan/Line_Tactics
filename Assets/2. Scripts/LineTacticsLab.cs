#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class LineTacticsLab
{
    const string Scene = "Assets/1. Scenes/RTS.unity";
    const string Key = "LT.Lab.Request";
    [Serializable] class Record
    {
        public int seed, limit;
        public string player, enemy, status, winner, playerStrategy, enemyStrategy, detail;
        public float seconds;
    }

    static Record run;
    static GameManager game;
    static PlayerBot player;
    static EnemyBot enemy;
    static double deadline;
    static string error;

    static LineTacticsLab()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            var json = SessionState.GetString(Key, "");
            if (json == "") return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseString(Key);
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            run = JsonUtility.FromJson<Record>(json);
            error = null;
            game = null;
            deadline = EditorApplication.timeSinceStartup + run.limit + 90;
            Application.logMessageReceived += Observe;
            EditorApplication.update += Tick;
        };
    }

    [MenuItem("Line Tactics/Lab/Smoke match", true)]
    static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == Scene &&
        UnityEngine.SceneManagement.SceneManager.sceneCount == 1 &&
        !UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty;

    [MenuItem("Line Tactics/Lab/Smoke match")]
    static void Smoke() { if (Ready()) Begin(42, "Humanic", 600); }

    public static void Batch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
        EditorSceneManager.OpenScene(Scene);
        Begin(int.Parse(Environment.GetEnvironmentVariable("LT_SEED")),
            Environment.GetEnvironmentVariable("LT_PLAYER"),
            int.Parse(Environment.GetEnvironmentVariable("LT_LIMIT")));
    }

    static void Begin(int seed, string race, int limit)
    {
        if (limit < 30 || limit > 1800 || (race != "Humanic" && race != "Demonic"))
            throw new ArgumentException("Invalid match settings");
        SessionState.SetString(Key, JsonUtility.ToJson(new Record { seed = seed, player = race,
            enemy = race == "Humanic" ? "Demonic" : "Humanic", limit = limit }));
        EditorApplication.EnterPlaymode();
    }

    static void Observe(string message, string trace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            error = error ?? message;
    }

    static void Tick()
    {
        try
        {
            if (!EditorApplication.isPlaying) { Finish("error", "Stopped"); return; }
            if (error != null) { Finish("error", error); return; }
            if (EditorApplication.timeSinceStartup > deadline) { Finish("error", "Watchdog"); return; }
            if (ReferenceEquals(game, null))
            {
                game = UnityEngine.Object.FindFirstObjectByType<GameManager>();
                player = UnityEngine.Object.FindFirstObjectByType<PlayerBot>();
                enemy = UnityEngine.Object.FindFirstObjectByType<EnemyBot>();
                if (!game || game.isGameStarted || !player || !enemy || !player.enabled || !enemy.enabled ||
                    player.useDebugOverrides || enemy.useDebugOverrides ||
                    player.myTeamTag != "Player" || enemy.myTeamTag != "Enemy")
                    throw new InvalidOperationException("Expected fresh RTS scene with two standard BOTs");
                UnityEngine.Random.InitState(run.seed);
                game.SelectRaceAndStart(run.player);
                if (!game.isGameStarted || game.enemyRace.ToString() != run.enemy)
                    throw new InvalidOperationException("Race setup failed");
                return;
            }
            run.seconds = game.LabSeconds;
            if (run.seconds > 3 && (!player.Strategy || !enemy.Strategy ||
                player.gameTime <= 0 || enemy.gameTime <= 0))
                throw new InvalidOperationException("BOT initialization failed");
            if (player.Strategy) run.playerStrategy = player.Strategy.name;
            if (enemy.Strategy) run.enemyStrategy = enemy.Strategy.name;
            if (game.IsGameOver)
            {
                run.winner = game.LabPlayerWon ? run.player : run.enemy;
                Finish("completed");
            }
            else if (run.seconds >= run.limit) Finish("timeout");
        }
        catch (Exception e) { Finish("error", e.Message); }
    }

    static void Finish(string status, string detail = "")
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Observe;
        SessionState.EraseString(Key);
        run.status = status;
        run.detail = detail;
        var json = JsonUtility.ToJson(run);
        Debug.Log("LT_LAB " + json);
        if (Application.isBatchMode)
        {
            File.WriteAllText(Environment.GetEnvironmentVariable("LT_RESULT"), json);
            EditorApplication.Exit(status == "completed" ? 0 : 2);
        }
        else if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
#endif
