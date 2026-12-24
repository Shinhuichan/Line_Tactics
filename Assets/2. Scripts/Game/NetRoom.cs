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
    public bool HasGuest { get; private set; }
    public int Watchers { get; private set; }
    public int MyRace { get; private set; } = -1;
    public bool RivalPicked { get; private set; } // 상대가 종족을 골랐다(무엇인지는 모른다)
    public bool MyReady { get; private set; }
    public bool RivalReady { get; private set; }
    public bool Revealed { get; private set; }
    public int HostRace { get; private set; } = -1;
    public int GuestRace { get; private set; } = -1;
    public bool MyAgain { get; private set; }
    public bool RivalAgain { get; private set; }
    public bool Playing { get; private set; }     // 호스트: 경기 중. 상대 자리는 떠난 사람에게만 돌려준다
    public bool GuestLeft { get; private set; }   // 끊긴 것이 아니라 스스로 나갔다
    public bool DelayWatchers { get; private set; } = true;
    public bool TeamGame { get; private set; } // 2대2: 두 사람이 각각 아군 BOT과 한 편
    private const string PROTOCOL = "+n2";      // 주고받는 글의 형식이 바뀌면 올린다
    public string Token { get; private set; } = ""; // 끊긴 상대가 제자리로 돌아올 때 보이는 표

    // 둘 다 준비한 뒤 시작까지 남은 초. 세는 중이 아니면 0
    public double CountLeft => Revealed && !Playing ? Math.Max(0, revealedAt + COUNTDOWN - Now()) : 0;
    public bool CountedDown => Me == Role.Host && Revealed && !Playing && !begun && HasGuest && Now() >= revealedAt + COUNTDOWN;

    // 호스트가 받은 상대의 명령, 상대와 관전자가 받은 경기 줄
    public readonly Queue<string> Commands = new Queue<string>();
    public readonly Queue<string> Match = new Queue<string>();

    private readonly string version;
    private TcpListener listener;
    private readonly List<Peer> peers = new List<Peer>();
    private IAsyncResult connecting;
    private TcpClient dialing;
    private double dialedAt, revealedAt, pinged;
    private bool begun; // 이번 공개로 이미 시작했다
    private int rivalRace = -1; // 호스트만 안다. 공개 전에는 아무에게도 보내지 않는다.

    // 관전자에게 갈 줄을 시각과 함께 쌓아 둔다. 두 선수가 관전자를 통해 정보를 얻지 못하게 늦게 보낸다.
    private readonly Queue<(double at, string line)> late = new Queue<(double, string)>();
    private string running; // 관전 흐름에서 지금 진행 중인 경기의 시작 줄
    private string lastOver; // 호스트: 방금 끝난 판의 결과. 끊겼던 상대가 늦게 돌아오면 알려 준다

    private NetRoom(string version) { this.version = version.Replace(' ', '_') + PROTOCOL; }

    public static NetRoom Open(string version, int port = PORT)
    {
        var room = new NetRoom(version) { Me = Role.Host };
        try
        {
            room.listener = new TcpListener(IPAddress.Any, port);
            room.listener.Start();
            room.Status = "상대를 기다립니다";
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
    public void PickRace(int race)
    {
        if (!Alive || Revealed || MyReady || Me == Role.Watcher || race < 0 || race > 2) return;
        MyRace = race;
        if (Me == Role.Guest) ToHost("RACE " + race);
        else Broadcast("PICKED");
    }

    // 종족을 고른 뒤에만 준비할 수 있다. 둘 다 준비하면 종족이 함께 공개되고 곧 시작한다.
    public void SetReady(bool on)
    {
        if (!Alive || Revealed || Me == Role.Watcher || MyRace < 0) return;
        MyReady = on;
        if (Me == Role.Guest) ToHost("READY " + (on ? 1 : 0));
        else { Broadcast("READY " + (on ? 1 : 0)); TryReveal(); }
    }

    private void TryReveal()
    {
        if (Revealed || !HasGuest || !MyReady || !RivalReady || rivalRace < 0) return;
        HostRace = MyRace;
        GuestRace = rivalRace;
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
        Broadcast(RoomLine());
    }

    // 방장: 1대1과 2대2를 바꾼다. 누군가 준비한 뒤에는 바꾸지 않는다.
    public void SetTeam(bool on)
    {
        if (!Alive || Me != Role.Host || Playing || Revealed || MyReady || RivalReady) return;
        TeamGame = on;
        Broadcast(RoomLine());
    }

    // ───────── 경기 ─────────
    // 호스트: 경기가 시작되었다. 시작 줄은 관전 흐름에도 들어간다.
    public void Begin(string line)
    {
        Playing = begun = true;
        lastOver = null;
        GuestLeft = MyAgain = RivalAgain = false;
        Commands.Clear();
        ToGuest(line);
        ToWatchers(line);
    }

    public void Finish(string over = null)
    {
        Playing = false;
        lastOver = over;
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
        if (Me == Role.Guest) ToHost("AGAIN"); else ToGuest("AGAIN");
    }

    // 결과 화면에서: 대기실로. 호스트가 두 사람을 함께 데려간다.
    public void ToLobby()
    {
        if (!Alive || Me == Role.Watcher || Playing) return;
        if (Me == Role.Guest) { ToHost("LOBBY"); return; }
        Clear();
        lastOver = null;
        ToGuest("LOBBY");
        ToWatchers("LOBBY");
        Match.Enqueue("LOBBY");
        Status = HasGuest ? "상대가 들어왔습니다" : "상대를 기다립니다";
    }

    private void Clear()
    {
        rivalRace = MyRace = HostRace = GuestRace = -1;
        MyReady = RivalReady = RivalPicked = Revealed = MyAgain = RivalAgain = GuestLeft = false;
    }

    public void ToHost(string line)
    {
        if (peers.Count > 0 && Me != Role.Host) Send(peers[0], line);
    }

    // droppable: 밀려 있으면 버려도 되는 줄(다음 상태가 곧 온다)
    public void ToGuest(string line, bool droppable = false)
    {
        foreach (var peer in peers)
            if (peer.joined && peer.role == Role.Guest && !(droppable && peer.waiting > CONGESTED)) Send(peer, line);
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
            if (stale && (item.line.StartsWith("CUE") || item.line.StartsWith("SNAP") && late.Count > 0 && late.Peek().line.StartsWith("SNAP"))) continue;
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
                Status = Me == Role.Watcher ? "관전자로 들어왔습니다" : "방에 들어왔습니다";
                break;
            case "NO":
                Fail(line.EndsWith("version") ? "게임 버전이 달라 들어갈 수 없습니다" : line.EndsWith("busy") ? "이미 경기 중인 방입니다. 관전으로는 들어갈 수 있습니다" : "자리가 꽉 찼습니다", End.Refused);
                return false;
            case "BYE": Fail("방장이 방을 닫았습니다", End.HostLeft); return false;
            case "ROOM":
                if (part.Length < 4) break;
                HasGuest = First() == 1;
                Watchers = int.TryParse(part[2], out int n) ? n : 0;
                DelayWatchers = part[3] == "1";
                TeamGame = part.Length > 4 && part[4] == "1";
                break;
            case "PICKED": RivalPicked = true; break;
            case "READY": RivalReady = First() == 1; break;
            case "REVEAL":
                if (part.Length == 3 && int.TryParse(part[1], out int a) && int.TryParse(part[2], out int b))
                { HostRace = a; GuestRace = b; Revealed = true; revealedAt = Now(); Status = "종족이 공개되었습니다"; }
                break;
            case "RESET": Clear(); Status = "상대가 나가 다시 고릅니다"; break;
            case "AGAIN": RivalAgain = true; break;
            case "LOBBY":
                Clear();
                Playing = false;
                Status = "대기실로 돌아왔습니다";
                Match.Enqueue(line);
                break;
            case "START": Playing = true; MyAgain = RivalAgain = false; Match.Enqueue(line); break;
            case "OVER": Playing = false; Match.Enqueue(line); break;
            case "SNAP": case "STATS": case "CUE": case "TOAST": Match.Enqueue(line); break;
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
            if (role == Role.Watcher ? Watchers >= MAX_WATCHERS : HasGuest) { Refuse(peer, "NO full"); return false; }
            // 경기 중에는 끊긴 그 사람만 상대 자리로 돌아온다.
            if (role == Role.Guest && Playing && (GuestLeft || part[3] != Token)) { Refuse(peer, "NO busy"); return false; }
            peer.role = role;
            peer.joined = true;
            Count();
            bool back = role == Role.Guest && !Playing && lastOver != null && part[3] == Token; // 결과를 못 받은 상대
            if (role == Role.Guest && !Playing && !back) Token = Guid.NewGuid().ToString("N");
            Send(peer, role == Role.Guest ? "WELCOME " + Token : "WELCOME");
            Broadcast(RoomLine());
            if (back) Send(peer, lastOver);
            if (role == Role.Guest)
            {
                if (MyRace >= 0) Send(peer, "PICKED");
                if (MyReady) Send(peer, "READY 1");
            }
            else if (running != null) { Send(peer, running); peer.streaming = true; }
            if (Revealed) Send(peer, $"REVEAL {HostRace} {GuestRace}");
            if (!Playing) Status = HasGuest ? "상대가 들어왔습니다" : "상대를 기다립니다";
            return true;
        }
        if (peer.role != Role.Guest) return line != "BYE"; // 관전자가 보내는 것은 듣지 않는다.
        switch (part[0])
        {
            case "RACE":
                if (Revealed || RivalReady || first < 0 || first > 2) break;
                rivalRace = first;
                RivalPicked = true;
                break;
            case "READY":
                if (Revealed || rivalRace < 0) break;
                RivalReady = first == 1;
                TryReveal();
                break;
            case "CMD":
                if (Playing && line.Length > 4 && Commands.Count < 200) Commands.Enqueue(line.Substring(4));
                break;
            case "AGAIN": if (!Playing) RivalAgain = true; break;
            case "LOBBY": if (!Playing) ToLobby(); break;
            case "BYE": GuestLeft = true; return false;
        }
        return true;
    }

    private string RoomLine() => $"ROOM {(HasGuest ? 1 : 0)} {Watchers} {(DelayWatchers ? 1 : 0)} {(TeamGame ? 1 : 0)}";

    private void Count()
    {
        HasGuest = peers.Exists(p => p.joined && p.role == Role.Guest);
        Watchers = peers.FindAll(p => p.joined && p.role == Role.Watcher).Count;
    }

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
        Count();
        if (peer.role == Role.Guest)
        {
            RivalAgain = false;
            if (!Playing)
            {
                // 고른 종족을 지우고 처음부터 다시 고른다. 내 종족은 남긴다.
                rivalRace = -1;
                RivalReady = RivalPicked = Revealed = MyReady = false;
                HostRace = GuestRace = -1;
                Status = "상대가 나갔습니다. 다시 기다립니다";
                Broadcast("RESET");
            }
        }
        Broadcast(RoomLine());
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
