using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

// 함께 하기의 방 목록. 같은 Wi-Fi의 방은 UDP로 물어 찾고, 인터넷 방은 LobbyGate(Unity Lobby)가 가져온다.
// Unity에 기대지 않아 모의 시험에서 그대로 돌릴 수 있다. 밖에서 온 글은 믿지 않고 걸러 담는다.
public sealed class RoomAd
{
    public const int NAME_LENGTH = 12;

    public string name = "", icon = "", version = "";
    public bool team, playing;
    public int open, watch;            // 빈 선수 자리, 빈 관전 자리
    public string code = "";           // 인터넷 방의 코드. 같은 Wi-Fi 방이면 ""
    public string address = "";        // 같은 Wi-Fi 방의 IP
    public int port;
    public string id = "";             // 같은 Wi-Fi의 답은 주소가 둘 이상일 수 있어 방마다 번호를 붙인다
    public double seen;

    public bool Internet => code.Length > 0;
    public string Key => Internet ? code : id.Length > 0 ? id : address + ":" + port;
    // 화면이 다시 그려야 하는지 가리는 글
    public string Sign => $"{Key}|{name}|{icon}|{team}|{playing}|{open}|{watch}";

    public static string CleanName(string text)
    {
        var made = new StringBuilder();
        foreach (char c in text ?? "")
        {
            if (made.Length >= NAME_LENGTH) break;
            if (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.' || c == '!' || c == '?') made.Append(c);
        }
        return made.ToString().Trim();
    }

    private static string Pack(string text) => text.Length == 0 ? "-" : Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private static string Unpack(string word)
    {
        if (word == "-" || word.Length > 80) return "";
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(word)); }
        catch (FormatException) { return ""; }
    }

    // 로비 자료와 같은 Wi-Fi의 답에 쓰는 한 줄
    public string Encode() => $"LTR1 {port} {(team ? 1 : 0)} {open} {watch} {(playing ? 1 : 0)} {(NetRoom.GoodIcon(icon) ? icon : "-")} {Pack(CleanName(name))} {Pack(version)} {(id.Length > 0 ? id : "-")}";

    public static bool TryDecode(string line, out RoomAd ad)
    {
        ad = null;
        if (line == null || line.Length > 400) return false;
        var part = line.Split(' ');
        if (part.Length != 10 || part[9].Length > 32 || part[0] != "LTR1") return false;
        if (!int.TryParse(part[1], out int port) || port < 0 || port > 65535) return false;
        if (!int.TryParse(part[3], out int open) || !int.TryParse(part[4], out int watch)) return false;
        ad = new RoomAd
        {
            port = port, team = part[2] == "1", playing = part[5] == "1",
            open = Math.Max(0, Math.Min(open, NetRoom.SEATS - 1)), watch = Math.Max(0, Math.Min(watch, NetRoom.MAX_WATCHERS)),
            icon = NetRoom.GoodIcon(part[6]) && part[6] != "-" ? part[6] : "",
            name = CleanName(Unpack(part[7])), version = Unpack(part[8]), id = part[9] == "-" ? "" : part[9]
        };
        return true;
    }

    // 지금 방의 사정
    public static RoomAd Of(NetRoom room, string app, string name, int port)
    {
        int open = 0;
        for (int s = 1; s < NetRoom.SEATS; s++)
            if (room.Layout[s] == '1') open++;
        bool playing = room.Playing || room.Revealed;
        return new RoomAd
        {
            name = CleanName(name), icon = room.MyIcon, version = NetRoom.VersionOf(app), team = room.TeamGame, playing = playing,
            open = playing ? 0 : open, watch = Math.Max(0, NetRoom.MAX_WATCHERS - room.Watchers), port = port
        };
    }
}

// 인터넷 방 목록. UnityLobby가 채운다. 비어 있으면(모의 시험) 인터넷 방은 나오지 않는다.
public static class LobbyGate
{
    public sealed class Search
    {
        public bool Done;
        public readonly List<RoomAd> Rooms = new List<RoomAd>();
        public string Words = ""; // 실패한 까닭
    }

    public static Action<RoomAd> Publish; // 내 방을 올리거나 고친다. 자주 불러도 된다
    public static Action Withdraw;        // 내 방을 내린다
    public static Func<Search> Find;
}

// 같은 Wi-Fi: 방장은 묻는 소리에 답한다.
public sealed class LanBeacon : IDisposable
{
    public const int PORT = 27016;
    public const string ASK = "LTQ1";
    private readonly Socket socket;
    private readonly byte[] inbox = new byte[512];
    private readonly string id = Guid.NewGuid().ToString("N").Substring(0, 8);

    public LanBeacon(int port = PORT)
    {
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
        }
        catch (SocketException) { socket?.Close(); socket = null; } // 목록에만 안 보일 뿐, IP로는 들어올 수 있다
    }

    public void Tick(RoomAd ad)
    {
        if (socket == null) return;
        ad.id = id;
        try
        {
            for (int i = 0; i < 16 && socket.Available > 0; i++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int got = socket.ReceiveFrom(inbox, ref from);
                if (Encoding.ASCII.GetString(inbox, 0, got) == ASK) socket.SendTo(Encoding.ASCII.GetBytes(ad.Encode()), from);
            }
        }
        catch (SocketException) { }
    }

    public void Dispose() => socket?.Close();
}

