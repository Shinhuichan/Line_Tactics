using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// 1대1 멀티 대전의 진행: 누가 어느 자리에 있는지, 명령을 어디로 보낼지, 일시정지, 끊김, 끝.
// 방장 PC(Host)가 모든 계산을 한다. 상대(Guest)와 관전자(Watcher)의 PC는 받은 상태를 그리기만 한다(Puppet).
// 상대 PC에서는 편이 뒤바뀌어 자기가 "Player"로 보이므로, 혼자 할 때의 화면을 그대로 쓴다.
public static partial class Versus
{
    public enum Side { None, Host, Guest, Watcher }
    public static Side Me { get; private set; }
    public static NetRoom Room;

    public static bool Active => Me != Side.None;
    public static bool Hosting => Me == Side.Host;
    public static bool Puppet => Me == Side.Guest || Me == Side.Watcher;
    public static bool Watching => Me == Side.Watcher;
    // 방장이 관전석에 앉아 경기를 돌린다. 화면은 관전이지만 계산은 이 PC의 것을 그대로 본다.
    private static bool refereeing;
    public static bool Refereeing => Me == Side.Host && refereeing;
    public static bool Onlooker => Watching || Refereeing;                 // 어느 쪽도 지휘하지 않는 화면
    public static bool BotPlayer => Refereeing && !Seats.Human[0];         // 방장 편 자리를 BOT이 지휘한다
    private static int mySeat; // 0 = 방장, 1~3 = 들어온 사람(Seats), -1 = 관전
    // 이 화면이 방장의 상대 편인가. 그러면 편과 앞뒤가 뒤바뀌어 보인다.
    public static bool Flipped => Me == Side.Guest && mySeat % 2 == 1;
    // 방장 PC에서: 상대 편의 대표가 사람인가. 아니면 BOT이 지휘한다.
    public static bool RivalHuman => Hosting && Seats.Human[1];

    // 다시 보기(Game/Replay.cs): 방 없이 관전 화면처럼 그린다.
    public static void AsViewer()
    {
        Me = Side.Watcher;
        Room = null;
        Received = Voided = false;
        PausedBy = -1;
        WaitTime = PauseTime = lostFor = 0f;
        Ending = Cause.Razed;
    }
    public static void Seen() => Received = true;

    // 그 편을 사람이 지휘하는가
    public static bool Human(string team) => team == "Enemy" ? RivalHuman : !PlayerBot.AutoPlaying;

    // ───────── 명령 ─────────
    // 상대 PC에서는 명령을 방장에게 보내고 true를 돌려준다. 그러면 자기 화면에서는 아무것도 바꾸지 않는다.
    public static bool Relay(NetCommand.Kind kind, int number = 0, int extra = 0, string id = "")
    {
        if (!Puppet) return false;
        if (Me == Side.Guest && Room != null && Room.Alive && !Over) Room.ToHost("CMD " + NetCommand.Of(kind, number, extra, id).Encode());
        return true;
    }

    // 명령이 받아들여졌다는 소리와 깃발을 그 명령을 내린 사람에게만 낸다.
    public static void Cue(string team, Signals.Kind kind, Vector3 at, Vector3? from = null)
    {
        int seat = SeatFor(team);
        if (seat == 0 && !Refereeing) { Signals.Raise(kind, at, from); return; }
        if (!Hosting || Room == null) return;
        float flip = seat % 2 == 1 ? -1f : 1f;
        string line = $"CUE {(int)kind} {Num(at.x)} {Num(at.y * flip)}";
        if (from.HasValue) line += $" {Num(from.Value.x)} {Num(from.Value.y * flip)}";
        Room.ToSeat(seat, line, true);
    }

    // 사람 팀원의 일을 처리하는 중이면 그 자리, 아니면 그 편의 대표
    private static int SeatFor(string team) => Seats.Acting >= 0 ? Seats.Acting : Seats.Captain(team);

    public static void Toast(string team, string message)
    {
        ToastSeat(SeatFor(team), message);
    }

    private static void ToastSeat(int seat, string message)
    {
        if (seat == 0 && !Refereeing) { if (UIManager.I != null) UIManager.I.ShowToast(message); return; }
        if (Hosting && Room != null) Room.ToSeat(seat, "TOAST " + Convert.ToBase64String(Encoding.UTF8.GetBytes(message)), true);
    }

