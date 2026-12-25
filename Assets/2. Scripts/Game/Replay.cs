using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// 경기 다시 보기. 혼자 하거나 봇끼리 하는 판의 모습을 게임 시간 0.3초마다 담아 두었다가,
// 멀티 대전의 관전 화면처럼 그대로 그려 준다(계산은 다시 하지 않는다). 마지막 한 판만 남긴다.
public static class Replay
{
    public const float EVERY = 0.3f, STATS_EVERY = 5f, JUMP = 30f;
    private const float LONGEST = 3600f; // 한 시간이 넘는 판은 앞부분까지만
    private const int FORMAT = 2;
    public static readonly float[] Speeds = { 1f, 2f, 4f, 8f };

    private class Frame { public float at; public string snap, squads; }

    public struct Mark { public float at; public int team; }
    private static readonly List<Mark> none = new List<Mark>();
    public static List<Mark> Marks => saved != null ? saved.marks : none;

    private class Tape
    {
        public int player, enemy;
        public bool arena, won, lab;
        public string planPlayer = "", planEnemy = "";
        public readonly List<Frame> frames = new List<Frame>();
        public readonly List<Frame> stats = new List<Frame>();
        public readonly List<Mark> marks = new List<Mark>(); // 진행 막대에 표시할 큰 일
        public float Length => frames.Count > 0 ? frames[frames.Count - 1].at : 0f;
    }

    private static Tape recording, saved;
    private static bool looked;                 // 파일을 한 번 읽어 보았는가
    private static bool pending;                // 장면을 새로 부른 뒤 틀기 시작한다
    private static float startAt;
    private static int keepSpeed;
    private static float since, sinceStats, played;
    private static int index, statIndex;

    public static bool Playing { get; private set; }
    public static bool Paused { get; private set; }
    public static int Speed { get; private set; }
    public static float At { get; private set; }
    public static float Length => saved != null ? saved.Length : 0f;
    public static bool Won => saved != null && saved.won;
    public static bool ArenaTape => saved != null && saved.arena;
    public static bool LabTape => saved != null && saved.lab;
    // 자동 배속: 교전이 크면 느리게, 조용하면 빠르게
    public static bool Auto;
    private static AutoPace pace = new AutoPace();
    public static string Plan(int team) => saved == null ? "" : team == 0 ? saved.planPlayer : saved.planEnemy;

