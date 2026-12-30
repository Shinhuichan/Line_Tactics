#if LT_BALANCE && !UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

// One process per game. Set team and seed before ConstructionManager.Awake.
[DefaultExecutionOrder(30000)]
public sealed class BalanceTrial : MonoBehaviour
{
    [Serializable] class Job
    {
        public int seed, limit, lane, otherLane;
        public bool team;
        public string left, right, mateLeft, mateRight, level;
    }
    [Serializable] class Side
    {
        public string race, mate, plan, matePlan;
        public int lane, kills, lostArmy, lostWorkers, iron, oil, outpostsBuilt, outpostsLost, works;
        public float damage, centerSeconds, towerSeconds, firstOutpost, peakPower;
        public Side(int i, UnitRace raceId)
        {
            race = raceId.ToString();
            var ally = TeamMate.Of(i == 0 ? "Player" : "Enemy");
            mate = LaneMap.Team && ally != null ? ally.Race.ToString() : "";
            matePlan = ally != null ? ally.PlanName : "";
            lane = i == 0 ? LaneMap.PlayerMain : LaneMap.EnemyMain;
            plan = i == 0 ? StrategyDirector.PlayerPlanName : StrategyDirector.EnemyPlanName;
            var s = MatchStats.Sides[i];
            kills = s.kills; lostArmy = s.lostArmy; lostWorkers = s.lostWorkers;
            iron = s.iron; oil = s.oil; outpostsBuilt = s.outpostsBuilt; outpostsLost = s.outpostsLost;
            works = s.works; damage = s.damage; centerSeconds = s.centerSeconds;
            towerSeconds = s.towerSeconds; firstOutpost = s.firstOutpost; peakPower = s.peakPower;
        }
    }
    [Serializable] class Result
    {
        public string status, winner, build, unity, level, error;
        public int seed, frames;
        public float seconds, scale, firstDamage;
        public bool team;
        public Side left, right;
    }
    static Job job;
    static string file, error;
    public static int Lane(bool enemy) => enemy ? job.otherLane : job.lane;
    bool started, done;
    int frames;
    float firstDamage = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        file = Environment.GetEnvironmentVariable("LT_RESULT");
        job = JsonUtility.FromJson<Job>(Environment.GetEnvironmentVariable("LT_JOB"));
        if (job == null || string.IsNullOrEmpty(file)) { Application.Quit(2); return; }
        Application.logMessageReceived += (message, stack, type) => {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                error ??= message;
        };
        LaneMap.Team = job.team;
        UnityEngine.Random.InitState(job.seed);
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Time.captureDeltaTime = 1f / 30f;
        new GameObject("[BalanceTrial]").AddComponent<BalanceTrial>();
    }

    static int Race(string name) => (int)Enum.Parse(typeof(UnitRace), name);
    void LateUpdate()
    {
        if (done) return;
        var game = GameManager.I;
        if (game == null || SpawnManager.I == null) return;
        if (!started)
        {
            if (Time.frameCount < 3) return;
            started = true;
            Arena.Enabled = true;
            Arena.MyRace = Race(job.left); Arena.EnemyRace = Race(job.right);
            Arena.Games = 1; Arena.Speed = 1f;
            for (int i = 0; i < 2; ++i)
            {
                Arena.Levels[i] = Arena.MateLevels[i] = (Difficulty.Level)Enum.Parse(typeof(Difficulty.Level), job.level);
                Arena.Plan[i] = Arena.MatePlan[i] = -1;
                Arena.MateRace[i] = job.team ? Race(i == 0 ? job.mateLeft : job.mateRight) : -1;
            }
            UnityEngine.Random.InitState(job.seed);
            var player = FindFirstObjectByType<PlayerBot>();
            if (player != null) player.autoPlay = true;
            LobbyUI.StartWatch();
            return;
        }
        frames++;
        float seconds = MatchStats.Now;
        if (firstDamage < 0f && MatchStats.Sides[0].damage + MatchStats.Sides[1].damage > 0f) firstDamage = seconds;
        if (frames > 10 && (!game.isGameStarted || !PlayerBot.AutoPlaying ||
            FindFirstObjectByType<EnemyBot>() == null || !Arena.Enabled || LaneMap.Team != job.team))
            error ??= "BOT or mode mismatch";
        if (!game.IsGameOver && seconds < job.limit && error == null) return;
        done = true;
        if (game.IsGameOver) MatchStats.Finish();
        var result = new Result {
            status = error != null ? "error" : game.IsGameOver ? "ok" : "timeout",
            winner = game.IsGameOver ? (game.PlayerWon ? "left" : "right") : "",
            seed = job.seed, seconds = seconds, firstDamage = this.firstDamage, frames = frames, team = LaneMap.Team,
            scale = LaneMap.ROAD_SCALE, level = Difficulty.Of(0).ToString(),
            build = Application.buildGUID, unity = Application.unityVersion, error = error,
            left = new Side(0, game.playerRace), right = new Side(1, game.enemyRace)
        };
        File.WriteAllText(file + ".tmp", JsonUtility.ToJson(result));
        File.Move(file + ".tmp", file);
        Application.Quit(0);
    }
}
#endif
