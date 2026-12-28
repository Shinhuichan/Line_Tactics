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
    static int frames;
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
            game = null; frames = 0;
            deadline = EditorApplication.timeSinceStartup + run.limit + 90;
            Application.logMessageReceived += Observe;
            EditorApplication.update += Tick;
        };
    }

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
                if (Time.frameCount < 5 || ++frames < 3) return;
                game = UnityEngine.Object.FindFirstObjectByType<GameManager>();
                if (!game || game.isGameStarted || Lab.Active || Versus.Active || RecordUpload.Enabled)
                    throw new InvalidOperationException("Need fresh offline RTS scene with record upload disabled");
                LobbyUI.Go(LobbyUI.Screens.Watch);
                if (LaneMap.Team) throw new InvalidOperationException("Expected 1v1");
                Arena.MyRace = run.player == "Humanic" ? 0 : 1;
                Arena.EnemyRace = 1 - Arena.MyRace;
                Arena.Plan[0] = Arena.Plan[1] = -1;
                Arena.Levels[0] = Arena.Levels[1] = Difficulty.Level.Normal;
                Arena.Games = 1;
                Arena.Speed = 4f;
                UnityEngine.Random.InitState(run.seed);
                LobbyUI.StartWatch();
                if (!game.isGameStarted || !Arena.Enabled || game.playerRace.ToString() != run.player ||
                    game.enemyRace.ToString() != run.enemy)
                    throw new InvalidOperationException("Race setup failed");
                return;
            }
            if (SpawnManager.I == null) throw new InvalidOperationException("Missing SpawnManager");
            run.seconds = SpawnManager.I.MatchSeconds;
            if (run.seconds > 5 || game.IsGameOver)
            {
                if (!player) player = UnityEngine.Object.FindFirstObjectByType<PlayerBot>();
                if (!player || !player.autoPlay)
                    throw new InvalidOperationException("Player BOT inactive");
                run.playerStrategy = StrategyDirector.PlayerPlanName;
                run.enemyStrategy = StrategyDirector.EnemyPlanName;
            }
            if (game.IsGameOver)
            {
                run.winner = game.PlayerWon ? run.player : run.enemy;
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