// 같은 Wi-Fi: 묻고 답을 모은다.
public sealed class LanScan : IDisposable
{
    private const double KEEP = 5;
    private Socket socket;
    private readonly byte[] inbox = new byte[1024];
    private readonly Dictionary<string, RoomAd> found = new Dictionary<string, RoomAd>();
    private readonly List<IPAddress> targets = new List<IPAddress>();
    private readonly int port;

    public LanScan(int port = LanBeacon.PORT)
    {
        this.port = port;
        try { socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true }; }
        catch (SocketException) { socket = null; }
        targets.Add(IPAddress.Broadcast);
        targets.Add(IPAddress.Loopback); // 같은 PC에서 두 개를 띄운 때
        try
        {
            // 어떤 기기는 전체 방송을 내보내지 않아 그 망의 방송 주소에도 묻는다.
            foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                foreach (var info in card.GetIPProperties().UnicastAddresses)
                {
                    if (info.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(info.Address) || info.IPv4Mask == null) continue;
                    var a = info.Address.GetAddressBytes();
                    var m = info.IPv4Mask.GetAddressBytes();
                    for (int i = 0; i < 4; i++) a[i] |= (byte)~m[i];
                    targets.Add(new IPAddress(a));
                }
        }
        catch (Exception) { } // 기기에 따라 목록을 주지 않는다
    }

    public void Ask()
    {
        if (socket == null) return;
        var bytes = Encoding.ASCII.GetBytes(LanBeacon.ASK);
        foreach (var target in targets)
            try { socket.SendTo(bytes, new IPEndPoint(target, port)); }
            catch (SocketException) { }
    }

    public void Tick()
    {
        double now = NetRoom.Now();
        if (socket != null)
            try
            {
                for (int i = 0; i < 64 && socket.Available > 0; i++)
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int got = socket.ReceiveFrom(inbox, ref from);
                    if (!RoomAd.TryDecode(Encoding.ASCII.GetString(inbox, 0, got), out var ad) || ad.port == 0) continue;
                    ad.address = ((IPEndPoint)from).Address.ToString();
                    ad.seen = now;
                    found[ad.Key] = ad;
                }
            }
            catch (SocketException) { } // 앞서 보낸 곳에 아무도 없으면 읽을 때 알려 주는 기기가 있다
        List<string> gone = null;
        foreach (var pair in found)
            if (now - pair.Value.seen > KEEP) (gone ?? (gone = new List<string>())).Add(pair.Key);
        if (gone != null) foreach (var key in gone) found.Remove(key);
    }

    public IEnumerable<RoomAd> Rooms => found.Values;

    public void Dispose()
    {
        socket?.Close();
        socket = null;
    }
}

// 방 목록 화면이 떠 있는 동안 두 곳을 번갈아 묻고 한 목록으로 모은다.
public static class RoomBrowser
{
    private const double LAN_EVERY = 2, NET_EVERY = 5;
    private static LanScan scan;
    private static LobbyGate.Search search;
    private static double askedLan, askedNet, started;
    private static readonly List<RoomAd> online = new List<RoomAd>();

    public static readonly List<RoomAd> Rooms = new List<RoomAd>();
    public static string Words { get; private set; } = ""; // 인터넷 목록을 못 받은 까닭
    public static bool Searching { get; private set; }     // 아직 첫 답을 기다린다
    public static string Sign { get; private set; } = "";

    public static void Tick(string app)
    {
        double now = NetRoom.Now();
        if (scan == null)
        {
            scan = new LanScan();
            askedLan = askedNet = -100;
            started = now;
            Searching = true;
        }
        if (now - askedLan >= LAN_EVERY) { askedLan = now; scan.Ask(); }
        scan.Tick();
        if (search == null && LobbyGate.Find != null && now - askedNet >= NET_EVERY) { askedNet = now; search = LobbyGate.Find(); }
        if (search != null && search.Done)
        {
            online.Clear();
            if (search.Words.Length == 0) online.AddRange(search.Rooms);
            Words = search.Words;
            search = null;
            Searching = false;
        }
        if (now - started > (LobbyGate.Find == null ? 1 : 8)) Searching = false;
        Rooms.Clear();
        Rooms.AddRange(online);
        Rooms.AddRange(scan.Rooms);
        string version = NetRoom.VersionOf(app);
        Rooms.RemoveAll(r => r.version != version); // 게임 판이 다르면 들어갈 수 없다
        // 들어갈 수 있는 방이 위에, 같으면 이름 순
        Rooms.Sort((a, b) => a.playing != b.playing ? a.playing ? 1 : -1 : string.CompareOrdinal(a.name + a.Key, b.name + b.Key));
        var sign = new StringBuilder(Words).Append(Searching);
        foreach (var room in Rooms) sign.Append(room.Sign);
        Sign = sign.ToString();
    }

    public static void Refresh() => askedLan = askedNet = -100;

    public static void Stop()
    {
        if (scan == null) return;
        scan.Dispose();
        scan = null;
        search = null;
        online.Clear();
        Rooms.Clear();
        Words = Sign = "";
    }
}
