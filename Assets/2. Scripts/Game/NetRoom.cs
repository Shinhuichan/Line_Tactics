using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

// 같은 공유기 안에서 IP로 만나는 방. 방 만든 PC(호스트), 상대 1명, 관전자 4명까지.
// 지금은 접속, 버전 확인, 종족 고르기까지만 한다. 전투 상태 전송은 다음 단계.
// Unity에 기대지 않아 모의 시험에서 그대로 돌릴 수 있다. 화면은 매 프레임 Tick을 부른다.
public sealed class NetRoom : IDisposable
{
    public enum Role { Host, Guest, Watcher }
    public const int PORT = 27015, MAX_WATCHERS = 4;

    private sealed class Peer
    {
        public TcpClient client;
        public Role role;
        public bool joined;
        public int age; // 인사 없이 지난 Tick 수
        public readonly StringBuilder buffer = new StringBuilder();
    }

    public Role Me { get; private set; }
    public string Status { get; private set; } = "";
    public bool Alive { get; private set; } = true;
    public bool HasGuest { get; private set; }
    public int Watchers { get; private set; }
    public int MyRace { get; private set; } = -1;
    public bool RivalReady { get; private set; }
    public bool Revealed { get; private set; }
    public int HostRace { get; private set; } = -1;
    public int GuestRace { get; private set; } = -1;

    private readonly string version;
    private TcpListener listener;
    private readonly List<Peer> peers = new List<Peer>();
    private IAsyncResult connecting;
    private TcpClient dialing;
    private int waited;
    private int rivalRace = -1; // 호스트만 안다. 공개 전에는 아무에게도 보내지 않는다.

    private NetRoom(string version) { this.version = version.Replace(' ', '_'); }

    public static NetRoom Open(string version, int port = PORT)
    {
        var room = new NetRoom(version) { Me = Role.Host };
        try
        {
            room.listener = new TcpListener(IPAddress.Any, port);
            room.listener.Start();
            room.Status = "상대를 기다립니다";
        }
        catch (SocketException) { room.Fail("방을 만들 수 없습니다. 같은 PC에 방이 이미 열려 있는지 확인하세요"); }
        return room;
    }

    public static NetRoom Join(string version, string address, bool watch, int port = PORT)
    {
        var room = new NetRoom(version) { Me = watch ? Role.Watcher : Role.Guest };
        if (!IPAddress.TryParse(address, out var ip)) { room.Fail("IP 주소 형식이 아닙니다 (예: 192.168.0.5)"); return room; }
        room.dialing = new TcpClient(ip.AddressFamily);
        room.connecting = room.dialing.BeginConnect(ip, port, null, null);
        room.Status = "접속하는 중";
        return room;
    }