    private static string Num(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static float Num(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

    // ───────── 모두 로딩 후 시작 ─────────
    // 모든 선수가 전장을 다 열 때까지 true. 그동안 시간이 멈추고 명령을 받지 않는다.
    public static bool Loading { get; private set; }
    public static float LoadLimit = 20f;   // 이만큼 기다려도 안 되면 그대로 시작한다(초)
    private static float loadingFor;
    private static bool reportedLoaded;

    // 방장: 끊겼다 돌아온 자리에 지금 경기를 다시 알린다.
    private static void Restart(int seat)
    {
        Room.ToSeat(seat, StartLine(seat));
        if (!Loading) Room.ToSeat(seat, "GO");
    }

    private static void TickLoading(float dt)
    {
        if (!Loading) return;
        loadingFor += dt;
        if (Hosting)
        {
            if (!Room.AllLoaded && loadingFor < LoadLimit) return;
            Loading = false;
            Room.ToPlayers("GO");
            return;
        }
        if (!reportedLoaded) { reportedLoaded = true; Room.ToHost("LOADED"); }
        if (loadingFor >= LoadLimit + 5f) Loading = false;
    }

    // ───────── 프로필 아이콘 ─────────
    // 화면 기준의 편("Player"가 내 편)과 자리의 아이콘 id. 사람이 아니거나 모르면 null
    public static string IconOf(string team, bool mate)
    {
        if (Room == null) return null;
        // 관전과 방장 화면에서 "Player"는 방장 편, 상대 편 참가자의 화면에서는 자기 편이다.
        int side = team == "Enemy" ? 1 : 0;
        if (Flipped) side = 1 - side;
        // 팀원 자리에 앉은 사람의 화면에서는 우리 편 두 자리가 바뀌어 있다.
        if (Me == Side.Guest && Seats.IsMate(mySeat) && side == mySeat % 2) mate = !mate;
        string id = Room.IconOf(side + (mate ? 2 : 0));
        return id.Length > 0 ? id : null;
    }

    // ───────── 핑 ─────────
    // 이 화면의 사람이 앉은 자리
    public static int OwnSeat => Me == Side.Guest ? mySeat : 0;

    public static void SendPing(int kind, Vector2 at)
    {
        if (!Active || Onlooker || Over) return;
        if (Relay(NetCommand.Kind.Ping, kind, Mathf.RoundToInt(at.x * 10f), Mathf.RoundToInt(at.y * 10f).ToString(CultureInfo.InvariantCulture))) return;
        Ping(0, kind, at);
    }

    // 방장: 볼 사람에게만 나눠 준다. 탈락한 자리도 말은 할 수 있다. at은 방장 화면의 좌표
    private static void Ping(int seat, int kind, Vector2 at)
    {
        if (kind < 0 || kind >= Pings.Words.Length || Mathf.Abs(at.x) > 100f || Mathf.Abs(at.y) > 100f) return;
        if (!Pings.Allow(seat, Time.unscaledTime))
        {
            ToastSeat(seat, $"핑은 {Pings.WINDOW:0}초에 {Pings.PER_WINDOW}번까지입니다");
            return;
        }
        for (int to = 0; to < Seats.COUNT; to++)
        {
            if (!Pings.Shown(kind, seat, to)) continue;
            if (to == 0 && !Refereeing) Pings.Add(kind, seat, at);
            else if (Room != null && Room.Has(to)) Room.ToSeat(to, $"PING {kind} {seat} {Num(at.x)} {Num(at.y * (to % 2 == 1 ? -1f : 1f))}", true);
        }
        if (Refereeing) Pings.Add(kind, seat, at); // 관전석의 방장은 모두 본다
        if (Room != null) Room.ToWatchers($"PING {kind} {seat} {Num(at.x)} {Num(at.y)}");
    }

    // ───────── 일시정지와 끊김 ─────────
    public const int PAUSES = 3;
    public const float PAUSE_LIMIT = 30f, WAIT_LIMIT = 30f, REDIAL = 2f;
    public static readonly int[] PausesLeft = { PAUSES, PAUSES }; // 0 = 이 화면의 "Player", 1 = "Enemy"
    public static int PausedBy { get; private set; } = -1;        // 멈춘 편. 아니면 -1
    public static float PauseTime { get; private set; }           // 저절로 풀리기까지 남은 초
    public static float WaitTime { get; private set; }            // 끊긴 상대를 기다리는 남은 초
    public static bool Waiting => WaitTime > 0f;

    // 멈춘 사람만 푼다. 한 사람이 세 번, 한 번에 30초까지.
    public static bool TogglePause(string team)
    {
        if (!Hosting || Over || Waiting || Loading) return false;
        int index = team == "Enemy" ? 1 : 0;
        if (PausedBy == index) { Resume(); return true; }
        if (PausedBy >= 0) { Toast(team, "상대가 멈춘 동안에는 풀 수 없습니다"); return false; }
        if (PausesLeft[index] <= 0) { Toast(team, $"일시정지는 한 판에 {PAUSES}번까지입니다"); return false; }
        PausesLeft[index]--;
        PausedBy = index;
        PauseTime = PAUSE_LIMIT;
        Signal(Signals.Kind.Pause);
        return true;
    }

    private static void Resume()
    {
        PausedBy = -1;
        PauseTime = 0f;
        Signal(Signals.Kind.Resume);
    }

    private static void Signal(Signals.Kind kind)
    {
        Cue("Player", kind, Vector3.zero);
        Cue("Enemy", kind, Vector3.zero);
    }

    // ───────── 시작과 끝 ─────────
    public static bool Over => GameManager.I != null && GameManager.I.IsGameOver;
    public static bool Voided { get; private set; }     // 방장이 사라져 무효가 된 판
    private static string voidWords = "";
    public enum Cause { Razed, HostGaveUp, GuestGaveUp, GuestLeft, GuestLost, HostSideLeft, HostSideLost }
    public static Cause Ending { get; private set; }    // 어떻게 끝났는가

    // 결과 화면의 첫 줄. 보는 사람의 자리에서 말한다.
    public static string Headline(bool playerWon)
    {
        bool hostSide = !Flipped;
        // 화면의 파랑(0)은 보는 사람의 편이다. 관전에서는 방장이 파랑이다.
        string host = Sides.Team(hostSide ? 0 : 1), guest = Sides.Team(hostSide ? 1 : 0);
        string how = Ending == Cause.HostGaveUp ? Sides.Subject(host) + " 항복했습니다" : Ending == Cause.GuestGaveUp ? Sides.Subject(guest) + " 항복했습니다"
                   : Ending == Cause.HostSideLeft ? Sides.Subject(host) + " 경기에서 나갔습니다" : Ending == Cause.HostSideLost ? host + "의 연결이 돌아오지 않았습니다"
                   : Ending == Cause.GuestLeft ? Sides.Subject(guest) + " 경기에서 나갔습니다" : Ending == Cause.GuestLost ? guest + "의 연결이 돌아오지 않았습니다"
                   : $"{Sides.Team(playerWon ? 1 : 0)} 본진이 무너졌습니다";
        return (Onlooker ? Sides.Team(playerWon ? 0 : 1) + " 승리: " : playerWon ? "승리: " : "패배: ") + how;
    }
    public static string LastWords = "";                // 로비로 돌아온 뒤 한 번 보여 줄 말
    public static bool Received { get; private set; }   // 상대·관전 화면: 첫 상태를 받았다

    private static int matchId;
    private static bool pending;          // 장면을 새로 불러온 뒤 시작할 경기
    private static int pendingPlayer, pendingEnemy;
    private static int pendingSeat, pendingLane, pendingOtherLane;
    private static bool pendingTeam, reloading; // reloading: 장면을 부르는 중이라 지금 장면에서는 시작하지 않는다
    private static Side pendingSide;
    private static float sendIn, redialIn;
    private static int tick;
    private static string address = "";   // 다시 접속할 곳
    private static string version = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Me = Side.None;
        Room = null;
        pending = reloading = false;
        Loading = false;
        // 대전 시작 연출: 사람 자리의 아이콘을 쓰고, 모두의 로딩이 끝날 때까지 화면을 붙잡는다.
        VersusIntro.Icon = IconOf;
        VersusIntro.Wait = () => Active && Loading;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Me = Side.None; // 장면이 바뀌면 경기는 끝난 것이다. 새 경기는 Tick이 시작한다.
        LineTacticsArt.Skins.ClearShown(); // 앞 판에서 방장이 알려 준 스킨
        reloading = false;
        SceneManager.MoveGameObjectToScene(new GameObject("[Versus]", typeof(VersusRunner)), scene);
    }

    private static int redialPort; // 다시 접속할 문(인터넷 방은 이 PC 안의 터널 문)
    public static void Remember(string where, string app) { address = where; version = app; redialPort = Port; }

    // ───────── 인터넷 방(중계) ─────────
    public static RelayTunnel Tunnel { get; private set; }
    public static string RoomCode { get; private set; } = "";
    public static bool Dialing => dialing != null;
    private static RelayGate.Request dialing;
    private static Action<RelayGate.Request> arrived;

    // ───────── 방 목록 ─────────
    public static string PlayerName
    {
        get => RoomAd.CleanName(PlayerPrefs.GetString("lt.net.name", ""));
        set => PlayerPrefs.SetString("lt.net.name", RoomAd.CleanName(value));
    }
    // 비공개 방은 목록에 올리지 않는다. 코드나 IP를 아는 사람만 들어온다.
    public static bool PrivateRoom
    {
        get => PlayerPrefs.GetInt("lt.net.private", 0) == 1;
        set => PlayerPrefs.SetInt("lt.net.private", value ? 1 : 0);
    }

    private static LanBeacon beacon;
    private static RoomAd ad;
    private static double adAt;
    private static bool listed;           // 인터넷 목록에 올렸다
    private static string hostApp = "";

    private static void Advertise()
    {
        if (Room == null || !Room.Alive || Room.Me != NetRoom.Role.Host || PrivateRoom) { Withdraw(); return; }
        if (ad == null || NetRoom.Now() - adAt >= 1)
        {
            adAt = NetRoom.Now();
            ad = RoomAd.Of(Room, hostApp, PlayerName, Port);
            if (Tunnel != null)
            {
                ad.code = RoomCode;
                if (LobbyGate.Publish != null && RoomCode.Length > 0) { listed = true; LobbyGate.Publish(ad); }
            }
        }
        if (Tunnel == null)
        {
            if (beacon == null) beacon = new LanBeacon();
            beacon.Tick(ad);
        }
    }

    private static void Withdraw()
    {
        if (beacon != null) beacon.Dispose();
        beacon = null;
        ad = null;
        if (listed) LobbyGate.Withdraw?.Invoke();
        listed = false;
    }

    // 같은 Wi-Fi의 방을 만든다.
    public static NetRoom OpenLocal(string app)
    {
        hostApp = app;
        return NetRoom.Open(app, Port);
    }

    public static void HostOnline(string app)
    {
        hostApp = app;
        Leave();
        LastWords = "";
        if (RelayGate.Host == null) { LastWords = "이 빌드에는 인터넷 방 기능이 없습니다"; return; }
        // 상대 1명, 관전 4명, 다시 접속하는 사람의 자리
        Arrive(RelayGate.Host(1 + NetRoom.MAX_WATCHERS + 4), made =>
        {
            Room = NetRoom.Open(app, Port);
            if (!Room.Alive) { made.Link.Dispose(); return; }
            Tunnel = RelayTunnel.Host(made.Link, Port);
            RoomCode = made.Code;
        });
    }

    public static void JoinOnline(string app, string code, bool watch)
    {
        Leave();
        LastWords = "";
        if (RelayGate.Join == null) { LastWords = "이 빌드에는 인터넷 방 기능이 없습니다"; return; }
        Arrive(RelayGate.Join(code), made =>
        {
            Tunnel = RelayTunnel.Client(made.Link);
            address = "127.0.0.1";
            version = app;
            redialPort = Tunnel.Port;
            Room = NetRoom.Join(app, address, watch, Tunnel.Port);
        });
    }

    private static void Arrive(RelayGate.Request request, Action<RelayGate.Request> then)
    {
        dialing = request;
        arrived = then;
    }

    private static void TickRelay()
    {
        if (dialing != null && dialing.Done)
        {
            var made = dialing;
            var then = arrived;
            dialing = null;
            if (made.Link == null) LastWords = made.Words;
            else then(made);
        }
        if (Tunnel == null) return;
        Tunnel.Tick();
        // 방장이 중계 자리를 잃으면(휴대폰이 다른 앱에 오래 있거나 인터넷이 끊기면) 방 코드는 더 쓸 수 없다.
        if (!Tunnel.Broken || Room == null || Room.Me != NetRoom.Role.Host || !Room.Alive || Over) return;
        if (Active)
        {
            MakeVoid("인터넷 연결이 끊겨 경기가 무효가 되었습니다");
            Room.Dispose();
        }
        else
        {
            Leave();
            LastWords = "인터넷 연결이 끊겼습니다. 방을 다시 만들어 주세요";
        }
    }

    public static void Leave()
    {
        Withdraw();
        if (Room != null) Room.Dispose();
        Room = null;
        pending = false;
        if (dialing != null) dialing.Cancelled = true; // 늦게 온 자리는 여는 쪽이 버린다
        dialing = null;
        if (Tunnel != null) Tunnel.Dispose(); // 방을 닫은 뒤에: 나간다는 인사가 건너간다
        Tunnel = null;
        RoomCode = "";
    }

    // 결과 화면이나 경기 중에서 로비로. 방도 함께 나간다.
    public static void Quit(string words = "")
    {
        LastWords = words;
        Leave();
        LaneMap.Team = false;
        Reload();
    }

    private static void Reload()
    {
        Me = Side.None;
        if (GameManager.I != null) GameManager.I.RestartGame();
    }

    private static bool Fresh => GameManager.I != null && !GameManager.I.isGameStarted;

    private static bool Ready => pending && !reloading && Fresh;

    private static void Launch(Side side, int player, int enemy, bool team, int seat, int lane, int otherLane)
    {
        pendingSide = side;
        pendingSeat = seat;
        pendingLane = lane;
        pendingOtherLane = otherLane;
        pendingPlayer = player;
        pendingEnemy = enemy;
        pendingTeam = team;
        pending = true;
        // 맵은 장면이 열릴 때 만들어진다. 1대1과 2대2가 바뀌면 장면을 다시 연다.
        if (Fresh && LaneMap.Team == pendingTeam) return;
        LaneMap.Team = pendingTeam;
        reloading = GameManager.I != null;
        Reload();
    }

    private static void StartPending()
    {
        pending = false;
        Pings.Reset();
        Me = pendingSide;
        mySeat = pendingSeat;
        Seats.Reset();
        refereeing = Hosting && Room.HostWatching;
        away[0] = away[1] = false;
        // 2대2의 위·아래 자리는 방장이 정한다. 장면을 열며 뽑은 것을 덮어쓴다.
        if (LaneMap.Team) { LaneMap.PlayerMain = pendingLane; LaneMap.EnemyMain = pendingOtherLane; }
        if (Hosting)
        {
            Seats.Human[0] = !refereeing || Room.Has(0);
            Seats.Human[1] = Room.Has(1);
        }
        Arena.Enabled = Arena.Running = false;
        Challenge.Current = Practice.Current = -1;
        Modes.Current = Modes.Kind.None;
        PausesLeft[0] = PausesLeft[1] = PAUSES;
        PausedBy = -1;
        PauseTime = WaitTime = sendIn = 0f;
        tick = 0;
        Voided = Received = false;
        Loading = Me != Side.Watcher;
        loadingFor = 0f;
        reportedLoaded = false;
        Ending = Cause.Razed;
        voidWords = "";
        lostFor = redialIn = 0f;
        NetMirror.Reset();
        NetSnapshot.Reset();
        Application.runInBackground = true;
        GameManager.I.StartVersus((UnitRace)pendingPlayer, (UnitRace)pendingEnemy);
        if (!Hosting) return;
        if (BotPlayer)
        {
            var bot = UnityEngine.Object.FindFirstObjectByType<PlayerBot>();
            if (bot != null) bot.autoPlay = true;
        }
        // 두 사람이 똑같은 자원 규칙으로 시작한다.
        UnitController.RivalStance = UnitController.PlayerStance = Stance.Auto;
        if (RivalHuman)
        {
            if (EnemyResourceManager.I != null) EnemyResourceManager.I.PlayAsHuman();
            TacticalCommandManager.Of("Enemy");
        }
        if (LaneMap.Team)
            for (int seat = 2; seat < Seats.COUNT; seat++)
                if (Room.Has(seat)) Seats.Take(seat);
        FogOfWar.Enabled = true;
    }

    // 방장: 다시 하기나 카운트다운이 끝나면 경기를 연다.
    private static void OpenMatch()
    {
        matchId++;
        SurrenderVote.Reset();
        Pings.Reset();
        lanes[0] = lanes[1] = LaneMap.LEFT;
        if (Room.TeamGame)
        {
            Room.Compact();
            lanes[0] = Room.Lanes[0]; // 대기실에서 보여 준 위·아래 그대로
            lanes[1] = Room.Lanes[1];
        }
        Room.Begin(StartLine, StartLine(-1));
        Launch(Side.Host, Room.HostRace, Room.GuestRace, Room.TeamGame, 0, lanes[0], lanes[1]);
    }

    private static readonly int[] lanes = new int[2]; // 편 대표의 갈래. 0 = 방장 편

    // 받는 사람의 눈으로 쓴다: 내 종족, 상대 종족, 2대2, 내 자리, 내 갈래, 상대 대표의 갈래
    private static string StartLine(int seat)
    {
        int side = seat < 0 ? 0 : seat % 2;
        int mine = side == 0 ? Room.HostRace : Room.GuestRace, other = side == 0 ? Room.GuestRace : Room.HostRace;
        int lane = seat >= 2 ? 1 - lanes[side] : lanes[side];
        return $"START {matchId} {mine} {other} {(Room.TeamGame ? 1 : 0)} {seat} {lane} {lanes[1 - side]}";
    }

    // GameManager가 판을 끝낸 직후 부른다.
    public static void Finished(bool playerWon)
    {
        if (Me == Side.Watcher || !Active) return;
        if (!Refereeing) VersusRecord.Add(playerWon, GameManager.I.enemyRace, LaneMap.Team); // 2대2는 따로 센다
        if (!Hosting) return;
        PausedBy = -1;
        WaitTime = PauseTime = 0f;
        MatchStats.Finish();
        if (Room == null) return;
        // 마지막 상태를 먼저 보내 결과 화면 뒤의 전장이 맞게 한다.
        SendSnapshots(false);
        Room.ToWatchers("SNAP " + NetSnapshot.Write(false));
        string stats = NetSnapshot.WriteStats();
        Room.ToPlayers($"OVER {(playerWon ? 1 : 0)} {(int)Ending} {stats}");
        Room.ToWatchers($"OVER {(playerWon ? 1 : 0)} {(int)Ending} {stats}");
        Room.Finish($"OVER {(playerWon ? 1 : 0)} {(int)Ending} {stats}");
    }

    public static void Surrender()
    {
        if (Relay(NetCommand.Kind.Surrender)) return;
        if (TeamOut.Main("Player") && Seats.Human[2]) { Toast("Player", "탈락한 자리는 지켜보기만 합니다"); return; }
        GiveUp(0);
    }

    // 1대1은 바로 항복한다. 2대2는 투표다: 살아 있는 사람 동료가 있으면 그 표도 있어야 한다.
    // BOT 동료는 늘 찬성하고, 탈락하거나 끊긴 동료의 표는 기다리지 않는다.
    private static void GiveUp(int seat)
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || game.IsGameOver) return;
        string team = Seats.Team(seat);
        if (LaneMap.Team)
        {
            int partner = Seats.Partner(seat);
            bool needed = Seats.Human[partner] && (partner == 0 && !Refereeing || Room != null && Room.Has(partner)) && !Seats.Out(partner);
            if (!SurrenderVote.Cast(team, Seats.IsMate(seat), needed, Time.unscaledTime))
            {
                ToastSeat(seat, "항복 투표를 올렸습니다. 팀원이 찬성하면 항복합니다");
                ToastSeat(partner, $"팀원이 항복 투표를 올렸습니다. {SurrenderVote.WINDOW:0}초 안에 항복 단추를 누르면 찬성합니다");
                return;
            }
            MatchStats.Note(team == "Player" ? 0 : 1, "항복 (투표 2:0)");
        }
        Ending = team == "Player" ? Cause.HostGaveUp : Cause.GuestGaveUp;
        game.OnGameEnd(team != "Player");
    }

    private static bool keptAwake;

    // 방에 있는 동안에는 휴대폰 화면이 꺼지지 않는다.
    private static void KeepAwake(bool on)
    {
        if (on == keptAwake) return;
        keptAwake = on;
        Screen.sleepTimeout = on ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
    }

    private static double leftAt = -1;

    // 휴대폰에서 다른 앱으로 가면 게임이 멈춘다. 돌아왔을 때 처리한다.
    public static void Paused(bool away)
    {
        if (away) { leftAt = NetRoom.Now(); return; }
        if (leftAt < 0 || Room == null) return;
        double gone = NetRoom.Now() - leftAt;
        leftAt = -1;
        Room.Resume();
        // 방장이 오래 비웠으면 상대 쪽은 이미 무효로 알고 있다. 방장도 같은 판정을 한다.
        if (Hosting && !Over && !Voided && gone > WAIT_LIMIT)
        {
            MakeVoid("자리를 비운 시간이 길어 경기가 무효가 되었습니다");
            Room.Dispose();
        }
    }

    // ───────── 매 프레임 ─────────
    public static void Tick(float dt)
    {
        dt = Mathf.Min(dt, 0.25f); // 휴대폰이 다른 앱에 있다 돌아온 첫 프레임에 대기 시간이 한꺼번에 흐르지 않게
        if (Ready) StartPending();
        TickRelay();
        KeepAwake(Room != null || Dialing);
        if (Room == null) return;
        if (Room.Me == NetRoom.Role.Host)
        {
            NetBots.Load();
            Room.BotRivalRace = NetBots.Race[1];
            Room.BotHostRace = NetBots.Race[0];
        }
        Application.runInBackground = true; // 주소를 보내려고 다른 창을 봐도 방이 멈추지 않는다
        Room.SetIcon(Profile.Current);
        Room.Tick();
        Advertise();
        if (Hosting) TickHost(dt);
        else if (Room.Me == NetRoom.Role.Host)
        {
            if (Fresh && !pending && Room.CountedDown) OpenMatch();
        }
        else TickClient(dt);
        if (!Room.Alive || Room.Me != NetRoom.Role.Host) return;
        while (Room.Match.Count > 0)
            if (Room.Match.Dequeue() == "LOBBY" && Hosting) { GoRoom(); return; }
        if (Hosting && Over && (Room.HostWatching ? Room.SeatsFilled : Room.HasGuest || Room.TeamGame) && Room.MyAgain && Room.RivalAgain) OpenMatch();
    }

    // 방은 그대로 두고 대기실 화면으로 돌아간다.
    private static void GoRoom()
    {
        pending = false;
        LaneMap.Team = false;
        if (!Fresh || Active) Reload();
    }

    private static void TickHost(float dt)
    {
        if (Voided) { Time.timeScale = 0f; return; }
        if (!Over)
        {
            TickLoading(dt);
            while (Room.Commands.Count > 0 && !Over)
            {
                var (seat, line) = Room.Commands.Dequeue();
                if (Loading) continue;
                if (NetCommand.TryDecode(line, out var command)) Execute(seat, command);
            }
            if (Over) return;
            SyncMates();
            // 편 대표 자리의 사람이 끊기면 기다리고, 돌아오면 지금 경기를 다시 알린다.
            int missing = Refereeing && Seats.Human[0] && !Room.Has(0) && !TeamOut.Main("Player") ? 0
                        : Seats.Human[1] && !Room.HasGuest && !TeamOut.Main("Enemy") ? 1 : -1;
            for (int s = 0; s < 2; s++)
                if (away[s] && Room.Has(s)) { away[s] = false; Restart(s); }
            if (missing >= 0)
            {
                bool guest = missing == 1;
                if (Room.Left(missing)) { Ending = guest ? Cause.GuestLeft : Cause.HostSideLeft; GameManager.I.OnGameEnd(guest); return; }
                away[missing] = true;
                if (!Waiting) WaitTime = WAIT_LIMIT;
                WaitTime -= dt;
                if (WaitTime <= 0f) { WaitTime = 0f; Ending = guest ? Cause.GuestLost : Cause.HostSideLost; GameManager.I.OnGameEnd(guest); return; }
            }
            else if (Waiting) WaitTime = 0f;
            if (missing < 0 && PausedBy >= 0 && (PauseTime -= dt) <= 0f) Resume();

            Time.timeScale = Loading || PausedBy >= 0 || Waiting ? 0f : 1f; // 멀티에서는 늘 1배속이다
            if (Time.timeScale > 0f && RivalHuman)
            {
                ArmySquads.Tick("Enemy");
                ArmySquads.ClearEmpty("Enemy");
            }
        }
        sendIn -= dt;
        if (sendIn > 0f || Over) return;
        sendIn = NetSnapshot.EVERY;
        tick++;
        SendSnapshots(true);
        // 관전 화면은 한 번 걸러 보낸다. 사이는 받는 쪽이 부드럽게 잇는다.
        if (tick % 10 == 1) SendSkins(); // 팀원 자리를 BOT이 이어받는 일이 있어 가끔 다시 알린다
        if (tick % 2 != 0) return;
        Room.ToWatchers("SNAP " + NetSnapshot.Write(false));
        if (tick % 50 == 0) Room.ToWatchers("STATS " + NetSnapshot.WriteStats()); // 5초마다 기록과 전투력 흐름
    }

    // 그 자리의 사람이 보낸 명령을 그 자리에서 실행한다. 정지는 편의 대표만 하고, 2대2 항복은 두 자리가 투표한다.
    private static void Execute(int seat, NetCommand command)
    {
        if (command.kind == NetCommand.Kind.Ping)
        {
            // 상대 PC의 화면은 위아래가 뒤집혀 있을 수 있다.
            if ((seat != 1 || Seats.Human[1]) && int.TryParse(command.id, out int high))
                Ping(seat, command.number, new Vector2(command.extra * 0.1f, high * 0.1f * (seat % 2 == 1 ? -1f : 1f)));
            return;
        }
        if (Seats.IsMate(seat) && command.kind == NetCommand.Kind.Pause)
        {
            ToastSeat(seat, "일시정지는 편의 대표만 할 수 있습니다");
            return;
        }
        if (seat == 1 && !Seats.Human[1] || seat == 0 && !Seats.Human[0]) return;
        // 탈락한 자리는 구경만 한다. 동료가 BOT이면 대표는 항복할 수 있다.
        if (Seats.Out(seat) && command.kind != NetCommand.Kind.Pause && !(command.kind == NetCommand.Kind.Surrender && !Seats.Human[Seats.Partner(seat)]))
        {
            ToastSeat(seat, "탈락한 자리는 지켜보기만 합니다");
            return;
        }
        if (command.kind == NetCommand.Kind.Surrender) { GiveUp(seat); return; }
        Seats.Run(seat, () => command.Apply(Seats.Team(seat)));
    }

    // 팀원이 끊기면 바로 BOT이 이어받고, 돌아오면 다시 맡긴다. 경기는 멈추지 않는다.
    private static void SyncMates()
    {
        if (!LaneMap.Team) return;
        for (int seat = 2; seat < Seats.COUNT; seat++)
        {
            if (Room.Has(seat) == Seats.Human[seat]) continue;
            int captain = Seats.Captain(Seats.Team(seat));
            if (Seats.Human[seat])
            {
                Seats.Release(seat);
                if (Seats.Human[captain]) ToastSeat(captain, "팀원이 나가 BOT이 이어받습니다");
            }
            else
            {
                Seats.Take(seat);
                Restart(seat);
            }
        }
    }

    // 방장이 배정한 BOT은 방장의 스킨을 입는다. 손님·관전 화면은 방장의 선택을 몰라 알려 준다.
    // BOT 자리(방장 화면 기준)와 방장이 종족마다 고른 스킨
    private static void SendSkins()
    {
        var bots = new char[Seats.COUNT];
        for (int s = 0; s < Seats.COUNT; s++) bots[s] = (s < 2 || LaneMap.Team) && !Seats.Human[s] ? '1' : '0';
        var line = new System.Text.StringBuilder("SKINS ").Append(bots);
        for (int race = 0; race < 3; race++)
        {
            string skin = LineTacticsArt.Skins.On((UnitRace)race);
            line.Append(' ').Append(skin.Length > 0 ? skin : "-");
        }
        Room.ToPlayers(line.ToString());
        Room.ToWatchers(line.ToString());
    }

    private static void WearSkins(string[] part)
    {
        if (part.Length != 5 || part[1].Length != Seats.COUNT) return;
        LineTacticsArt.Skins.ClearShown();
        for (int seat = 0; seat < Seats.COUNT; seat++)
        {
            if (part[1][seat] != '1') continue;
            // 방장 화면의 자리를 이 화면의 편과 자리로 바꾼다.
            int side = seat % 2;
            string tag = (side == 0) != Flipped ? "Player" : "Enemy";
            bool mate = seat >= 2;
            if (Me == Side.Guest && Seats.IsMate(mySeat) && side == mySeat % 2) mate = !mate;
            for (int race = 0; race < 3; race++)
            {
                string skin = Array.IndexOf(LineTacticsArt.Skins.All, part[2 + race]) >= 0 ? part[2 + race] : "";
                LineTacticsArt.Skins.Show(tag, (UnitRace)race, skin, mate);
            }
        }
    }

    private static void SendSnapshots(bool droppable)
    {
        for (int s = Refereeing ? 0 : 1; s < Seats.COUNT; s++)
        {
            int seat = s;
            if (Room.Has(seat)) Seats.Run(seat, () => Room.ToSeat(seat, "SNAP " + NetSnapshot.WriteSeat(seat), droppable));
        }
    }

    private static void TickClient(float dt)
    {
        if (!Room.Alive && Active && !Over && !Voided && !Redial(dt)) return;
        if (Active && !pending && Room.Alive) TickLoading(dt);
        string last = null;
        while (Room.Match.Count > 0)
        {
            string line = Room.Match.Dequeue();
            if (line.StartsWith("SNAP ")) { last = line; continue; } // 밀렸으면 맨 나중 상태만 쓴다
            if (last != null) { Show(last); last = null; }
            var part = line.Split(' ');
            switch (part[0])
            {
                case "START":
                    if (part.Length != 8 || !int.TryParse(part[1], out int id) || !int.TryParse(part[2], out int mine) || !int.TryParse(part[3], out int other)) break;
                    if (!int.TryParse(part[5], out int place) || !int.TryParse(part[6], out int lane) || !int.TryParse(part[7], out int across)) break;
                    if (mine < 0 || mine > 2 || other < 0 || other > 2 || place < -1 || place >= Seats.COUNT || lane < 0 || lane > 1 || across < 0 || across > 1) break;
                    if (Active && !Over && id == matchId) break; // 끊겼다가 돌아온 같은 경기
                    matchId = id;
                    Launch(Room.Me == NetRoom.Role.Guest ? Side.Guest : Side.Watcher, mine, other, part[4] == "1", place, lane, across);
                    if (Ready) StartPending();
                    if (pending) return; // 남은 줄은 장면을 불러온 뒤에 읽는다
                    break;
                case "CUE":
                    if (!Active || part.Length < 4 || !int.TryParse(part[1], out int kind)) break;
                    Vector3? from = part.Length >= 6 ? new Vector3(Num(part[4]), Num(part[5]), 0f) : (Vector3?)null;
                    Signals.Raise((Signals.Kind)kind, new Vector3(Num(part[2]), Num(part[3]), 0f), from);
                    break;
                case "GO": Loading = false; break;
                case "SKINS": if (Active) WearSkins(part); break;
                case "PING":
                    if (Active && part.Length == 5 && int.TryParse(part[1], out int ping) && int.TryParse(part[2], out int sender))
                        Pings.Add(ping, sender, new Vector2(Num(part[3]), Num(part[4])));
                    break;
                case "TOAST":
                    if (Active && part.Length == 2 && Text(part[1], out string words)) Toast("Player", words);
                    break;
                case "STATS":
                    if (Active && !Over && part.Length == 2) NetSnapshot.ReadStats(part[1], false);
                    break;
                case "OVER":
                    if (!Active || Over || part.Length < 4) break;
                    if (int.TryParse(part[2], out int why) && Enum.IsDefined(typeof(Cause), why)) Ending = (Cause)why;
                    bool hostWon = part[1] == "1";
                    NetSnapshot.ReadStats(part[3], Flipped);
                    GameManager.I.OnGameEnd(Flipped ? !hostWon : hostWon);
                    break;
                case "LOBBY": GoRoom(); return;
            }
        }
        if (last != null) Show(last);
        if (Active && !Over) Time.timeScale = PausedBy >= 0 || Waiting || !Received || !Room.Alive ? 0f : 1f;
    }

    private static void Show(string line)
    {
        if (!Active) return;
        if (NetSnapshot.Read(line.Substring(5), Flipped)) Received = true;
    }

    // 상태에 실려 온 일시정지 정보
    public static void Mirror(int pausedBy, float pauseTime, float waitTime, int mine, int theirs)
    {
        PausedBy = pausedBy;
        PauseTime = pauseTime;
        WaitTime = waitTime;
        PausesLeft[0] = mine;
        PausesLeft[1] = theirs;
    }

    private static bool Text(string code, out string text)
    {
        text = "";
        if (code == "-") return true;
        try { text = Encoding.UTF8.GetString(Convert.FromBase64String(code)); return true; }
        catch (FormatException) { return false; }
    }

    private static float lostFor;
    private static readonly bool[] away = new bool[2]; // 끊겨서 기다리는 편 대표 자리

    // 연결이 끊긴 상대: 30초 동안 같은 자리로 다시 접속해 본다. 방장이 사라졌으면 그 판은 무효다.
    private static bool Redial(float dt)
    {
        Time.timeScale = 0f;
        if (Room.Ended == NetRoom.End.HostLeft) { MakeVoid("방장이 나가 경기가 무효가 되었습니다"); return false; }
        lostFor += dt;
        redialIn -= dt;
        if (lostFor > WAIT_LIMIT) { MakeVoid("방장과 연결이 끊겨 경기가 무효가 되었습니다"); return false; }
        if (redialIn > 0f) return false;
        redialIn = REDIAL;
        Room = NetRoom.Join(version, address, Me == Side.Watcher, redialPort, Room.Token);
        return false;
    }

    public static int Port = NetRoom.PORT; // 모의 시험은 다른 문을 쓴다
    public static float RedialLeft => Me == Side.Guest || Me == Side.Watcher ? Mathf.Max(0f, WAIT_LIMIT - lostFor) : 0f;
    public static bool Redialing => Puppet && !Over && !Voided && lostFor > 0f;
    public static void Heard() => lostFor = 0f; // 상태를 다시 받았다

    // 무효: 전적에 남기지 않고 전장을 세운 채 알린다.
    private static void MakeVoid(string words)
    {
        Voided = true;
        voidWords = words;
        lostFor = 0f;
        Time.timeScale = 0f;
    }

    // 결과 화면 아래에 적을 방의 사정
    public static string RoomLine
    {
        get
        {
            if (Room == null || !Room.Alive) return "방이 닫혔습니다";
            if (Watching) return "두 사람이 다시 시작하면 이어서 관전합니다";
            if (Refereeing) return !Room.SeatsFilled ? "선수 자리가 비었습니다. 대기실로 가서 맞춰 주세요" : "선수들과 방장이 다시 하기를 누르면 바로 시작합니다";
            if (Me == Side.Host && !Room.HasGuest && !Room.TeamGame) return "상대가 방에 없습니다";
            return Room.RivalAgain ? "상대가 다시 하기를 눌렀습니다" : "둘 다 다시 하기를 누르면 같은 종족으로 바로 시작합니다";
        }
    }

    // 화면 가운데에 띄울 말. 없으면 null
    public static string Notice
    {
        get
        {
            if (!Active || Over) return null;
            if (Voided) return voidWords;
            if (Loading) return "모두의 준비를 기다립니다";
            if (Redialing) return $"연결이 끊겨 다시 잇는 중입니다 ({Mathf.CeilToInt(RedialLeft)}초)";
            if (Puppet && !Received) return Watching && Room != null && Room.DelayWatchers ? "관전 화면은 30초 늦게 시작합니다" : "전장을 받는 중입니다";
            if (Waiting) return $"{(Refereeing ? "선수" : "상대")}의 연결이 끊겼습니다. 기다리는 중 ({Mathf.CeilToInt(WaitTime)}초)";
            if (PausedBy >= 0)
            {
                string who = Refereeing ? Sides.Subject(Sides.Team(PausedBy)) : Watching ? PausedBy == 0 ? "방장이" : "참가자가" : PausedBy == 0 ? "내가" : "상대가";
                return $"{who} 멈췄습니다 ({Mathf.CeilToInt(PauseTime)}초 뒤 계속)";
            }
            return null;
        }
    }
}