    public static bool Available
    {
        get
        {
            if (!looked) Load();
            return saved != null && saved.frames.Count > 10;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        recording = saved = null;
        looked = pending = Playing = false;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Playing = false;
        recording = null; // 끝까지 하지 않고 나간 판은 버리고, 지난 것을 그대로 둔다
        SceneManager.MoveGameObjectToScene(new GameObject("[Replay]", typeof(ReplayRunner)), scene);
    }

    // ───────── 틀기 ─────────
    public static void Play(float from = 0f)
    {
        if (!Available || GameManager.I == null) return;
        keepSpeed = Playing ? Speed : 0;
        pending = true;
        startAt = Mathf.Clamp(from, 0f, Mathf.Max(0f, Length - 5f));
        LobbyUI.Go(LobbyUI.Screens.Home);
        if (GameManager.I.isGameStarted) GameManager.I.RestartGame();
    }

    // 화면은 옮기지 않고 재생만 끝낸다.
    public static void Quit() => pending = Playing = false;

    public static void Stop()
    {
        Quit();
        LobbyUI.Go(LabTape ? LobbyUI.Screens.Lab : LobbyUI.Screens.Home);
        if (GameManager.I != null) GameManager.I.RestartGame();
    }

    public static void TogglePause()
    {
        Paused = !Paused;
        Signals.Raise(Paused ? Signals.Kind.Pause : Signals.Kind.Resume, Vector3.zero);
    }

    public static void SetSpeed(int value) { Speed = Mathf.Clamp(value, 0, Speeds.Length - 1); Paused = false; Auto = false; }

    // 앞으로는 바로 건너뛰고, 뒤로는 처음부터 다시 그려 그 자리까지 간다(부서진 광맥은 되돌릴 수 없어서).
    public static void Jump(float seconds)
    {
        if (!Playing) return;
        if (seconds < 0f || GameManager.I.IsGameOver) { Play(At + seconds); return; }
        At = Mathf.Min(At + seconds, Length);
        Show();
    }

    // 고른 시각으로. 앞이면 바로 건너뛰고 뒤면 처음부터 다시 그린다.
    public static void Seek(float at)
    {
        if (!Playing) { Play(at); return; }
        Jump(Mathf.Clamp(at, 0f, Length) - At);
    }

    private static void Begin()
    {
        pending = false;
        Arena.Enabled = Arena.Running = false;
        Challenge.Current = Practice.Current = -1;
        Modes.Current = Modes.Kind.None;
        NetMirror.Reset();
        NetSnapshot.Reset();
        Playing = true;
        Paused = false;
        Speed = keepSpeed; // 뒤로 감아 다시 시작해도 배속은 그대로
        At = startAt;
        index = statIndex = -1;
        Versus.AsViewer();
        pace = new AutoPace();
        GameManager.I.StartVersus((UnitRace)saved.player, (UnitRace)saved.enemy);
        if (saved.lab) Lab.Watch();
        Show();
    }

    // 지금 시각까지의 마지막 모습과 기록을 그린다. 한 장에 전부 담겨 있어 사이를 건너뛰어도 맞는다.
    private static void Show()
    {
        int next = index;
        while (next + 1 < saved.frames.Count && saved.frames[next + 1].at <= At) next++;
        if (next < 0) next = 0;
        if (next != index)
        {
            index = next;
            var frame = saved.frames[index];
            if (NetSnapshot.Read(frame.snap, false)) Versus.Seen();
            ReadSquads(frame.squads);
        }
        int stat = statIndex;
        while (stat + 1 < saved.stats.Count && saved.stats[stat + 1].at <= At) stat++;
        if (stat != statIndex && stat >= 0)
        {
            statIndex = stat;
            NetSnapshot.ReadStats(saved.stats[stat].snap, false);
        }
    }

    private static void TickPlay()
    {
        var game = GameManager.I;
        if (!game.isGameStarted || game.IsGameOver) return;
        if (!GameSettings.MenuOpen && !LobbyUI.Typing)
        {
            if (Input.GetKeyDown(KeyCode.Space)) TogglePause();
            if (Input.GetKeyDown(KeyCode.F10)) Auto = !Auto;
            if (Input.GetKeyDown(KeyCode.Tab)) SetSpeed((Speed + 1) % Speeds.Length);
            for (int i = 0; i < Speeds.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SetSpeed(i);
            if (Input.GetKeyDown(KeyCode.LeftBracket)) { Jump(-JUMP); return; }
            if (Input.GetKeyDown(KeyCode.RightBracket)) Jump(JUMP);
        }
        if (Auto && !Paused && !GameSettings.MenuOpen) Speed = System.Array.IndexOf(Speeds, pace.Next(Time.unscaledDeltaTime));
        Speed = Mathf.Max(0, Speed);
        Time.timeScale = Paused || GameSettings.MenuOpen ? 0f : Speeds[Speed];
        At += Time.deltaTime;
        Show();
        if (At < Length || index < saved.frames.Count - 1) return;
        NetSnapshot.ReadStats(saved.stats[saved.stats.Count - 1].snap, false);
        game.OnGameEnd(saved.won);
    }

    // ───────── 담기 ─────────
    private static void TickRecord()
    {
        var game = GameManager.I;
        if (!game.isGameStarted || Versus.Active || LaneMap.Team || Protect.Active || Lab.Waiting || SpawnManager.I == null || EnemyResourceManager.I == null) return;
        if (recording == null)
        {
            if (game.IsGameOver) return;
            recording = new Tape
            {
                player = (int)game.playerRace, enemy = (int)game.enemyRace, arena = Arena.Enabled, lab = Lab.Active,
                planPlayer = StrategyDirector.PlayerPlanName ?? "", planEnemy = StrategyDirector.EnemyPlanName ?? ""
            };
            NetSnapshot.Reset();
            NetSnapshot.Recording = true;
            since = sinceStats = played = 0f;
            Take(true);
            return;
        }
        if (game.IsGameOver)
        {
            if (!NetSnapshot.Recording) return;
            recording.won = game.PlayerWon;
            Take(true);
            NetSnapshot.Recording = false;
            foreach (var m in MatchStats.Timeline)
                if (!m.text.StartsWith("연구:")) recording.marks.Add(new Mark { at = m.at, team = m.team });
            saved = recording;
            looked = true;
            Save();
            return;
        }
        float step = Time.deltaTime;
        played += step;
        since += step;
        sinceStats += step;
        if (since < EVERY || played > LONGEST) return;
        since = 0f;
        bool stats = sinceStats >= STATS_EVERY;
        if (stats) sinceStats = 0f;
        Take(stats);
    }

    private static void Take(bool stats)
    {
        recording.frames.Add(new Frame { at = played, snap = NetSnapshot.Write(false), squads = recording.arena ? WriteSquads() : "" });
        if (stats) recording.stats.Add(new Frame { at = played, snap = NetSnapshot.WriteStats() });
    }

    // 봇 분대는 전장 상태에 실리지 않아 따로 적는다: "편.분대.수.할일.거점;..|번호:분대,.."
    private static string WriteSquads()
    {
        var text = new System.Text.StringBuilder();
        for (int team = 0; team < 2; team++)
            for (int i = 0; i < BotSquads.COUNT; i++)
            {
                var squad = BotSquads.Get(team, i);
                int place = squad.target != null ? NetPlace.Of(squad.target.transform.position) : -1;
                text.Append(squad.size).Append('.').Append((int)squad.task).Append('.').Append(place).Append(';');
            }
        text.Append('|');
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.botSquad >= 0) text.Append(u.netId).Append(':').Append(u.botSquad).Append(u.botTower ? "t" : "").Append(',');
        return text.ToString();
    }

    private static readonly Dictionary<int, string> squadOf = new Dictionary<int, string>();

    private static void ReadSquads(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var half = text.Split('|');
        if (half.Length != 2) return;
        var rows = half[0].Split(';');
        for (int k = 0; k < BotSquads.COUNT * 2 && k < rows.Length; k++)
        {
            var part = rows[k].Split('.');
            if (part.Length != 3 || !int.TryParse(part[0], out int size) || !int.TryParse(part[1], out int task) || !int.TryParse(part[2], out int place)) continue;
            var squad = BotSquads.Get(k / BotSquads.COUNT, k % BotSquads.COUNT);
            squad.size = size;
            squad.task = (BotSquads.Task)task;
            squad.target = place >= 0 ? NetPlace.Base(place) : null;
        }
        squadOf.Clear();
        foreach (var pair in half[1].Split(','))
        {
            int colon = pair.IndexOf(':');
            if (colon > 0 && int.TryParse(pair.Substring(0, colon), out int id)) squadOf[id] = pair.Substring(colon + 1);
        }
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null) continue;
            u.botSquad = -1;
            u.botTower = false;
            if (!squadOf.TryGetValue(u.netId, out var mark)) continue;
            u.botTower = mark.EndsWith("t");
            if (int.TryParse(mark.TrimEnd('t'), out int squad)) u.botSquad = squad;
        }
    }

    // ───────── 파일 ─────────
    private static string FilePath => Path.Combine(Application.persistentDataPath, "last_replay.txt");

    private static void Save()
    {
        try
        {
            using (var w = new StreamWriter(FilePath))
            {
                var t = saved;
                w.WriteLine($"LTREPLAY\t{FORMAT}\t{Application.version}\t{t.player}\t{t.enemy}\t{(t.arena ? 1 : 0)}\t{(t.won ? 1 : 0)}\t{t.planPlayer}\t{t.planEnemy}\t{(t.lab ? 1 : 0)}");
                foreach (var f in t.frames) w.WriteLine($"F\t{(int)(f.at * 1000f)}\t{f.snap}\t{f.squads}");
                foreach (var f in t.stats) w.WriteLine($"S\t{(int)(f.at * 1000f)}\t{f.snap}");
                foreach (var m in t.marks) w.WriteLine($"M\t{(int)(m.at * 1000f)}\t{m.team}");
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("다시 보기를 저장하지 못했습니다: " + e.Message); }
    }

    // 다른 판(버전)에서 남긴 것은 유닛과 연구의 번호가 달라질 수 있어 쓰지 않는다.
    private static void Load()
    {
        looked = true;
        try
        {
            if (!File.Exists(FilePath)) return;
            using (var r = new StreamReader(FilePath))
            {
                var head = (r.ReadLine() ?? "").Split('\t');
                if (head.Length != 10 || head[0] != "LTREPLAY" || head[1] != FORMAT.ToString() || head[2] != Application.version) return;
                if (!int.TryParse(head[3], out int player) || !int.TryParse(head[4], out int enemy)) return;
                var t = new Tape { player = player, enemy = enemy, arena = head[5] == "1", won = head[6] == "1", planPlayer = head[7], planEnemy = head[8], lab = head[9] == "1" };
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    var part = line.Split('\t');
                    if (part.Length < 3 || !int.TryParse(part[1], out int at)) continue;
                    if (part[0] == "M") { t.marks.Add(new Mark { at = at * 0.001f, team = part[2] == "1" ? 1 : 0 }); continue; }
                    var frame = new Frame { at = at * 0.001f, snap = part[2], squads = part.Length > 3 ? part[3] : "" };
                    (part[0] == "F" ? t.frames : t.stats).Add(frame);
                }
                if (t.frames.Count > 0 && t.stats.Count > 0) saved = t;
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("다시 보기를 읽지 못했습니다: " + e.Message); }
    }

    public static void Tick()
    {
        if (GameManager.I == null) return;
        if (pending && !GameManager.I.isGameStarted && SpawnManager.I != null) { Begin(); return; }
        if (Playing) TickPlay();
        else if (!pending) TickRecord();
    }
}

// 장면마다 하나. 다른 것보다 먼저 돌아 그 프레임의 모습을 맞춘다.
[DefaultExecutionOrder(-490)]
public class ReplayRunner : MonoBehaviour
{
    private void Update() => Replay.Tick();
}
