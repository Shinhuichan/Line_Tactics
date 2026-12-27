// 버튼 한 번으로 APK를 만들어 GitHub 릴리스에 올린다. 휴대폰의 게임이 켤 때 이것을 보고 알린다.
// 토큰은 이 컴퓨터의 Unity 설정(EditorPrefs)에만 남고 프로젝트나 깃에는 들어가지 않는다.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public class ReleaseUpload : EditorWindow
{
    private const string TOKEN = "lt.github.token", APK = "Builds/LineTactics.apk", NUMBER = "Assets/Resources/build_number.txt";
    private string token = "", note = "";

    [Serializable] private class Draft { public string tag_name, name, body; public bool draft; }
    [Serializable] private class Publish { public bool draft; public string make_latest; }
    [Serializable] private class Reply { public long id; public string upload_url, html_url, message; }

    [MenuItem("LineTactics/새 버전 올리기")]
    private static void Open()
    {
        var window = GetWindow<ReleaseUpload>("새 버전 올리기");
        window.token = EditorPrefs.GetString(TOKEN, "");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("APK를 만들어 GitHub 릴리스(" + UpdateNotice.REPOSITORY + ")에 올립니다. 저장소가 공개라 누구나 내려받을 수 있습니다.", MessageType.Info);
        token = EditorGUILayout.PasswordField("GitHub 토큰", token);
        EditorGUILayout.LabelField("알림창에 보일 글 (비워도 됩니다)");
        note = EditorGUILayout.TextArea(note, GUILayout.MinHeight(60));
        using (new EditorGUI.DisabledScope(token.Trim().Length < 20 || EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("빌드하고 올리기", GUILayout.Height(32)))
            {
                EditorPrefs.SetString(TOKEN, token.Trim());
                EditorApplication.delayCall += () => Run(token.Trim(), note.Trim()); // 창을 그리는 중에는 빌드하지 않는다
            }
    }

    private static void Run(string token, string note)
    {
        if (!File.Exists("Assets/Resources/record_upload.txt") &&
            !EditorUtility.DisplayDialog("새 버전 올리기", "기록 전송 주소가 설정되지 않았습니다. 이대로 만들까요?", "만들기", "취소")) return;
        // 2026년부터 지난 분. 올릴 때마다 커져서 게임이 새 것인지 알 수 있다.
        int number = (int)(DateTime.UtcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes;
        Directory.CreateDirectory("Assets/Resources");
        File.WriteAllText(NUMBER, number.ToString());
        AssetDatabase.Refresh();

        Directory.CreateDirectory("Builds");
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = APK,
            targetGroup = BuildTargetGroup.Android,
            target = BuildTarget.Android,
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("새 버전 올리기", "빌드에 실패해 올리지 않았습니다. Console의 빨간 글을 확인해 주세요.", "확인");
            return;
        }

        long total = new FileInfo(APK).Length;
        var stop = new CancellationTokenSource();
        CountingStream file = null;
        var work = Task.Run(async () =>
        {
            using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LineTactics-Uploader");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string releases = $"https://api.github.com/repos/{UpdateNotice.REPOSITORY}/releases";

            // 다 올라가기 전에는 초안으로 두어, 반쯤 올라간 것이 알림에 뜨지 않게 한다.
            var draft = new Draft { tag_name = UpdateNotice.TAG + number, name = $"LINE TACTICS {DateTime.Now:yyyy-MM-dd HH:mm}", body = note, draft = true };
            var made = await Send(client, HttpMethod.Post, releases, Json(JsonUtility.ToJson(draft)), stop.Token);
            string upload = made.upload_url.Substring(0, made.upload_url.IndexOf('{')) + "?name=LineTactics.apk";
            using (file = new CountingStream(File.OpenRead(APK)))
            {
                var content = new StreamContent(file, 1 << 20);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.android.package-archive");
                content.Headers.ContentLength = total;
                await Send(client, HttpMethod.Post, upload, content, stop.Token);
            }
            var publish = new Publish { draft = false, make_latest = "true" };
            return await Send(client, new HttpMethod("PATCH"), releases + "/" + made.id, Json(JsonUtility.ToJson(publish)), stop.Token);
        });

        try
        {
            while (!work.IsCompleted)
            {
                long sent = file != null ? file.Sent : 0;
                if (EditorUtility.DisplayCancelableProgressBar("새 버전 올리기", $"올리는 중 {sent / 1048576} / {total / 1048576} MB", (float)sent / total)) stop.Cancel();
                Thread.Sleep(100);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        if (work.IsCanceled || stop.IsCancellationRequested) EditorUtility.DisplayDialog("새 버전 올리기", "올리기를 멈췄습니다.", "확인");
        else if (work.IsFaulted)
        {
            var error = work.Exception.GetBaseException();
            Debug.LogError("올리지 못했습니다: " + error.Message);
            EditorUtility.DisplayDialog("새 버전 올리기", "올리지 못했습니다: " + error.Message, "확인");
        }
        else EditorUtility.DisplayDialog("새 버전 올리기", "올렸습니다. 휴대폰의 게임을 켜면 알림이 뜹니다.\n" + work.Result.html_url, "확인");
    }

    private static HttpContent Json(string text) => new StringContent(text, Encoding.UTF8, "application/json");

    private static async Task<Reply> Send(HttpClient client, HttpMethod method, string address, HttpContent content, CancellationToken stop)
    {
        using var request = new HttpRequestMessage(method, address) { Content = content };
        using var response = await client.SendAsync(request, stop);
        string text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            int code = (int)response.StatusCode;
            string hint = code == 401 ? "토큰이 틀렸거나 기한이 지났습니다." : code == 403 || code == 404 ? "토큰에 이 저장소의 Contents 쓰기 권한이 없습니다." : text;
            throw new Exception($"GitHub {code}: {hint}");
        }
        return JsonUtility.FromJson<Reply>(text);
    }

    // 얼마나 올라갔는지 세며 읽는다.
    private class CountingStream : Stream
    {
        private readonly Stream source;
        private long sent;
        public long Sent => Interlocked.Read(ref sent);
        public CountingStream(Stream source) { this.source = source; }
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
