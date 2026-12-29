#if UNITY_EDITOR || RELEASE_TEST
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if !RELEASE_TEST
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public class ReleaseUpload : EditorWindow
#else
public partial class ReleaseUpload
#endif
{
    private const string TOKEN = "lt.github.token", NUMBER = "Assets/Resources/build_number.txt";
    private const string Releases = "https://api.github.com/repos/" + ReleasePolicy.Repository + "/releases";
    private enum Mode { Android, Windows_x64, Both }
    private Mode mode;
    private static bool busy;
    private string token = "", note = "";

    [Serializable] private class Draft { public string tag_name, name, body; public bool draft = true; }
    [Serializable] private class Publish { public bool draft = false; public string make_latest; }
    [Serializable] private class Reply
    {
        public long id, size;
        public bool draft;
        public string upload_url, html_url, name, state, tag_name;
    }

    #if !RELEASE_TEST
    [MenuItem("LineTactics/새 버전 올리기")]
    private static void Open()
    {
        var window = GetWindow<ReleaseUpload>("새 버전 올리기");
        window.token = EditorPrefs.GetString(TOKEN, "");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(ReleasePolicy.Repository + " 공개 릴리스 · Both는 APK와 Windows ZIP을 함께 올립니다.", MessageType.Info);
        mode = (Mode)EditorGUILayout.EnumPopup("배포 대상", mode);
        token = EditorGUILayout.PasswordField("GitHub 토큰", token);
        note = EditorGUILayout.TextArea(note, GUILayout.MinHeight(60));
        using var disabled = new EditorGUI.DisabledScope(busy || token.Trim().Length < 20 ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer);
        if (!GUILayout.Button("빌드하고 올리기", GUILayout.Height(32))) return;
        var choice = mode;
        string key = token.Trim(), body = note.Trim();
        if (!EditorUtility.DisplayDialog("공개 배포", choice + " 빌드 성공 후 GitHub에 공개합니다.", "계속", "취소")) return;
        EditorPrefs.SetString(TOKEN, key);
        busy = true;
        EditorApplication.delayCall += () =>
        {
            try { Run(key, body, choice); }
            catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("배포 중단", e.Message, "확인"); }
            finally { busy = false; }
        };
    }

    private static void Run(string key, string note, Mode mode)
    {
        if (!File.Exists("Assets/Resources/record_upload.txt") &&
            !EditorUtility.DisplayDialog("새 버전 올리기", "기록 전송 주소가 설정되지 않았습니다. 이대로 만들까요?", "만들기", "취소")) return;
        bool android = mode != Mode.Windows_x64, windows = mode != Mode.Android;
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0 || scenes.Any(s => !File.Exists(s))) throw new Exception("빌드 장면을 확인하세요.");
        if (android && !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            throw new Exception("Android Build Support가 필요합니다.");
        if (windows && !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            throw new Exception("Windows Build Support가 필요합니다.");

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LineTactics-Uploader");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        int previous = Math.Max(EditorPrefs.GetInt("lt.lastRelease", 0), PlayerSettings.Android.bundleVersionCode);
        if (File.Exists(NUMBER) && int.TryParse(File.ReadAllText(NUMBER), out int local)) previous = Math.Max(previous, local);
        int minutes = (int)(DateTime.UtcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes;
        int number = Wait("릴리스 번호 확인", async ct =>
        {
            int max = previous;
            for (int page = 1; ; page++)
            {
                string json = await Send(client, HttpMethod.Get, Releases + "?per_page=100&page=" + page, null, ct);
                var items = JsonUtility.FromJson<ReleasePolicy.Page>("{\"items\":" + json + "}").items;
                if (items == null) throw new Exception("릴리스 목록 오류");
                if (items.Length < 100) return ReleasePolicy.Next(minutes, max, items);
                foreach (var item in items) max = Math.Max(max, ReleasePolicy.Number(item.tag_name));
            }
        });
        EditorPrefs.SetInt("lt.lastRelease", number);
        string root = Path.GetFullPath($"Builds/Release-{number}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string apk = Path.Combine(root, ReleasePolicy.Apk), zip = Path.Combine(root, ReleasePolicy.Zip);
        var oldNumber = File.Exists(NUMBER) ? File.ReadAllBytes(NUMBER) : null;
        bool meta = File.Exists(NUMBER + ".meta");
        string version = PlayerSettings.bundleVersion;
        int code = PlayerSettings.Android.bundleVersionCode;
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        try
        {
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText(NUMBER, number.ToString());
            AssetDatabase.ImportAsset(NUMBER, ImportAssetOptions.ForceSynchronousImport);
            PlayerSettings.bundleVersion = $"1.{number / 60000}.{number % 60000}";
            if (android)
            {
                EditorUserBuildSettings.buildAppBundle = false;
                PlayerSettings.Android.bundleVersionCode = number;
                Build(scenes, apk, BuildTargetGroup.Android, BuildTarget.Android);
            }
            if (windows)
            {
                string dir = Directory.CreateDirectory(Path.Combine(root, "Windows")).FullName;
                Build(scenes, Path.Combine(dir, "LineTactics.exe"), BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
                Package(dir, zip);
            }
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = bundle;
            PlayerSettings.Android.bundleVersionCode = code;
            PlayerSettings.bundleVersion = version;
            if (oldNumber == null) File.Delete(NUMBER);
            else File.WriteAllBytes(NUMBER, oldNumber);
            if (!meta) File.Delete(NUMBER + ".meta");
            AssetDatabase.Refresh();
        }
        string[] paths = mode == Mode.Both ? new[] { apk, zip } : new[] { android ? apk : zip };
        var draft = new Draft { tag_name = (android ? ReleasePolicy.AndroidTag : ReleasePolicy.WindowsTag) + number,
            name = $"LINE TACTICS {number} ({mode})", body = note };
        Debug.Log("배포 파일: " + root + " / " + draft.tag_name);
        var progress = new Progress();
        string result = Wait(draft.tag_name, ct => Upload(client, draft, paths, android, progress, ct), progress);
        EditorUtility.DisplayDialog("공개 완료", result, "확인");
    }

    private static void Build(string[] scenes, string path, BuildTargetGroup group, BuildTarget target)
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes, locationPathName = path, targetGroup = group, target = target,
            subtarget = target == BuildTarget.StandaloneWindows64 ? (int)StandaloneBuildSubtarget.Player : 0
        });
        if (report == null || report.summary.result != BuildResult.Succeeded || !File.Exists(path) || new FileInfo(path).Length == 0)
            throw new Exception(target + " 빌드 실패 또는 취소. 업로드하지 않았습니다.");
    }

    #endif

    internal static void Package(string dir, string zip)
    {
        foreach (string required in new[] { "LineTactics.exe", "UnityPlayer.dll", "LineTactics_Data/globalgamemanagers" })
            if (!File.Exists(Path.Combine(dir, required))) throw new IOException(required + " 누락");
        using var archive = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (var path in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            string name = path.Substring(dir.Length + 1).Replace('\\', '/');
            if (name.Contains("DoNotShip") || name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
            archive.CreateEntryFromFile(path, name, System.IO.Compression.CompressionLevel.Optimal);
        }
    }

    private class Progress { public volatile CountingStream file; public volatile string label = "GitHub"; }

    #if !RELEASE_TEST
    private static T Wait<T>(string title, Func<CancellationToken, Task<T>> action, Progress progress = null)
    {
        using var stop = new CancellationTokenSource();
        var work = Task.Run(() => action(stop.Token));
        try
        {
            while (!work.IsCompleted)
            {
                var file = progress?.file;
                if (EditorUtility.DisplayCancelableProgressBar(title, progress?.label ?? "GitHub",
                    file == null ? 0 : (float)file.Sent / file.Total)) stop.Cancel();
                Thread.Sleep(100);
            }
            return work.GetAwaiter().GetResult();
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    #endif

    private static async Task<string> Upload(HttpClient client, Draft draft, string[] paths, bool android, Progress progress, CancellationToken ct)
    {
        string resource = null;
        bool publishing = false;
        try
        {
            var made = JsonUtility.FromJson<Reply>(await Send(client, HttpMethod.Post, Releases, Json(draft), ct));
            if (!made.draft || made.id <= 0 || made.tag_name != draft.tag_name) throw new Exception("초안 확인 실패");
            resource = Releases + "/" + made.id;
            string upload = $"https://uploads.github.com/repos/{ReleasePolicy.Repository}/releases/{made.id}/assets";
            if (made.upload_url?.Split('{')[0] != upload) throw new Exception("업로드 주소 오류");
            foreach (string path in paths)
            {
                string name = Path.GetFileName(path);
                progress.label = name;
                using var file = new CountingStream(File.OpenRead(path));
                progress.file = file;
                using var content = new StreamContent(file, 1 << 20);
                content.Headers.ContentType = new MediaTypeHeaderValue(name == ReleasePolicy.Apk ?
                    "application/vnd.android.package-archive" : "application/zip");
                content.Headers.ContentLength = file.Total;
                var asset = JsonUtility.FromJson<Reply>(await Send(client, HttpMethod.Post, upload + "?name=" + name, content, ct));
                if (asset.name != name || asset.state != "uploaded" || asset.size != file.Total)
                    throw new Exception(name + " 업로드 검증 실패");
            }
            ct.ThrowIfCancellationRequested();
            progress.label = "공개 요청 중";
            publishing = true;
            var publish = new Publish { make_latest = android ? "true" : "false" };
            var result = JsonUtility.FromJson<Reply>(await Send(client, new HttpMethod("PATCH"), resource, Json(publish), ct));
            if (result.draft || result.id != made.id || result.tag_name != draft.tag_name) throw new Exception("공개 확인 실패");
            return result.html_url;
        }
        catch (Exception e)
        {
            string status = "GitHub Releases에서 상태를 확인하세요.";
            if (resource != null && !publishing)
            {
                try
                {
                    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                    var current = JsonUtility.FromJson<Reply>(await Send(client, HttpMethod.Get, resource, null, cleanup.Token));
                    if (current.draft && current.tag_name == draft.tag_name)
                    {
                        await Send(client, HttpMethod.Delete, resource, null, cleanup.Token);
                        status = "초안을 삭제했습니다.";
                    }
                }
                catch (Exception cleanupError) { status += " 초안 정리 실패: " + cleanupError.Message; }
            }
            throw new Exception(draft.tag_name + " " + status + "\n" + e.Message, e);
        }
    }

    private static HttpContent Json(object data) => new StringContent(JsonUtility.ToJson(data), Encoding.UTF8, "application/json");

    private static async Task<string> Send(HttpClient client, HttpMethod method, string address, HttpContent content, CancellationToken stop)
    {
        using var request = new HttpRequestMessage(method, address) { Content = content };
        using var response = await client.SendAsync(request, stop);
        if (!response.IsSuccessStatusCode)
        {
            int code = (int)response.StatusCode;
            string hint = code == 401 ? "토큰을 확인하세요." : code == 403 || code == 404 ?
                "저장소 권한과 API 한도를 확인하세요." : code == 422 ? "태그와 파일 중복을 확인하세요." : response.ReasonPhrase;
            throw new Exception($"GitHub {code}: {hint}");
        }
        return await response.Content.ReadAsStringAsync();
    }
    // 얼마나 올라갔는지 세며 읽는다.
    private class CountingStream : Stream
    {
        private readonly Stream source;
        private long sent;
        public long Sent => Interlocked.Read(ref sent);
        public readonly long Total; public CountingStream(Stream source) { this.source = source; Total = source.Length; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = source.Read(buffer, offset, count);
            Interlocked.Add(ref sent, read);
            return read;
        }
        public override bool CanRead => true;
        public override bool CanSeek => source.CanSeek;
        public override bool CanWrite => false;
        public override long Length => source.Length;
        public override long Position { get => source.Position; set => source.Position = value; }
        public override long Seek(long offset, SeekOrigin origin) => source.Seek(offset, origin);
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) source.Dispose(); base.Dispose(disposing); }
    }
}
#endif