    // 이 PC의 공유기 안 주소
    public static string LocalAddress()
    {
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

    public void PickRace(int race)
    {
        if (!Alive || Revealed || Me == Role.Watcher || race < 0 || race > 2) return;
        MyRace = race;
        if (Me == Role.Guest) Send(peers.Count > 0 ? peers[0] : null, "RACE " + race);
        else
        {
            Broadcast("READY");
            TryReveal();
        }
    }

    public void Tick()
    {
        if (!Alive) return;
        if (connecting != null) { Dial(); return; }
        while (listener != null && listener.Pending())
            peers.Add(new Peer { client = listener.AcceptTcpClient() });
        for (int i = peers.Count - 1; i >= 0; i--)
        {
            var peer = peers[i];
            if (!Read(peer) || (Me == Role.Host && !peer.joined && ++peer.age > 600)) { Drop(peer); if (!Alive) return; }
        }
    }

    private void Dial()
    {
        if (!connecting.IsCompleted)
        {
            if (++waited > 600) Fail("접속이 안 됩니다. IP 주소와 방화벽을 확인하세요");
            return;
        }
        try
        {
            dialing.EndConnect(connecting);
            connecting = null;
            var host = new Peer { client = dialing, role = Role.Host };
            peers.Add(host);
            Status = "인사하는 중";
            Send(host, $"HELLO {version} {(int)Me}");
        }
        catch (SocketException) { Fail("접속이 거절되었습니다. 방이 열려 있는지 확인하세요"); }
    }

    private bool Read(Peer peer)
    {
        try
        {
            var socket = peer.client.Client;
            if (socket.Poll(0, SelectMode.SelectRead))
            {
                int ready = socket.Available;
                if (ready == 0) return false; // 상대가 끊었다
                var bytes = new byte[Math.Min(ready, 4096)];
                int got = socket.Receive(bytes);
                peer.buffer.Append(Encoding.ASCII.GetString(bytes, 0, got));
            }
        }
        catch (SocketException) { return false; }
        catch (ObjectDisposedException) { return false; }

        while (true)
        {
            string all = peer.buffer.ToString();
            int end = all.IndexOf('\n');
            if (end < 0) return all.Length <= 256; // 줄 바꿈 없이 긴 글은 받지 않는다
            peer.buffer.Remove(0, end + 1);
            if (!Handle(peer, all.Substring(0, end))) return false;
        }
    }

    private bool Handle(Peer peer, string line)
    {
        var part = line.Split(' ');
        int First() => part.Length > 1 && int.TryParse(part[1], out int v) ? v : -1;
        if (Me == Role.Host)
        {
            if (!peer.joined)
            {
                if (part.Length != 3 || part[0] != "HELLO") return false;
                if (part[1] != version) { Send(peer, "NO version"); return false; }
                var role = part[2] == "2" ? Role.Watcher : Role.Guest;
                if (role == Role.Guest ? HasGuest : Watchers >= MAX_WATCHERS) { Send(peer, "NO full"); return false; }
                peer.role = role;
                peer.joined = true;
                Count();
                Send(peer, "WELCOME");
                Broadcast($"ROOM {(HasGuest ? 1 : 0)} {Watchers}");
                if (MyRace >= 0) Send(peer, "READY");
                if (Revealed) Send(peer, $"REVEAL {HostRace} {GuestRace}");
                Status = HasGuest ? "상대가 들어왔습니다" : "상대를 기다립니다";
                return true;
            }
            // 관전자가 보내는 것은 듣지 않는다.
            if (peer.role == Role.Guest && part[0] == "RACE" && !Revealed && First() >= 0 && First() <= 2)
            {
                rivalRace = First();
                RivalReady = true;
                TryReveal();
            }
            return true;
        }

        switch (part[0])
        {
            case "WELCOME": Status = Me == Role.Watcher ? "관전자로 들어왔습니다" : "방에 들어왔습니다"; break;
            case "NO": Fail(line.EndsWith("version") ? "게임 버전이 달라 들어갈 수 없습니다" : "자리가 없습니다"); break;
            case "ROOM":
                HasGuest = First() == 1;
                Watchers = part.Length > 2 && int.TryParse(part[2], out int n) ? n : 0;
                break;
            case "READY": RivalReady = true; break;
            case "REVEAL":
                if (part.Length == 3 && int.TryParse(part[1], out int a) && int.TryParse(part[2], out int b))
                { HostRace = a; GuestRace = b; Revealed = true; Status = "종족이 공개되었습니다"; }
                break;
        }
        return true;
    }

    private void TryReveal()
    {
        if (Revealed || MyRace < 0 || rivalRace < 0) return;
        HostRace = MyRace;
        GuestRace = rivalRace;
        Revealed = true;
        Status = "종족이 공개되었습니다";
        Broadcast($"REVEAL {HostRace} {GuestRace}");
    }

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

    private static void Send(Peer peer, string line)
    {
        if (peer == null) return;
        try { peer.client.Client.Send(Encoding.ASCII.GetBytes(line + "\n")); }
        catch (SocketException) { } // 끊긴 것은 다음 Tick의 읽기에서 정리한다
        catch (ObjectDisposedException) { }
    }

    private void Drop(Peer peer)
    {
        peer.client.Close();
        peers.Remove(peer);
        if (Me != Role.Host) { if (Alive) Fail("방과 연결이 끊겼습니다"); return; }
        if (!peer.joined) return;
        Count();
        if (peer.role == Role.Guest)
        {
            rivalRace = -1;
            RivalReady = Revealed = false;
            HostRace = GuestRace = -1;
            Status = "상대가 나갔습니다. 다시 기다립니다";
        }
        Broadcast($"ROOM {(HasGuest ? 1 : 0)} {Watchers}");
    }

    private void Fail(string why)
    {
        Status = why;
        Dispose();
    }

    public void Dispose()
    {
        Alive = false;
        connecting = null;
        listener?.Stop();
        listener = null;
        dialing?.Close();
        foreach (var peer in peers) peer.client.Close();
        peers.Clear();
    }
}
