using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

// 인터넷 방: Unity Relay로 RelayGate와 IRelayLink를 채운다. 서버 컴퓨터는 필요 없고, 방 코드로 만난다.
// Unity Cloud 대시보드에서 이 프로젝트의 Relay를 켜 두어야 한다.
public static class UnityRelay
{
    private static Task ready;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        ready = null;
        RelayGate.Host = Host;
        RelayGate.Join = Join;
    }

    private static RelayGate.Request Host(int connections)
    {
        var request = new RelayGate.Request();
        Run(request, async () =>
        {
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(connections);
            request.Code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            if (request.Cancelled) return null;
            return new Link(allocation.ToRelayServerData("dtls"), connections);
        });
        return request;
    }

    private static RelayGate.Request Join(string code)
    {
        var request = new RelayGate.Request();
        Run(request, async () =>
        {
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);
            if (request.Cancelled) return null;
            return new Link(allocation.ToRelayServerData("dtls"), 0);
        });
        return request;
    }

    // 방 목록(UnityLobby)도 같은 로그인을 쓴다.
    public static Task SignedIn()
    {
        if (ready == null || ready.IsFaulted || ready.IsCanceled) ready = SignIn();
        return ready;
    }

    private static async void Run(RelayGate.Request request, Func<Task<IRelayLink>> open)
    {
        try
        {
            await SignedIn();
            request.Link = await open();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            request.Words = Explain(e);
        }
        request.Done = true;
    }

    private static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
        // 계정을 만들지 않는 익명 로그인. 기기마다 임의의 번호만 생긴다.
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private static string Explain(Exception e)
    {
        if (Application.internetReachability == NetworkReachability.NotReachable) return "인터넷에 연결되어 있지 않습니다";
        if (e is RelayServiceException relay)
        {
            switch (relay.Reason)
            {
                case RelayExceptionReason.JoinCodeNotFound:
                case RelayExceptionReason.AllocationNotFound:
                case RelayExceptionReason.EntityNotFound:
                case RelayExceptionReason.InvalidArgument:
                case RelayExceptionReason.InvalidRequest:
                    return "그 코드의 방이 없습니다. 코드를 확인해 주세요";
                case RelayExceptionReason.InactiveProject:
                case RelayExceptionReason.Unauthorized:
                case RelayExceptionReason.Forbidden:
                    return "Unity Cloud에서 이 게임의 Relay가 켜져 있지 않습니다";
                case RelayExceptionReason.RateLimited:
                    return "요청이 너무 잦습니다. 잠시 뒤에 다시 해 주세요";
            }
        }
        return "인터넷 방을 열지 못했습니다. 인터넷과 Unity Cloud 설정을 확인해 주세요";
    }

    // 중계 연결. 보낸 차례대로 빠짐없이 가도록 신뢰 전송 통로만 쓴다.
    private sealed class Link : IRelayLink
    {
        private const float LINGER = 0.5f; // 마지막으로 보낸 것이 건너갈 틈

        private NetworkDriver driver;
        private readonly NetworkPipeline pipeline;
        private readonly NetworkEndpoint relay;
        private readonly bool host;
        private readonly Dictionary<int, NetworkConnection> open = new Dictionary<int, NetworkConnection>();
        private readonly List<KeyValuePair<float, NetworkConnection>> closing = new List<KeyValuePair<float, NetworkConnection>>();
        private readonly Queue<RelayEvent> events = new Queue<RelayEvent>();
        private int last;
        private bool failed;

        public Link(RelayServerData data, int connections)
        {
            host = connections > 0;
            relay = data.Endpoint;
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref data);
            settings.WithNetworkConfigParameters(connectTimeoutMS: 1000, maxConnectAttempts: 10, disconnectTimeoutMS: 30000);
            settings.WithReliableStageParameters(windowSize: 64);
            driver = NetworkDriver.Create(settings);
            pipeline = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            if (host) failed = driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || driver.Listen() != 0;
        }

        public bool Broken => failed || !driver.IsCreated || driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid;

        public void Update()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();
            if (host)
            {
                NetworkConnection incoming;
                while ((incoming = driver.Accept()) != default)
                {
                    open[++last] = incoming;
                    events.Enqueue(new RelayEvent { kind = RelayEvent.Kind.Connected, connection = last });
                }
            }
            NetworkEvent.Type type;
            while ((type = driver.PopEvent(out var connection, out var reader)) != NetworkEvent.Type.Empty)
            {
                int id = Find(connection);
                if (id == 0) continue; // 이미 닫는 중
                if (type == NetworkEvent.Type.Connect)
                    events.Enqueue(new RelayEvent { kind = RelayEvent.Kind.Connected, connection = id });
                else if (type == NetworkEvent.Type.Data)
                {
                    var data = new byte[reader.Length];
                    reader.ReadBytes(data.AsSpan());
                    events.Enqueue(new RelayEvent { kind = RelayEvent.Kind.Data, connection = id, data = data });
                }
                else if (type == NetworkEvent.Type.Disconnect)
                {
                    open.Remove(id);
                    events.Enqueue(new RelayEvent { kind = RelayEvent.Kind.Disconnected, connection = id });
                }
            }
            for (int i = closing.Count - 1; i >= 0; i--)
            {
                if (Time.realtimeSinceStartup < closing[i].Key) continue;
                driver.Disconnect(closing[i].Value);
                closing.RemoveAt(i);
            }
        }

        private int Find(NetworkConnection connection)
        {
            foreach (var pair in open)
                if (pair.Value == connection) return pair.Key;
            return 0;
        }

        public int Connect()
        {
            int id = ++last;
            var connection = driver.IsCreated ? driver.Connect(relay) : default;
            if (connection == default) events.Enqueue(new RelayEvent { kind = RelayEvent.Kind.Disconnected, connection = id });
            else open[id] = connection;
            return id;
        }

        public bool Next(out RelayEvent happened)
        {
            happened = default;
            if (events.Count == 0) return false;
            happened = events.Dequeue();
            return true;
        }

        public bool Send(int connection, byte[] data, int count)
        {
            if (!driver.IsCreated || !open.TryGetValue(connection, out var target)) return false;
            if (driver.BeginSend(pipeline, target, out var writer, count) != 0) return false;
            if (!writer.WriteBytes(new Span<byte>(data, 0, count)))
            {
                driver.AbortSend(writer);
                return false;
            }
            return driver.EndSend(writer) >= 0; // 보낼 창이 가득 차면 음수
        }

        public void Close(int connection)
        {
            if (!open.TryGetValue(connection, out var target)) return;
            open.Remove(connection);
            closing.Add(new KeyValuePair<float, NetworkConnection>(Time.realtimeSinceStartup + LINGER, target));
        }

        public void Dispose()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleFlushSend().Complete(); // 남은 인사를 먼저 내보낸다
            foreach (var pair in open) driver.Disconnect(pair.Value);
            foreach (var pair in closing) driver.Disconnect(pair.Value);
            open.Clear();
            closing.Clear();
            driver.ScheduleUpdate().Complete();
            driver.ScheduleFlushSend().Complete();
            driver.Dispose();
        }
    }
}
