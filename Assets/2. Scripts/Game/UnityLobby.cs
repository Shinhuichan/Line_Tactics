using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

// 인터넷 방 목록: Unity Lobby로 LobbyGate를 채운다. 사람은 로비에 들어가지 않고, 목록의 Relay 방 코드로 바로 만난다.
// Unity Cloud 대시보드에서 이 프로젝트의 Lobby를 켜 두어야 한다.
public static class UnityLobby
{
    private const float HEARTBEAT = 15f, UPDATE_GAP = 2f, RETRY = 10f;
    private const string CODE = "c", ROOM = "r";

    private static string id, sent = "";
    private static bool busy;
    private static int turn;            // 내릴 때마다 올라가, 늦게 끝난 올리기를 버린다
    private static float calledAt = -100f, beatAt, failedAt = -100f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        id = null;
        sent = "";
        busy = false;
        LobbyGate.Publish = Publish;
        LobbyGate.Withdraw = Withdraw;
        LobbyGate.Find = Find;
    }

    private static Dictionary<string, DataObject> Data(string code, string line) => new Dictionary<string, DataObject>
    {
        { CODE, new DataObject(DataObject.VisibilityOptions.Public, code) },
        { ROOM, new DataObject(DataObject.VisibilityOptions.Public, line) }
    };

    private static async void Publish(RoomAd ad)
    {
        float now = Time.realtimeSinceStartup;
        if (busy || now - failedAt < RETRY) return;
        string code = ad.code, line = ad.Encode(), made = code + " " + line;
        bool change = id == null || made != sent && now - calledAt >= UPDATE_GAP;
        if (!change && now - beatAt < HEARTBEAT) return;
        busy = true;
        int mine = turn;
        try
        {
            await UnityRelay.SignedIn();
            if (mine != turn) return;
            if (id == null)
            {
                var lobby = await LobbyService.Instance.CreateLobbyAsync(ad.name.Length > 0 ? ad.name : "LINE TACTICS", 8,
                                                                         new CreateLobbyOptions { IsPrivate = false, Data = Data(code, line) });
                if (mine != turn) { await LobbyService.Instance.DeleteLobbyAsync(lobby.Id); return; }
                id = lobby.Id;
                sent = made;
                calledAt = beatAt = Time.realtimeSinceStartup;
            }
            else if (change)
            {
                await LobbyService.Instance.UpdateLobbyAsync(id, new UpdateLobbyOptions { Data = Data(code, line) });
                if (mine != turn) return;
                sent = made;
                calledAt = Time.realtimeSinceStartup;
            }
            else
            {
                beatAt = Time.realtimeSinceStartup;
                await LobbyService.Instance.SendHeartbeatPingAsync(id);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("방 목록에 올리지 못했습니다: " + e.Message);
            failedAt = Time.realtimeSinceStartup;
            if (mine == turn && e is LobbyServiceException lost && lost.Reason == LobbyExceptionReason.LobbyNotFound) id = null;
        }
        finally { if (mine == turn) busy = false; }
    }

    private static async void Withdraw()
    {
        turn++;
        busy = false;
        string old = id;
        id = null;
        sent = "";
        if (old == null) return;
        try { await LobbyService.Instance.DeleteLobbyAsync(old); }
        catch (Exception e) { Debug.LogWarning("방 목록에서 내리지 못했습니다: " + e.Message); } // 소식이 끊기면 30초 뒤 저절로 빠진다
    }

    private static LobbyGate.Search Find()
    {
        var search = new LobbyGate.Search();
        Run(search);
        return search;
    }

    private static async void Run(LobbyGate.Search search)
    {
        try
        {
            await UnityRelay.SignedIn();
            var answer = await LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions { Count = 30 });
            foreach (var lobby in answer.Results)
            {
                if (lobby.Data == null || !lobby.Data.TryGetValue(CODE, out var code) || !lobby.Data.TryGetValue(ROOM, out var line)) continue;
                if (!RoomAd.TryDecode(line.Value, out var ad) || !GoodCode(code.Value)) continue;
                ad.code = code.Value;
                search.Rooms.Add(ad);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("방 목록을 받지 못했습니다: " + e.Message);
            search.Words = Application.internetReachability == NetworkReachability.NotReachable ? "인터넷에 연결되어 있지 않습니다"
                         : "인터넷 방 목록을 받지 못했습니다 (Unity Cloud에서 Lobby가 켜져 있는지 확인해 주세요)";
        }
        search.Done = true;
    }

    private static bool GoodCode(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > 12) return false;
        foreach (char c in code)
            if (!char.IsLetterOrDigit(c)) return false;
        return true;
    }
}
