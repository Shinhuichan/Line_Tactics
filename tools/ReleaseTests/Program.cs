using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static ReleasePolicy;

// Offline surrogate for Unity JSON. No real network transport or credentials.
static class JsonUtility
{
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
    public static string ToJson(object obj) => JsonSerializer.Serialize(obj, Options);
    public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}

public partial class ReleaseUpload
{
    static void Check(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
        Console.WriteLine("PASS " + test);
    }

    static Release Item(string tag, string file) => new Release {
        tag_name = tag, assets = new[] { new Asset { name = file, size = 1, state = "uploaded",
            browser_download_url = $"https://github.com/{Repository}/releases/download/{tag}/{file}" } }
    };

    class Fake : HttpMessageHandler
    {
        public string scenario, tag, latest;
        public bool deleted, patch;
        public int uploads;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            var url = req.RequestUri;
            string json = JsonUtility.ToJson(new { id = 7, tag_name = tag, draft = true,
                upload_url = $"https://uploads.github.com/repos/{Repository}/releases/7/assets{{?name,label}}" });
            if (url.Host == "uploads.github.com")
            {
                uploads++;
                if (scenario == "failure" && uploads == 2) return new HttpResponseMessage(HttpStatusCode.Forbidden);
                if (scenario == "cancel") throw new OperationCanceledException();
                string name = url.Query.Substring(6);
                var bytes = await req.Content.ReadAsByteArrayAsync(ct);
                json = JsonUtility.ToJson(new { name, size = scenario == "short" ? 0 : bytes.Length, state = "uploaded" });
            }
            if (req.Method.Method == "PATCH")
            {
                patch = true;
                latest = JsonDocument.Parse(await req.Content.ReadAsStringAsync(ct)).RootElement.GetProperty("make_latest").GetString();
                if (scenario == "lost") throw new HttpRequestException();
                json = JsonUtility.ToJson(new { id = 7, tag_name = tag, draft = false });
            }
            if (req.Method == HttpMethod.Delete) deleted = true;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
        }
    }

    static async Task Main()
    {
        var both = Item("apk-15", Apk);
        both.assets = new[] { both.assets[0], Item("apk-15", Zip).assets[0] };
        var hidden = Item("apk-21", Apk);
        hidden.draft = true;
        var pre = Item("win-22", Zip);
        pre.prerelease = true;
        var bad = Item("apk-25", Apk);
        bad.assets[0].browser_download_url = "https://example.org/";
        var list = new[] { null, Item("win-18", Zip), hidden, both, pre, bad, Item("apk-24", "other.zip"), Item("apk-11", Apk) };
        int n = 10;
        string url = null, note = null;
        Select(list, false, ref n, ref url, ref note);
        Check(n == 15 && url.EndsWith(Apk), "Android + mixed releases");
        Select(list, true, ref n, ref url, ref note);
        Check(n == 18 && url.EndsWith(Zip), "Windows only");
        n = 14;
        Select(new[] { both }, true, ref n, ref url, ref note);
        Check(n == 15 && url.EndsWith(Zip), "Windows from combined release");
        url = null;
        Select(new[] { both }, true, ref n, ref url, ref note);
        Check(url == null && Number("apk-+7") == 0 && Number("v1") == 0, "same version + malformed tags");
        Check(Next(12, 10, list) == 26 && Next(26, 26, list) == 27, "clock rollback + same minute");
        var root = Directory.CreateTempSubdirectory();
        try
        {
            string dir = root.CreateSubdirectory("player").FullName;
            string apk = Path.Combine(root.FullName, Apk), zip = Path.Combine(root.FullName, Zip);
            File.WriteAllText(apk, "test");
            foreach (string path in new[] { "LineTactics.exe", "UnityPlayer.dll", "LineTactics_Data/globalgamemanagers", "Debug_DoNotShip/a", "a.pdb" })
            {
                string file = Path.Combine(dir, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "test");
            }
            Package(dir, zip);
            using (var z = ZipFile.OpenRead(zip))
                Check(z.Entries.Count == 3 && z.GetEntry("LineTactics_Data/globalgamemanagers") != null, "ZIP root and exclusions");
            foreach (string scenario in new[] { "android", "windows", "both", "failure", "cancel", "short", "lost" })
            {
                bool android = scenario != "windows";
                var fake = new Fake { scenario = scenario, tag = android ? "apk-27" : "win-27" };
                using var client = new HttpClient(fake);
                var paths = scenario == "android" ? new[] { apk } : !android ? new[] { zip } : new[] { apk, zip };
                bool success = false;
                try { await Upload(client, new Draft { tag_name = fake.tag }, paths, android, new Progress(), CancellationToken.None); success = true; }
                catch (Exception e) { Console.WriteLine(e.Message); }
                Check(scenario switch {
                    "failure" => !success && fake.uploads == 2 && fake.deleted && !fake.patch,
                    "cancel" or "short" => !success && fake.deleted && !fake.patch,
                    "lost" => !success && fake.patch && !fake.deleted,
                    _ => success && fake.uploads == paths.Length && fake.latest == (android ? "true" : "false") && !fake.deleted
                }, scenario);
            }
        }
        finally { root.Delete(true); }
    }
}
