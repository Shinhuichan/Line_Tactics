using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// 판마다의 상세 기록을 모드별로 만든 사람의 구글 드라이브에 보낸다. 받는 쪽은 tools/drive-upload/Code.gs.
// 보낼 것은 upload 폴더에 쌓아 두고, 보내지면 지운다. 인터넷이 없으면 다음에 다시 보낸다.
// 받는 주소는 Resources/record_upload.txt (깃에 올리지 않는다. 메뉴 LineTactics > 기록 전송 주소 설정).
public class RecordUpload : MonoBehaviour
{
    // 모드의 규칙이 바뀌어 옛 기록을 버려야 하면 그 모드의 번호를 여기와 Code.gs의 VERSIONS에서 같이 올리고, 스크립트를 다시 배포한다.
    private static readonly Dictionary<string, int> Versions = new Dictionary<string, int>
    {
        { "solo", 1 }, { "team", 1 }, { "watch", 1 }, { "online", 1 }, { "challenge", 1 },
        { "practice", 1 }, { "daily", 1 }, { "expedition", 1 }, { "protect", 1 }, { "lab", 1 },
    };

    // 기록에 남는 게임 버전. 게임 내용(수치, 규칙)을 바꿔 올릴 때마다 올린다. 기록실에서 버전별로 나눠 본다.
    public const string GAME_VERSION = "12-28p";
    // GAME_VERSION을 올릴 때마다 1 올린다. 드라이브 스크립트가 이 줄을 읽어, 5버전 이상 지난 기록을 휴지통으로 보낸다.
    public const int GAME_BUILD = 17;

    private const int WAITING = 200;      // 보내지 못한 것은 이만큼만 남긴다
    private const int LIMIT = 900000;     // zip 하나의 크기. 드라이브 스크립트의 한도(약 1MB)보다 작게
    private const float RETRY = 120f;

    private static RecordUpload current;
    private static string address;
    private bool sending;
    private float next;

    public static string Address => Enabled ? address : "";

    private static string Folder => Path.Combine(Application.persistentDataPath, "upload");

    public static bool Enabled
    {
        get
        {
            if (address == null)
            {
                var file = Resources.Load<TextAsset>("record_upload");
                address = file != null ? file.text.Trim() : "";
                if (!address.StartsWith("https://")) address = "";
            }
            return address.Length > 0;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if !LT_BALANCE
        var go = new GameObject("[RecordUpload]", typeof(RecordUpload));
        DontDestroyOnLoad(go);
        current = go.GetComponent<RecordUpload>();
#endif
    }

    // 한 판의 기록을 압축해 보낼 줄에 세운다.
    public static void Queue(string mode, string log)
    {
#if LT_BALANCE
        return;
#else
        if (!Versions.TryGetValue(mode, out int version)) return;
        try
        {
            Directory.CreateDirectory(Folder);
            string device = PlayerPrefs.GetString("lt.device", "");
            if (device.Length == 0)
            {
                device = Guid.NewGuid().ToString("N").Substring(0, 6); // 기기를 구별할 뿐, 누구인지는 담지 않는다
                PlayerPrefs.SetString("lt.device", device);
            }
            string path = Path.Combine(Folder, $"{mode}__{version}__{DateTime.Now:yyyyMMdd_HHmmss}_{device}.zip");
            string info = $"version {Application.version}\nbuild {Application.buildGUID}\ndevice {SystemInfo.deviceModel}\nos {SystemInfo.operatingSystem}\nscreen {Screen.width}x{Screen.height}\n";
            var packed = Pack(log, info);
            while (packed.Length > LIMIT) // 아주 긴 판은 버리지 않고 중간 상태를 절반씩 솎는다
            {
                string thinned = Thin(log);
                if (thinned.Length == log.Length) break;
                log = thinned;
                packed = Pack(log, info);
            }
            File.WriteAllBytes(path, packed);
            var files = Directory.GetFiles(Folder, "*.zip");
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));
            for (int i = 0; i < files.Length - WAITING; i++) File.Delete(files[i]);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("기록을 남기지 못했습니다: " + e.Message); }
        if (current != null) current.next = 0f;
#endif
    }

    private static byte[] Pack(string log, string info)
    {
        var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
        {
            Add(zip, "match.jsonl", log);
            Add(zip, "info.txt", info);
        }
        return bytes.ToArray();
    }

    // state 줄을 하나 걸러 뺀다. 설정, 생산, 죽음, 명령, 결과 줄은 그대로 둔다.
    private static string Thin(string log)
    {
        var kept = new StringBuilder(log.Length);
        bool drop = false;
        foreach (var line in log.Split('\n'))
        {
            if (line.Length == 0) continue;
            if (line.StartsWith("{\"k\":\"state\"", StringComparison.Ordinal) && (drop = !drop)) continue;
            kept.Append(line).Append('\n');
        }
        return kept.ToString();
    }

    private static void Add(ZipArchive zip, string name, string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        using var into = zip.CreateEntry(name).Open();
        into.Write(data, 0, data.Length);
    }

    private void Update()
    {
        if (sending || Time.unscaledTime < next) return;
        next = Time.unscaledTime + RETRY;
        if (Enabled && Directory.Exists(Folder)) StartCoroutine(Send());
    }

    private IEnumerator Send()
    {
        sending = true;
        foreach (var path in Directory.GetFiles(Folder, "*.zip"))
        {
            var part = Path.GetFileName(path).Split(new[] { "__" }, StringSplitOptions.None);
            byte[] data = null;
            try { if (part.Length == 3) data = File.ReadAllBytes(path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning(e.Message); }
            if (data == null) continue;
            string body = $"{{\"mode\":\"{part[0]}\",\"ver\":{part[1]},\"name\":\"{part[0]}_{part[2]}\",\"data\":\"{Convert.ToBase64String(data)}\"}}";
            using var request = new UnityWebRequest(address, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "text/plain");
            request.timeout = 60;
            yield return request.SendWebRequest();
            string answer = request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : "";
            if (answer.StartsWith("hold")) continue; // 스크립트를 다시 배포하기 전까지 이 모드만 남겨 둔다
            if (!answer.StartsWith("ok") && !answer.StartsWith("reject")) break; // 다음에 다시
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning(e.Message); }
        }
        sending = false;
    }
}
