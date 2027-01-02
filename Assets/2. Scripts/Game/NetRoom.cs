using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

// 같은 공유기 안에서 IP로 만나는 방. 방 만든 PC(호스트), 상대 1명, 관전자 4명까지.
// 접속, 종족 고르기, 준비, 경기 줄 나르기, 관전 지연, 다시 하기까지 맡는다. 경기의 내용은 모른다(Versus가 만든다).
// Unity에 기대지 않아 모의 시험에서 그대로 돌릴 수 있다. 화면은 매 프레임 Tick을 부른다.
public sealed class NetRoom : IDisposable
{
    public enum Role { Host, Guest, Watcher }
    public enum End { None, Refused, Lost, HostLeft } // 방이 닫힌 까닭
    public const int PORT = 27015, MAX_WATCHERS = 4;
    public const double WATCH_DELAY = 30, COUNTDOWN = 3, LOBBY_SILENCE = 40; // 대기실에서는 휴대폰이 잠깐 다른 앱을 봐도 기다린다
    private const double DIAL = 8, GREETING = 10, SILENCE = 12, PING = 2;
    private const int FROM_CLIENT = 256, FROM_HOST = 1 << 20; // 한 줄의 최대 길이
    private const int CONGESTED = 96 * 1024, HOPELESS = 8 * 1024 * 1024, LINES_PER_TICK = 40;

    private static readonly Stopwatch watch = Stopwatch.StartNew();
    public static Func<double> Now = () => watch.Elapsed.TotalSeconds; // 모의 시험에서 바꿔 끼운다

    private sealed class Peer
    {
        public TcpClient client;
        public Role role;
        public int seat = -1;                   // 선수의 자리(1~3). 방장이 보는 상대 쪽 연결에만 있다
        public int race = -1;
        public string icon = "";                // 그 사람의 프로필 아이콘 id
        public bool loaded;                     // 이번 경기의 화면을 다 열었다
        public bool ready, again;
        public bool joined, streaming;          // streaming: 관전자가 이 경기의 시작을 받았다
        public double since = Now(), heard = Now();
        public byte[] inbox = new byte[4096];
        public int filled;
        public readonly Queue<byte[]> outbox = new Queue<byte[]>();
        public int sent, waiting;               // 맨 앞 덩이에서 보낸 양, 밀려 있는 양
        public bool broken;
    }

    public Role Me { get; private set; }
    public string Status { get; private set; } = "";
    public bool Alive { get; private set; } = true;
    public End Ended { get; private set; }
    public const int SEATS = 4; // 0 = 방장, 1 = 상대 편 대표, 2 = 방장의 팀원, 3 = 상대 편의 팀원
    public int Seat { get; private set; } // 내 자리
    // 자리마다 한 글자: 0 BOT(닫힘), 1 비어 있음, 2 들어옴, 3 종족 고름, 4 준비
    public string Layout { get; private set; } = "0000";
    // 2대2에서 편 대표가 맡을 갈래(0 = 위쪽, 1 = 아래쪽). 팀원은 반대쪽이다. 방장이 판마다 뽑아 대기실에서부터 보여 준다.
    public readonly int[] Lanes = new int[2];
    public bool SeatTop(int seat) => (seat >= 2 ? 1 - Lanes[seat % 2] : Lanes[seat % 2]) == 0;
    private void DrawLanes() { Lanes[0] = draw.Next(2); Lanes[1] = draw.Next(2); }
    public bool Has(int seat) => Layout[seat] >= '2';
    public int BotRivalRace = -1; // 방장: 상대 편 대표가 BOT일 때의 종족. -1 무작위
    // 2대2에서 편의 종족을 고르는 사람. 상대 편은 1번 자리, 그 자리가 BOT이면 3번
    public bool Captain(int seat) => seat == 0 || seat == 1 || seat == 3 && Layout[1] == '0' || seat == 2 && Layout[0] == '0';
    // 방장이 관전석으로 옮겼다. 방과 계산은 그대로 방장이 맡고, 0번 자리는 사람이나 BOT이 앉는다.
    public bool HostWatching { get; private set; }
    public int BotHostRace = -1; // 방장: 관전 중 0번 자리가 BOT일 때의 종족. -1 무작위
    public bool HasGuest => Has(1);
    public int Watchers { get; private set; }
    public int MyRace { get; private set; } = -1;
    private int Rival => Seat % 2 == 1 ? 0 : Has(1) ? 1 : 3;
    public bool RivalPicked => Layout[Rival] >= '3'; // 상대가 종족을 골랐다(무엇인지는 모른다)
    public bool MyReady { get; private set; }
    public bool RivalReady => Layout[Rival] == '4';
    public bool Revealed { get; private set; }
    public int HostRace { get; private set; } = -1;
    public int GuestRace { get; private set; } = -1;
    public bool MyAgain { get; private set; }
    // 방장에게는 다른 사람이 모두 다시 하기를 눌렀는지, 다른 사람에게는 방장이 눌렀는지
    public bool RivalAgain => Me == Role.Host ? peers.TrueForAll(p => !Player(p) || p.again) : hostAgain;
    private bool hostAgain;
    public bool Playing { get; private set; }     // 호스트: 경기 중. 상대 자리는 떠난 사람에게만 돌려준다
    public bool Left(int seat) => left[seat];     // 끊긴 것이 아니라 스스로 나갔다
    public bool GuestLeft => left[1];
    private readonly bool[] left = new bool[SEATS];
    public bool DelayWatchers { get; private set; } = true;
    public bool TeamGame { get; private set; } // 2대2: 두 사람이 각각 아군 BOT과 한 편
    private const string PROTOCOL = "+n8";      // 주고받는 글의 형식이 바뀌면 올린다
    public string Token { get; private set; } = ""; // 끊긴 상대가 제자리로 돌아올 때 보이는 표

