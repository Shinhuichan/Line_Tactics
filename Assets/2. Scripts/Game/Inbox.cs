using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

// 모든 기기가 보낸 판의 요약을 드라이브의 스크립트(tools/drive-upload/Code.gs)에서 받아 온다.
// 받은 것은 inbox.json에 두어 인터넷이 없어도 본다. 내 전적(StatsDatabase)에는 섞지 않는다.
public static class Inbox
{
    [Serializable]
    public class Match
    {
        public string id, when, mode, version, difficulty;
        public string[] race;
        public bool ended, guest; // guest: 온라인에서 손님 쪽이 적은 같은 판
        public int winner, seconds;
    }

    [Serializable] private class Page { public bool ok; public Match[] items; public string next; }
    [Serializable] private class Saved { public List<Match> items = new List<Match>(); }

    private static readonly string[] Modes = { "solo", "team", "watch", "online", "challenge", "practice", "daily", "expedition", "protect", "lab" };
    private static Saved saved;

    public static bool Busy { get; private set; }
    public static string Status { get; private set; } = "";
    public static List<Match> Matches { get { Load(); return saved.items; } }

    private static string FilePath => Path.Combine(Application.persistentDataPath, "inbox.json");

    private static void Load()
    {
        if (saved != null) return;
        try { if (File.Exists(FilePath)) saved = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath)); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { Debug.LogWarning(e.Message); }
        if (saved == null || saved.items == null) saved = new Saved();
    }

    // 모드마다 나눠 받는다. 다 받은 모드는 통째로 바꾸므로 리셋으로 지워진 판은 함께 사라진다.
    public static IEnumerator Refresh()
    {
        if (Busy) yield break;
        Load();
        if (!RecordUpload.Enabled) { Status = "기록 주소가 없는 빌드입니다. 메뉴 LineTactics > 기록 전송 주소 설정."; yield break; }
        Busy = true;
        Status = "";
        foreach (var mode in Modes)
        {
            var got = new List<Match>();
            string token = "";
            do
            {
                using var request = UnityWebRequest.Get($"{RecordUpload.Address}?list={mode}&token={Uri.EscapeDataString(token)}");
                request.timeout = 120;
                yield return request.SendWebRequest();
                Page page = null;
                if (request.result == UnityWebRequest.Result.Success && request.downloadHandler.text.StartsWith("{"))
                    page = JsonUtility.FromJson<Page>(request.downloadHandler.text);
                if (page == null || !page.ok)
                {
                    Status = request.result == UnityWebRequest.Result.Success
                        ? "드라이브의 스크립트가 옛 버전입니다. 새 코드로 다시 배포해 주세요."
                        : "받아 오지 못했습니다. 인터넷 연결을 확인해 주세요.";
                    Busy = false;
                    yield break;
                }
                if (page.items != null) got.AddRange(page.items);
                token = page.next ?? "";
            } while (token.Length > 0);
            Replace(mode, got);
        }
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(saved)); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning(e.Message); }
        Busy = false;
    }

    // 같은 판이 두 번 올라와 있어도 한 번만 센다.
    private static void Replace(string mode, List<Match> got)
    {
        saved.items.RemoveAll(m => m.mode == mode);
        var seen = new HashSet<string>();
        foreach (var match in got)
            if (match != null && match.race != null && match.race.Length == 2 && seen.Add(match.id)) saved.items.Add(match);
        saved.items.Sort((a, b) => string.CompareOrdinal(b.when, a.when));
    }
}
