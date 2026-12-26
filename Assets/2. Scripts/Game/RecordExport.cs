using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

// 게임에서 뽑아낼 수 있는 기록을 압축 파일 하나로 내보낸다.
// 휴대폰은 "다운로드/LineTactics", PC는 "문서/LineTactics" 폴더에 만든다. 게임에는 손대지 않는다.
//   match_detail/ : 판마다의 상세 기록      *.json, *.csv : 전적     lab/ : 유닛 실험실     last_replay.txt : 다시 보기
//   info.txt : 기기와 설정, 업적, 도감      gamedata.txt : 유닛과 연구의 수치
public static class RecordExport
{
    public static string Message { get; private set; } = ""; // 마지막으로 누른 결과
    public static float MessageAt { get; private set; } = -100f;

    private static readonly string[] Kinds = { ".json", ".jsonl", ".csv", ".txt" };

    // 이름이 . 으로 끝나는 것은 뒤에 번호가 붙는 값이다.
    private static readonly string[] Keys =
    {
        "lt.ach.n.crown.", "lt.ach.n.playing", "lt.ambience", "lt.arena", "lt.arena.games", "lt.arena.level", "lt.arena.myrace", "lt.arena.race", "lt.arena.speed", "lt.autopause", "lt.bars",
        "lt.camera", "lt.challenge2.", "lt.combat", "lt.confine", "lt.difficulty", "lt.edge", "lt.enemy", "lt.exp.seed", "lt.exp.step", "lt.exp.race",
        "lt.exp.playing", "lt.exp.retry", "lt.exp.loot", "lt.exp.pen", "lt.exp.wound", "lt.exp.done.", "lt.exp.enemies", "lt.forecast.hits",
        "lt.forecast.run", "lt.forecast.tries", "lt.lab.last", "lt.lab.slot", "lt.mate.level", "lt.mate.race", "lt.music", "lt.net.name",
        "lt.protect.best.", "lt.rec.fast.", "lt.rec.kill.", "lt.shake", "lt.skin.seol.", "lt.skin.summer", "lt.solo.race", "lt.sound", "lt.surrender",
        "lt.tut.", "lt.tut.mode.", "lt.volume", "lt.watch.pace", "lt.watch.panels", "lt.watch.skim", "lt.workers",
    };

    public static void Run()
    {
        string name = $"line_tactics_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
        try { Message = Write(name, Pack()); }
        catch (Exception e)
        {
            Debug.LogWarning("내보내지 못했습니다: " + e);
            Message = "내보내지 못했습니다: " + e.Message;
        }
        MessageAt = Time.unscaledTime;
    }

    private static byte[] Pack()
    {
        StatsDatabase.Export(); // 표 파일도 지금 값으로 새로 만든다
        var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
        {
            AddFolder(zip, Application.persistentDataPath, "");
            string ongoing = MatchExport.Ongoing;
            if (ongoing != null) Add(zip, "match_detail/match_in_progress.jsonl", ongoing);
            Add(zip, "info.txt", Info());
            Add(zip, "gamedata.txt", GameData());
        }
        return bytes.ToArray();
    }

