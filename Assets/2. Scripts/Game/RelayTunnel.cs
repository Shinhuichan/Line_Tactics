using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

// 중계 서버를 거치는 길 하나의 끝. Unity Relay가 이것을 구현하고, 모의 시험은 가짜를 끼운다.
// 보낸 차례대로 빠짐없이 도착해야 한다.
public interface IRelayLink : IDisposable
{
    void Update();                         // 매 프레임
    bool Broken { get; }                   // 중계 서버와의 자리를 잃었다
    int Connect();                         // 참가 쪽: 방장에게 새 연결
    bool Next(out RelayEvent happened);
    bool Send(int connection, byte[] data, int count); // 지금 보낼 수 없으면 false
    void Close(int connection);
}

public struct RelayEvent
{
    public enum Kind { Connected, Data, Disconnected }
    public Kind kind;
    public int connection;
    public byte[] data;
}

// 방(NetRoom)은 TCP만 안다. 이 PC 안의 TCP 연결과 중계 연결을 서로 이어 주면, 방은 고칠 것 없이 인터넷 너머에서도 돈다.
//   방장: 중계로 들어온 연결마다 자기 방(127.0.0.1)에 접속한다.
//   참가: 127.0.0.1에 문을 열고, 거기 접속해 오면 중계로 방장에게 잇는다.
public sealed class RelayTunnel : IDisposable
{
    public const int CHUNK = 1000; // 한 번에 보내는 조각(중계 패킷 하나에 들어가는 크기)
    private const int BUFFER = 16 * 1024, HOLD = 256 * 1024;

    private sealed class Pipe
    {
        public int connection;
        public TcpClient socket;
        public bool linked, closed;
        public readonly Queue<byte[]> down = new Queue<byte[]>(); // 중계 → 이 PC
        public int sent, held;
        public byte[] up = new byte[CHUNK];                       // 이 PC → 중계
        public int filled;
    }

    private readonly IRelayLink link;
    private readonly TcpListener door;
    private readonly int roomPort;
    private readonly List<Pipe> pipes = new List<Pipe>();
    public int Port { get; private set; } // 참가 쪽: 방이 접속할 곳
    public bool Broken => link.Broken;

    private RelayTunnel(IRelayLink link, TcpListener door, int roomPort)
    {
        this.link = link;
        this.door = door;
        this.roomPort = roomPort;
    }

    public static RelayTunnel Host(IRelayLink link, int roomPort) => new RelayTunnel(link, null, roomPort);

    public static RelayTunnel Client(IRelayLink link)
    {
        var door = new TcpListener(IPAddress.Loopback, 0); // 이 PC 안에서만 들어올 수 있다
        door.Start();
        return new RelayTunnel(link, door, 0) { Port = ((IPEndPoint)door.LocalEndpoint).Port };
    }

    private static Pipe Make(int connection, TcpClient socket)
    {
        socket.NoDelay = true;
        socket.ReceiveBufferSize = socket.SendBufferSize = BUFFER; // 밀리면 방이 곧 알아차리고 낡은 상태를 버린다
        socket.Client.Blocking = false;
        return new Pipe { connection = connection, socket = socket };
    }

    public void Tick()
    {
        while (door != null && door.Pending())
        {
            var socket = door.AcceptTcpClient();
            var pipe = Make(link.Connect(), socket);
            pipes.Add(pipe);
        }
        link.Update();
        while (link.Next(out var e))
        {
            var pipe = pipes.Find(p => p.connection == e.connection && !p.closed);
            switch (e.kind)
            {
                case RelayEvent.Kind.Connected:
                    if (pipe != null) pipe.linked = true;
                    else if (door == null) Accept(e.connection);
                    else link.Close(e.connection);
                    break;
                case RelayEvent.Kind.Data:
                    if (pipe == null) break;
                    pipe.down.Enqueue(e.data);
                    pipe.held += e.data.Length;
                    if (pipe.held > HOLD && door == null) End(pipe, true); // 방장에게 쏟아붓는 연결은 끊는다
                    break;
                case RelayEvent.Kind.Disconnected:
                    if (pipe == null) break;
                    Down(pipe); // 마지막 인사는 마저 전한다
                    End(pipe, false);
                    break;
            }
        }
        foreach (var pipe in pipes)
        {
            if (pipe.closed) continue;
            Down(pipe);
            if (!pipe.closed) Up(pipe);
        }
        pipes.RemoveAll(p => p.closed);
    }

    private void Accept(int connection)
    {
        try
        {
            var socket = new TcpClient(AddressFamily.InterNetwork);
            socket.ReceiveBufferSize = BUFFER;
            socket.Connect(IPAddress.Loopback, roomPort);
            var pipe = Make(connection, socket);
            pipe.linked = true;
            pipes.Add(pipe);
        }
        catch (SocketException) { link.Close(connection); } // 방이 닫혔다
    }

    private void Down(Pipe pipe)
    {
        try
        {
            while (pipe.down.Count > 0)
            {
                var data = pipe.down.Peek();
                int wrote = pipe.socket.Client.Send(data, pipe.sent, data.Length - pipe.sent, SocketFlags.None, out var error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success) { End(pipe, true); return; }
                pipe.sent += wrote;
                if (pipe.sent < data.Length) return;
                pipe.sent = 0;
                pipe.held -= data.Length;
                pipe.down.Dequeue();
            }
        }
        catch (ObjectDisposedException) { End(pipe, true); }
    }

    private void Up(Pipe pipe)
    {
        if (!pipe.linked) return; // 중계가 이어지기 전의 글은 소켓에 둔다
        try
        {
            var socket = pipe.socket.Client;
            while (true)
            {
                if (pipe.filled > 0)
                {
                    if (!link.Send(pipe.connection, pipe.up, pipe.filled)) return; // 중계가 밀렸다
                    pipe.filled = 0;
                }
                if (!socket.Poll(0, SelectMode.SelectRead)) return;
                if (socket.Available == 0) { End(pipe, true); return; }
                pipe.filled = socket.Receive(pipe.up, 0, CHUNK, SocketFlags.None);
                if (pipe.filled <= 0) { End(pipe, true); return; }
            }
        }
        catch (SocketException e) { if (e.SocketErrorCode != SocketError.WouldBlock) End(pipe, true); }
        catch (ObjectDisposedException) { End(pipe, true); }
    }

    private void End(Pipe pipe, bool tell)
    {
        if (pipe.closed) return;
        pipe.closed = true;
        pipe.socket.Close();
        if (tell) link.Close(pipe.connection);
    }

    public void Dispose()
    {
        // 남은 글(나간다는 인사)을 한 번 더 보낸다.
        Tick();
        foreach (var pipe in pipes) End(pipe, true);
        pipes.Clear();
        link.Update();
        door?.Stop();
        link.Dispose();
    }
}