// 멀티 대전 전적. 봇과 싸운 기록, 업적과 섞지 않는다.
public static class VersusRecord
{
    private const string WIN = "lt.versus.win", LOSE = "lt.versus.lose";
    public static int Wins => PlayerPrefs.GetInt(WIN, 0);
    public static int Losses => PlayerPrefs.GetInt(LOSE, 0);

    public static void Add(bool won, UnitRace against, bool team = false)
    {
        if (team) { Bump((won ? WIN : LOSE) + ".team"); PlayerPrefs.Save(); return; }
        Bump(won ? WIN : LOSE);
        Bump((won ? WIN : LOSE) + "." + (int)against);
        PlayerPrefs.Save();
    }

    private static void Bump(string key) => PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);

    public static string Line(int race = -1)
    {
        string tail = race < 0 ? "" : "." + race;
        int w = PlayerPrefs.GetInt(WIN + tail, 0), l = PlayerPrefs.GetInt(LOSE + tail, 0);
        int tw = PlayerPrefs.GetInt(WIN + ".team", 0), tl = PlayerPrefs.GetInt(LOSE + ".team", 0);
        return $"{w}승 {l}패" + (race < 0 && tw + tl > 0 ? $" (2대2 {tw}승 {tl}패)" : "");
    }
}

// 장면마다 하나씩 있어 방과 경기를 돌린다. 다른 것들보다 먼저 돌아 그 프레임의 상태를 맞춘다.
[DefaultExecutionOrder(-500)]
public class VersusRunner : MonoBehaviour
{
    private void Update()
    {
        Versus.Tick(Time.unscaledDeltaTime);
        if (Versus.Puppet) NetMirror.Frame(Time.deltaTime);
    }

    private void OnApplicationPause(bool away) => Versus.Paused(away);

    // 게임을 끄면 상대에게 나갔다고 알린다.
    private void OnApplicationQuit() => Versus.Leave();
}