    // 게임이 남긴 글 파일만 담는다. 실행에 쓰는 폴더(il2cpp 등)는 뺀다.
    private static void AddFolder(ZipArchive zip, string folder, string prefix)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var path in Directory.GetFiles(folder))
        {
            if (Array.IndexOf(Kinds, Path.GetExtension(path).ToLowerInvariant()) < 0) continue;
            try
            {
                var data = File.ReadAllBytes(path);
                using var into = zip.CreateEntry(prefix + Path.GetFileName(path)).Open();
                into.Write(data, 0, data.Length);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("빼고 내보냅니다: " + e.Message); }
        }
        foreach (var sub in Directory.GetDirectories(folder))
        {
            string name = Path.GetFileName(sub);
            if (name == "il2cpp" || name == "Unity" || name == "UnityShaderCache") continue;
            AddFolder(zip, sub, prefix + name + "/");
        }
    }

    private static void Add(ZipArchive zip, string name, string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        using var into = zip.CreateEntry(name).Open();
        into.Write(data, 0, data.Length);
    }

    private static string Info()
    {
        var text = new StringBuilder();
        text.Append($"when {DateTime.Now:yyyy-MM-dd HH:mm:ss}\nversion {Application.version}\nunity {Application.unityVersion}\n")
            .Append($"device {SystemInfo.deviceModel}\nos {SystemInfo.operatingSystem}\nscreen {Screen.width}x{Screen.height}\n");
        text.Append("\n[업적]\n");
        foreach (var a in Achievements.All) text.Append(Achievements.Has(a.id) ? "O " : "- ").Append(a.name).Append(" : ").Append(a.how).Append('\n');
        text.Append("\n[전략 도감] 종족 / 전략 / 상태(0 모름 1 만남 2 이김) / 승 / 패\n");
        for (int race = 0; race < 3; race++)
            foreach (var plan in StrategyBook.Of((UnitRace)race))
                text.Append($"{(UnitRace)race} / {plan.name} / {StrategyDex.State((UnitRace)race, plan.name)} / {StrategyDex.Wins((UnitRace)race, plan.name)} / {StrategyDex.Losses((UnitRace)race, plan.name)}\n");
        text.Append("\n[설정과 진행]\n");
        foreach (var key in Keys)
        {
            if (!key.EndsWith(".")) { Pref(text, key); continue; }
            for (int i = 0; i < 40; i++) Pref(text, key + i);
        }
        for (int i = 0; i < 6; i++) Pref(text, "lt.lab.slot" + i);
        return text.ToString();
    }

    private static void Pref(StringBuilder text, string key)
    {
        if (!PlayerPrefs.HasKey(key)) return;
        const string NONE = "\u0001";
        string word = PlayerPrefs.GetString(key, NONE);
        if (word == NONE)
        {
            int number = PlayerPrefs.GetInt(key, int.MinValue);
            word = number != int.MinValue ? number.ToString() : PlayerPrefs.GetFloat(key, 0f).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        text.Append(key).Append(" = ").Append(word).Append('\n');
    }

    private static string GameData()
    {
        var text = new StringBuilder();
        Angelic.Install();
        var spawn = SpawnManager.I;
        if (spawn != null)
        {
            text.Append("[유닛]\n");
            for (int race = 0; race < 3; race++)
            {
                var units = spawn.UnitsOf((UnitRace)race);
                if (units == null) continue;
                foreach (var u in units)
                    if (u != null) text.Append(JsonUtility.ToJson(u)).Append('\n');
            }
            if (spawn.baseDefenseUnits != null)
                foreach (var u in spawn.baseDefenseUnits)
                    if (u != null) text.Append(JsonUtility.ToJson(u)).Append('\n');
        }
        if (UpgradeManager.I != null && UpgradeManager.I.allUpgrades != null)
        {
            text.Append("[연구]\n");
            foreach (var u in UpgradeManager.I.allUpgrades)
                if (u != null) text.Append(JsonUtility.ToJson(u)).Append('\n');
        }
        return text.ToString();
    }

    private static string Write(string name, byte[] data)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // 안드로이드 10부터는 권한 없이 다운로드 폴더에 새 파일을 만들 수 있다.
        using var version = new AndroidJavaClass("android.os.Build$VERSION");
        if (version.GetStatic<int>("SDK_INT") >= 29)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
            using var values = new AndroidJavaObject("android.content.ContentValues");
            values.Call("put", "_display_name", name);
            values.Call("put", "mime_type", "application/zip");
            values.Call("put", "relative_path", "Download/LineTactics");
            using var downloads = new AndroidJavaClass("android.provider.MediaStore$Downloads");
            using var collection = downloads.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI");
            using var uri = resolver.Call<AndroidJavaObject>("insert", collection, values);
            using var stream = resolver.Call<AndroidJavaObject>("openOutputStream", uri);
            var signed = new sbyte[data.Length];
            Buffer.BlockCopy(data, 0, signed, 0, data.Length);
            stream.Call("write", signed);
            stream.Call("flush");
            stream.Call("close");
            return "저장했습니다: 다운로드 > LineTactics > " + name;
        }
        string folder = Path.Combine(Application.persistentDataPath, "export");
#else
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string folder = Path.Combine(string.IsNullOrEmpty(documents) ? Application.persistentDataPath : documents, "LineTactics");
#endif
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        File.WriteAllBytes(path, data);
        if (!Application.isMobilePlatform) Application.OpenURL(new Uri(folder).AbsoluteUri);
        return "저장했습니다: " + path;
    }
}