    // ───────── 프로필 아이콘 ─────────
    public const int ICON_LENGTH = 40;
    public string MyIcon { get; private set; } = "";
    private readonly string[] icons = { "", "", "", "" };
    private readonly List<string> watcherIcons = new List<string>();
    // 그 자리에 앉은 사람의 아이콘. 사람이 없거나 아직 모르면 ""
    public string IconOf(int seat) => seat >= 0 && seat < SEATS ? icons[seat] : "";
    // 관전석에 있는 사람들의 아이콘(들어온 순서)
    public IReadOnlyList<string> WatcherIcons => watcherIcons;
    public string IconKey => string.Join(",", icons) + "/" + string.Join(",", watcherIcons);

    // 상대가 보낸 글은 믿지 않는다. 그림 이름에 쓰는 글자만 받는다.
    public static bool GoodIcon(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > ICON_LENGTH) return false;
        foreach (char c in id)
            if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_')) return false;
        return true;
    }

    // 내 아이콘을 방에 알린다. 바뀌었을 때만 보낸다.
    public void SetIcon(string id)
    {
        if (!GoodIcon(id)) id = "";
        if (id == MyIcon || !Alive) return;
        MyIcon = id;
        if (Me == Role.Host) Refresh();
        else if (iconReady) Send(peers.Count > 0 ? peers[0] : null, "ICON " + Or(id));
    }
    private bool iconReady; // 방장이 받아 주어 아이콘을 보낼 수 있다

    private static string Or(string id) => id.Length > 0 ? id : "-";
    private static string From(string word) => GoodIcon(word) && word != "-" ? word : "";

    private string IconLine() => "ICONS " + Or(icons[0]) + " " + Or(icons[1]) + " " + Or(icons[2]) + " " + Or(icons[3]) + " " +
                                 (watcherIcons.Count > 0 ? string.Join(",", watcherIcons.ConvertAll(Or)) : "none");

    // 둘 다 준비한 뒤 시작까지 남은 초. 세는 중이 아니면 0
    public double CountLeft => Revealed && !Playing ? Math.Max(0, revealedAt + COUNTDOWN - Now()) : 0;
    public bool CountedDown => Me == Role.Host && Revealed && !Playing && !begun && (HasGuest || TeamGame || HostWatching) && Now() >= revealedAt + COUNTDOWN;

    // 호스트가 받은 상대의 명령, 상대와 관전자가 받은 경기 줄
    public readonly Queue<(int seat, string line)> Commands = new Queue<(int, string)>();
    public readonly Queue<string> Match = new Queue<string>();

    private readonly string version;
    private TcpListener listener;
    private readonly List<Peer> peers = new List<Peer>();
    private IAsyncResult connecting;
    private TcpClient dialing;
    private double dialedAt, revealedAt, pinged;
    private bool begun; // 이번 공개로 이미 시작했다
    private readonly bool[] open = { false, true, false, false }; // 2대2에서 사람에게 연 자리
    private readonly string[] tokens = new string[SEATS];         // 자리를 잡은 사람의 표

    // 관전자에게 갈 줄을 시각과 함께 쌓아 둔다. 두 선수가 관전자를 통해 정보를 얻지 못하게 늦게 보낸다.
    private readonly Queue<(double at, string line)> late = new Queue<(double, string)>();
    private string running; // 관전 흐름에서 지금 진행 중인 경기의 시작 줄
    private string lastOver; // 호스트: 방금 끝난 판의 결과. 끊겼던 상대가 늦게 돌아오면 알려 준다

    // 같은 판끼리만 만난다.
    public static string VersionOf(string app) => app.Replace(' ', '_') + PROTOCOL;

    private NetRoom(string version) { this.version = VersionOf(version); }

    public static NetRoom Open(string version, int port = PORT)
    {
        var room = new NetRoom(version) { Me = Role.Host };
        try
        {
            room.listener = new TcpListener(IPAddress.Any, port);
            room.listener.Start();
            room.Status = "상대를 기다립니다";
            room.DrawLanes();
            room.Layout = room.MakeLayout();
        }
        catch (SocketException) { room.Fail("방을 만들 수 없습니다. 같은 PC에 방이 이미 열려 있는지 확인하세요", End.Refused); }
        return room;
    }

    public static NetRoom Join(string version, string address, bool watch, int port = PORT, string token = "")
    {
        var room = new NetRoom(version) { Me = watch ? Role.Watcher : Role.Guest, Token = token };
        if (!IPAddress.TryParse(address, out var ip)) { room.Fail("IP 주소 형식이 아닙니다 (예: 192.168.0.5)", End.Refused); return room; }
        room.dialing = new TcpClient(ip.AddressFamily);
        room.dialedAt = Now();
        try { room.connecting = room.dialing.BeginConnect(ip, port, null, null); }
        catch (SocketException) { room.Fail("그 주소로 접속할 수 없습니다. IP 주소를 확인하세요", End.Refused); return room; }
        room.Status = "접속하는 중";
        return room;
    }

    // 이 PC의 공유기 안 주소
    public static string LocalAddress()
    {
        // 휴대폰은 이동 통신 주소를 고를 수 있어, 무선랜(wlan)·핫스팟(ap) 주소를 먼저 쓴다.
        try
        {
            foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
            {
                string name = card.Name.ToLowerInvariant();
                if (!name.StartsWith("wlan") && !name.StartsWith("swlan") && !name.StartsWith("ap") && !name.StartsWith("en0")) continue;
                foreach (var info in card.GetIPProperties().UnicastAddresses)
                    if (info.Address.AddressFamily == AddressFamily.InterNetwork && Private(info.Address)) return info.Address.ToString();
            }
        }
        catch (Exception) { } // 기기에 따라 목록을 주지 않는다
        try
        {
            using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                probe.Connect("10.255.255.255", 1); // 실제로 보내지는 않고 어느 주소를 쓸지만 정한다
                return ((IPEndPoint)probe.LocalEndPoint).Address.ToString();
            }
        }
        catch (SocketException) { return "확인 못 함"; }
    }

    private static bool Private(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32;
    }

    // ───────── 대기실 ─────────
    public const int RANDOM_RACE = 3; // 무작위: 시작할 때 방장이 뽑는다. 그전에는 상대에게 알리지 않는다
    private static readonly Random draw = new Random();
    private static int Drawn(int race) => race == RANDOM_RACE ? draw.Next(3) : race;
    public void PickRace(int race)
    {
        if (!Alive || Revealed || MyReady || Me == Role.Watcher || race < 0 || race > RANDOM_RACE || !Captain(Seat)) return;
        MyRace = race;
        if (Me == Role.Guest) ToHost("RACE " + race);
        else Refresh();
    }

    // 종족을 고른 뒤에만 준비할 수 있다. 둘 다 준비하면 종족이 함께 공개되고 곧 시작한다.
    public void SetReady(bool on)
    {
        if (!Alive || Revealed || Me == Role.Watcher || Captain(Seat) && MyRace < 0) return;
        MyReady = on;
        if (Me == Role.Guest) ToHost("READY " + (on ? 1 : 0));
        else { Refresh(); TryReveal(); }
    }

    private static bool Player(Peer p) => p.joined && p.role == Role.Guest;
    private Peer At(int seat) => peers.Find(p => Player(p) && p.seat == seat);
    private bool Open(int seat) =>
        seat == 0 ? HostWatching && open[0] : TeamGame ? open[seat] : seat == 1 && (!HostWatching || open[1]);
    // 사람에게 연 자리가 모두 찼는가(방장)
    public bool SeatsFilled
    {
        get
        {
            for (int s = 0; s < SEATS; s++)
                if (Open(s) && At(s) == null) return false;
            return true;
        }
    }

    // 방장: 관전석으로 옮기거나 선수 자리로 돌아온다. 0번 자리에 다른 사람이 앉아 있으면 돌아오지 못한다.
    public void SetHostWatching(bool on)
    {
        if (!Alive || Me != Role.Host || Playing || Revealed || on == HostWatching || !on && At(0) != null) return;
        HostWatching = on;
        MyReady = false;
        Seat = on ? -1 : 0;
        open[0] = false; // 비운 자리는 우선 BOT
        if (on && !TeamGame) open[1] = true;
        Refresh();
    }

    private string MakeLayout()
    {
        var made = new char[SEATS];
        made[0] = MyReady ? '4' : MyRace >= 0 ? '3' : '2';
        for (int s = HostWatching ? 0 : 1; s < SEATS; s++)
        {
            var p = At(s);
            made[s] = p != null ? p.ready ? '4' : p.race >= 0 ? '3' : '2' : Open(s) ? '1' : '0';
        }
        return new string(made);
    }

    // 방장: 자리의 사정이 바뀌면 모두에게 알린다.
    private void Refresh()
    {
        if (Me != Role.Host) return;
        Layout = MakeLayout();
        var watching = peers.FindAll(p => p.joined && p.role == Role.Watcher);
        Watchers = watching.Count;
        for (int s = 0; s < SEATS; s++) icons[s] = s == 0 && !HostWatching ? MyIcon : At(s)?.icon ?? "";
        watcherIcons.Clear();
        foreach (var p in watching) watcherIcons.Add(p.icon);
        Broadcast(RoomLine());
        Broadcast(IconLine());
    }

    // 방장: 2대2에서 빈 자리를 사람에게 열거나 BOT에게 맡긴다.
    public void SetSeatOpen(int seat, bool on)
    {
        if (!Alive || Me != Role.Host || Playing || Revealed || !TeamGame && !HostWatching || seat < (HostWatching ? 0 : 1) || seat >= (TeamGame ? SEATS : 2) || At(seat) != null) return;
        open[seat] = on;
        Refresh();
        TryReveal(); // 마지막 빈 자리를 BOT에게 맡겼으면 바로 시작할 수 있다
    }

    // 들어온 사람: 열려 있는 다른 빈 자리로 옮긴다.
    public void Move(int seat)
    {
        if (!Alive || Me != Role.Guest || Playing || Revealed || MyReady || seat < 0 || seat >= SEATS || Layout[seat] != '1') return;
        ToHost("MOVE " + seat);
    }

    private void Reseat(Peer peer, int seat)
    {
        tokens[seat] = tokens[peer.seat];
        tokens[peer.seat] = null;
        peer.seat = seat;
        Send(peer, "SEAT " + seat);
    }

    // 상대 편에 사람이 3번 자리에만 있으면 대표 자리로 옮긴다. 대기실에서 본 위·아래는 그대로 맡는다.
    public void Compact()
    {
        if (Me != Role.Host) return;
        for (int captain = HostWatching ? 0 : 1; captain < 2; captain++)
        {
            int mate = captain + 2;
            if (At(captain) != null || At(mate) == null) continue;
            open[captain] = true;
            open[mate] = false;
            Lanes[captain] = 1 - Lanes[captain];
            Reseat(At(mate), captain);
            Refresh();
        }
    }

    private void TryReveal()
    {
        if (Revealed || Playing || !MyReady || !HostWatching && MyRace < 0) return;
        for (int s = 0; s < SEATS; s++)
            if (Open(s) && (At(s) == null || !At(s).ready)) return;
        Compact();
        var mine = HostWatching ? At(0) : null;
        var rival = At(1);
        if (mine != null && mine.race < 0 || rival != null && rival.race < 0) return;
        HostRace = !HostWatching ? Drawn(MyRace) : mine != null ? Drawn(mine.race) : BotHostRace >= 0 ? BotHostRace : draw.Next(3);
        GuestRace = rival != null ? Drawn(rival.race) : BotRivalRace >= 0 ? BotRivalRace : draw.Next(3);
        Refresh();
        Revealed = true;
        begun = false;
        revealedAt = Now();
        Status = "종족이 공개되었습니다";
        Broadcast($"REVEAL {HostRace} {GuestRace}");
    }

    public void SetWatchDelay(bool on)
    {
        if (Me != Role.Host) return;
        DelayWatchers = on;
        Refresh();
    }

    // 방장: 1대1과 2대2를 바꾼다. 누군가 준비한 뒤에는 바꾸지 않는다.
    public void SetTeam(bool on)
    {
        if (!Alive || Me != Role.Host || Playing || Revealed || MyReady || peers.Exists(p => Player(p) && (p.ready || !on && p.seat > 1))) return;
        TeamGame = on;
        Refresh();
    }

    // ───────── 경기 ─────────
    // 호스트: 경기가 시작되었다. 시작 줄은 관전 흐름에도 들어간다.
    public void Begin(string line) => Begin(_ => line, line);

    // 선수마다 자기 눈으로 본 시작 줄을 받는다.
    public void Begin(Func<int, string> player, string watcher)
    {
        Playing = begun = true;
        lastOver = null;
        MyAgain = false;
        Array.Clear(left, 0, left.Length);
        foreach (var peer in peers) peer.again = peer.loaded = false;
        Commands.Clear();
        for (int s = 0; s < SEATS; s++) ToSeat(s, player(s));
        ToWatchers(watcher);
    }

    // 방장: 들어온 선수가 모두 화면을 다 열었다.
    public bool AllLoaded => peers.TrueForAll(p => !Player(p) || p.loaded);

    public void Finish(string over = null)
    {
        Playing = false;
        lastOver = over;
        if (Me != Role.Host) return;
        DrawLanes(); // 다음 판의 위·아래
        Refresh();
    }

    // 앱이 뒤로 갔다가 돌아왔다(휴대폰). 그동안 듣지 못한 것을 끊김으로 보지 않는다. 정말 끊겼으면 읽을 때 드러난다.
    public void Resume()
    {
        foreach (var peer in peers) peer.heard = peer.since = Now();
        pinged = 0;
    }

    // 결과 화면에서: 다시 하기. 둘 다 누르면 호스트가 새 경기를 시작한다.
    public void Again()
    {
        if (!Alive || Me == Role.Watcher || Playing) return;
        MyAgain = true;
        if (Me == Role.Guest) ToHost("AGAIN"); else ToPlayers("AGAIN");
    }

    // 결과 화면에서: 대기실로. 호스트가 두 사람을 함께 데려간다.
    public void ToLobby()
    {
        if (!Alive || Me == Role.Watcher || Playing) return;
        if (Me == Role.Guest) { ToHost("LOBBY"); return; }
        Clear();
        lastOver = null;
        ToPlayers("LOBBY");
        ToWatchers("LOBBY");
        Match.Enqueue("LOBBY");
        Refresh();
        Status = HasGuest ? "상대가 들어왔습니다" : "상대를 기다립니다";
    }

    private void Clear()
    {
        MyRace = HostRace = GuestRace = -1;
        MyReady = Revealed = MyAgain = hostAgain = false;
        Array.Clear(left, 0, left.Length);
        foreach (var peer in peers) { peer.race = -1; peer.ready = peer.again = false; }
    }

    public void ToHost(string line)
    {
        if (peers.Count > 0 && Me != Role.Host) Send(peers[0], line);
    }

    // droppable: 밀려 있으면 버려도 되는 줄(다음 상태가 곧 온다)
    public void ToGuest(string line, bool droppable = false) => ToSeat(1, line, droppable);

    public void ToSeat(int seat, string line, bool droppable = false)
    {
        foreach (var peer in peers)
            if (Player(peer) && peer.seat == seat && !(droppable && peer.waiting > CONGESTED)) Send(peer, line);
    }

    public void ToPlayers(string line)
    {
        for (int s = 0; s < SEATS; s++) ToSeat(s, line);
    }

    public void ToWatchers(string line) => late.Enqueue((Now(), line));

    private void Stream()
    {
        double until = DelayWatchers ? Now() - WATCH_DELAY : double.MaxValue;
        while (late.Count > 0 && late.Peek().at <= until)
        {
            var item = late.Dequeue();
            // 지연을 껐을 때 밀린 상태와 소리를 한꺼번에 쏟지 않는다.
            bool stale = Now() - item.at > WATCH_DELAY * 0.5 && !DelayWatchers;
            if (stale && (item.line.StartsWith("CUE") || item.line.StartsWith("PING") || item.line.StartsWith("SNAP") && late.Count > 0 && late.Peek().line.StartsWith("SNAP"))) continue;
            if (item.line.StartsWith("START")) running = item.line;
            else if (item.line == "LOBBY") running = null;
            foreach (var peer in peers)
            {
                if (!peer.joined || peer.role != Role.Watcher) continue;
                if (item.line.StartsWith("START")) peer.streaming = true;
                if (peer.streaming && !(item.line.StartsWith("SNAP") && peer.waiting > CONGESTED)) Send(peer, item.line);
            }
        }
    }

    // ───────── 매 프레임 ─────────
    public void Tick()
    {
        if (!Alive) return;
        if (connecting != null) { Dial(); return; }
        while (listener != null && listener.Pending())
        {
            var client = listener.AcceptTcpClient();
            if (peers.Count >= 1 + MAX_WATCHERS + 4) { client.Close(); continue; }
            peers.Add(Meet(client));
        }
        if (Me == Role.Host) Stream();
        if (Now() - pinged >= PING)
        {
            pinged = Now();
            foreach (var peer in peers) if (peer.joined || Me != Role.Host) Send(peer, "PING");
        }
        for (int i = peers.Count - 1; i >= 0; i--)
        {
            var peer = peers[i];
            bool gone = !Read(peer) || !Flush(peer) || Now() - peer.heard > (Playing ? SILENCE : LOBBY_SILENCE);
            if (Me == Role.Host && !peer.joined && Now() - peer.since > GREETING) gone = true;
            if (gone) { Drop(peer); if (!Alive) return; }
        }
    }

    private static Peer Meet(TcpClient client)
    {
        client.NoDelay = true;
        client.Client.Blocking = false;
        return new Peer { client = client };
    }

    private void Dial()
    {
        if (!connecting.IsCompleted)
        {
            if (Now() - dialedAt > DIAL) Fail("접속이 안 됩니다. IP 주소와 방화벽을 확인하세요", End.Refused);
            return;
        }
        try
        {
            dialing.EndConnect(connecting);
            connecting = null;
            var host = Meet(dialing);
            host.role = Role.Host;
            peers.Add(host);
            Status = "인사하는 중";
            Send(host, $"HELLO {version} {(int)Me} {(Token.Length > 0 ? Token : "-")}");
        }
        catch (SocketException) { Fail("없는 방입니다. 방이 열려 있는지, IP가 맞는지 확인하세요", End.Refused); }
        catch (ObjectDisposedException) { Fail("접속이 끊겼습니다", End.Refused); }
    }

    private bool Read(Peer peer)
    {
        int limit = Me == Role.Host ? FROM_CLIENT : FROM_HOST;
        try
        {
            var socket = peer.client.Client;
            while (socket.Poll(0, SelectMode.SelectRead))
            {
                if (socket.Available == 0) { Lines(peer); return false; } // 상대가 끊었다. 마지막 인사는 읽는다
                if (peer.filled == peer.inbox.Length)
                {
                    if (peer.inbox.Length >= limit * 2) break; // 받은 것부터 처리한다
                    Array.Resize(ref peer.inbox, peer.inbox.Length * 2);
                }
                int got = socket.Receive(peer.inbox, peer.filled, peer.inbox.Length - peer.filled, SocketFlags.None);
                if (got == 0) return false;
                peer.filled += got;
                peer.heard = Now();
            }
        }
        catch (SocketException e) { if (e.SocketErrorCode != SocketError.WouldBlock) return false; }
        catch (ObjectDisposedException) { return false; }
        return Lines(peer);
    }

    private bool Lines(Peer peer)
    {
        int limit = Me == Role.Host ? FROM_CLIENT : FROM_HOST;
        int from = 0, handled = 0;
        bool fine = true;
        while (fine)
        {
            int end = Array.IndexOf(peer.inbox, (byte)'\n', from, peer.filled - from);
            if (end < 0) { fine = peer.filled - from <= limit; break; } // 줄 바꿈 없이 긴 글은 받지 않는다
            // 한꺼번에 쏟아지는 줄은 다음 Tick으로 미룬다.
            if (Me == Role.Host && ++handled > LINES_PER_TICK) break;
            fine = end - from <= limit && Handle(peer, Encoding.ASCII.GetString(peer.inbox, from, end - from));
            from = end + 1;
            if (!Alive) return false;
        }
        if (from > 0)
        {
            peer.filled -= from;
            Buffer.BlockCopy(peer.inbox, from, peer.inbox, 0, peer.filled);
        }
        return fine;
    }

    private bool Handle(Peer peer, string line)
    {
        if (line == "PING") return true;
        var part = line.Split(' ');
        int First() => part.Length > 1 && int.TryParse(part[1], out int v) ? v : -1;
        if (Me == Role.Host) return HandleClient(peer, line, part, First());

        switch (part[0])
        {
            case "WELCOME":
                if (part.Length > 1) Token = part[1];
                if (part.Length > 2 && int.TryParse(part[2], out int given) && given >= 0 && given < SEATS) Seat = given;
                Status = Me == Role.Watcher ? "관전자로 들어왔습니다" : "방에 들어왔습니다";
                iconReady = true;
                if (MyIcon.Length > 0) Send(peer, "ICON " + MyIcon);
                break;
            case "ICONS":
                if (part.Length != 6) break;
                for (int s = 0; s < SEATS; s++) icons[s] = From(part[1 + s]);
                watcherIcons.Clear();
                if (part[5] != "none")
                    foreach (var word in part[5].Split(','))
                        if (watcherIcons.Count < MAX_WATCHERS) watcherIcons.Add(From(word));
                break;
            case "NO":
                Fail(line.EndsWith("version") ? "게임 버전이 달라 들어갈 수 없습니다" : line.EndsWith("busy") ? "이미 경기 중인 방입니다. 관전으로는 들어갈 수 있습니다" : "자리가 꽉 찼습니다", End.Refused);
                return false;
            case "BYE": Fail("방장이 방을 닫았습니다", End.HostLeft); return false;
            case "ROOM":
                if (part.Length < 6 || part[5].Length != SEATS) break;
                Watchers = int.TryParse(part[2], out int n) ? n : 0;
                DelayWatchers = part[3] == "1";
                TeamGame = part[4] == "1";
                Layout = part[5];
                HostWatching = part.Length > 6 && part[6] == "1";
                if (Me == Role.Guest) MyReady = Layout[Seat] == '4';
                if (part.Length > 7 && part[7].Length == 2)
                    for (int s = 0; s < 2; s++) Lanes[s] = part[7][s] == '1' ? 1 : 0;
                break;
            case "SEAT": if (First() >= 0 && First() < SEATS) Seat = First(); break;
            case "REVEAL":
                if (part.Length == 3 && int.TryParse(part[1], out int a) && int.TryParse(part[2], out int b))
                { HostRace = a; GuestRace = b; Revealed = true; revealedAt = Now(); Status = "종족이 공개되었습니다"; }
                break;
            case "RESET": // 누가 나갔다. 고른 종족은 두고 준비만 다시 한다
                MyReady = Revealed = false;
                HostRace = GuestRace = -1;
                Status = "누군가 나가 다시 준비합니다";
                break;
            case "AGAIN": hostAgain = true; break;
            case "LOBBY":
                Clear();
                Playing = false;
                Status = "대기실로 돌아왔습니다";
                Match.Enqueue(line);
                break;
            case "START": Playing = true; MyAgain = hostAgain = false; Match.Enqueue(line); break;
            case "OVER": Playing = false; Match.Enqueue(line); break;
            case "SNAP": case "STATS": case "CUE": case "TOAST": case "PING": case "GO": case "SKINS": Match.Enqueue(line); break;
        }
        return true;
    }

    private bool HandleClient(Peer peer, string line, string[] part, int first)
    {
        if (!peer.joined)
        {
            if (part.Length != 4 || part[0] != "HELLO") return false;
            if (part[1] != version) { Refuse(peer, "NO version"); return false; }
            var role = part[2] == "2" ? Role.Watcher : Role.Guest;
            // 쓰던 표를 가진 사람은 제자리로 돌아온다(경기 중에 끊겼거나 결과를 못 받았다).
            int old = -1;
            for (int s = 0; s < SEATS; s++)
                if (tokens[s] == part[3] && At(s) == null && !left[s]) old = s;
            int seat = -1;
            bool back = false;
            if (role == Role.Watcher)
            {
                if (Watchers >= MAX_WATCHERS) { Refuse(peer, "NO full"); return false; }
            }
            else
            {
                if (old >= 0 && (Playing || lastOver != null)) { seat = old; back = !Playing; }
                else if (Playing) { Refuse(peer, "NO busy"); return false; }
                else
                    for (int s = 0; s < SEATS && seat < 0; s++)
                        if (Open(s) && At(s) == null) seat = s;
                if (seat < 0) { Refuse(peer, "NO full"); return false; }
                if (seat != old) tokens[seat] = Guid.NewGuid().ToString("N");
                if (seat == 1) Token = tokens[1];
                peer.seat = seat;
            }
            peer.role = role;
            peer.joined = true;
            Send(peer, role == Role.Guest ? $"WELCOME {tokens[seat]} {seat}" : "WELCOME");
            Refresh();
            if (back) Send(peer, lastOver);
            if (role == Role.Watcher && running != null) { Send(peer, running); peer.streaming = true; }
            if (Revealed) Send(peer, $"REVEAL {HostRace} {GuestRace}");
            if (!Playing) Status = HasGuest ? "상대가 들어왔습니다" : "상대를 기다립니다";
            return true;
        }
        if (part[0] == "ICON")
        {
            string icon = part.Length == 2 ? From(part[1]) : "";
            if (icon != peer.icon) { peer.icon = icon; Refresh(); }
            return true;
        }
        if (peer.role != Role.Guest) return line != "BYE"; // 관전자가 보내는 것은 아이콘만 듣는다.
        switch (part[0])
        {
            case "RACE":
                if (Revealed || peer.ready || first < 0 || first > RANDOM_RACE) break;
                peer.race = first;
                Refresh();
                break;
            case "READY":
                if (Revealed || Captain(peer.seat) && peer.race < 0) break;
                peer.ready = first == 1;
                Refresh();
                TryReveal();
                break;
            case "MOVE":
                if (Playing || Revealed || peer.ready || first < 0 || first >= SEATS || !Open(first) || At(first) != null) break;
                Reseat(peer, first);
                Refresh();
                break;
            case "CMD":
                if (Playing && line.Length > 4 && Commands.Count < 600) Commands.Enqueue((peer.seat, line.Substring(4)));
                break;
            case "LOADED": if (Playing) peer.loaded = true; break;
            case "AGAIN": if (!Playing) peer.again = true; break;
            case "LOBBY": if (!Playing) ToLobby(); break;
            case "BYE": left[peer.seat] = true; return false;
        }
        return true;
    }

    private string RoomLine() => $"ROOM {(HasGuest ? 1 : 0)} {Watchers} {(DelayWatchers ? 1 : 0)} {(TeamGame ? 1 : 0)} {Layout} {(HostWatching ? 1 : 0)} {Lanes[0]}{Lanes[1]}";

    private void Broadcast(string line)
    {
        foreach (var peer in peers)
            if (peer.joined) Send(peer, line);
    }

    // 줄을 세워 두고 받을 수 있는 만큼만 보낸다. 느린 상대 때문에 게임이 멈추지 않는다.
    private static void Send(Peer peer, string line)
    {
        if (peer == null || peer.broken) return;
        var bytes = Encoding.ASCII.GetBytes(line + "\n");
        peer.outbox.Enqueue(bytes);
        peer.waiting += bytes.Length;
        if (!Flush(peer)) peer.broken = true;
    }

    private static bool Flush(Peer peer)
    {
        if (peer.broken || peer.waiting > HOPELESS) return false;
        try
        {
            while (peer.outbox.Count > 0)
            {
                var bytes = peer.outbox.Peek();
                int done = peer.client.Client.Send(bytes, peer.sent, bytes.Length - peer.sent, SocketFlags.None);
                peer.sent += done;
                peer.waiting -= done;
                if (peer.sent < bytes.Length) return true;
                peer.sent = 0;
                peer.outbox.Dequeue();
            }
        }
        catch (SocketException e) { return e.SocketErrorCode == SocketError.WouldBlock || e.SocketErrorCode == SocketError.NoBufferSpaceAvailable; }
        catch (ObjectDisposedException) { return false; }
        catch (NullReferenceException) { return false; } // 이미 닫힌 연결
        return true;
    }

    private static void Refuse(Peer peer, string line) => Send(peer, line);

    private void Drop(Peer peer)
    {
        peer.client.Close();
        peers.Remove(peer);
        if (Me != Role.Host) { if (Alive) Fail("방과 연결이 끊겼습니다", End.Lost); return; }
        if (!peer.joined) return;
        if (peer.role == Role.Guest && !Playing)
        {
            // 준비를 풀고 다시 맞춘다. 고른 종족은 남는다.
            Revealed = MyReady = false;
            foreach (var p in peers) p.ready = false;
            HostRace = GuestRace = -1;
            Status = "상대가 나갔습니다. 다시 기다립니다";
            Broadcast("RESET");
        }
        Refresh();
    }

    private void Fail(string why, End how)
    {
        Status = why;
        Ended = how;
        Close();
    }

    private void Close()
    {
        Alive = false;
        connecting = null;
        listener?.Stop();
        listener = null;
        dialing?.Close();
        foreach (var peer in peers) peer.client.Close();
        peers.Clear();
    }

    // 스스로 나간다: 끊긴 것과 구별되게 인사를 남긴다.
    public void Dispose()
    {
        if (!Alive) return;
        foreach (var peer in peers) Send(peer, "BYE");
        Close();
    }
}
