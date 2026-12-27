using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

// 휴대폰 게임을 켜면 GitHub 릴리스에 더 새 APK가 있는지 보고 알린다. '나중에'를 누르면 그대로 한다.
// 빌드 번호는 "새 버전 올리기"(Editor/ReleaseUpload.cs)가 Resources/build_number.txt에 적는다.
public class UpdateNotice : MonoBehaviour
{
    public const string REPOSITORY = "Shinhuichan/Line_Tactics";
    public const string TAG = "apk-";

    [Serializable] private class Asset { public string name, browser_download_url; }
    [Serializable] private class Release { public string tag_name, body; public Asset[] assets; }

    private Canvas canvas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.platform != RuntimePlatform.Android) return;
        DontDestroyOnLoad(new GameObject("[UpdateNotice]", typeof(UpdateNotice)));
    }

    private IEnumerator Start()
    {
        var file = Resources.Load<TextAsset>("build_number");
        if (file == null || !int.TryParse(file.text.Trim(), out int mine)) yield break; // 번호 없이 만든 빌드는 묻지 않는다

        using var request = UnityWebRequest.Get($"https://api.github.com/repos/{REPOSITORY}/releases/latest");
        request.SetRequestHeader("Accept", "application/vnd.github+json");
        request.timeout = 15;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success) yield break;
        var release = JsonUtility.FromJson<Release>(request.downloadHandler.text);
        if (release?.tag_name == null || !release.tag_name.StartsWith(TAG) || !int.TryParse(release.tag_name.Substring(TAG.Length), out int latest) || latest <= mine) yield break;
        var apk = release.assets == null ? null : Array.Find(release.assets, a => a.name.EndsWith(".apk"));
        if (apk == null) yield break;

        // 판을 하는 중에는 끼어들지 않는다.
        while (GameManager.I == null || GameManager.I.isGameStarted || Ltk.Font == null) yield return new WaitForSecondsRealtime(0.5f);
        Show(apk.browser_download_url, release.body);
    }

    private void Show(string address, string note)
    {
        canvas = Ltk.Canvas(transform, "LtkUpdate", 30500);
        var dim = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color(0.08f, 0.07f, 0.1f, 0.75f), false).rectTransform;
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one;
        dim.pivot = new Vector2(0.5f, 0.5f);
        dim.anchoredPosition = dim.sizeDelta = Vector2.zero;

        var window = Ltk.Box(dim, 0f, 0f, 860f, 440f, Ltk.Paper).rectTransform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        Ltk.Text(window, 30f, 30f, 800f, 56f, "새 버전이 나왔습니다", 38f, Ltk.Ink, TextAlignmentOptions.Center);
        var words = Ltk.Text(window, 40f, 110f, 780f, 190f, string.IsNullOrEmpty(note) ? "'받기'를 누르면 새 설치 파일을 내려받습니다.\n다 받으면 파일을 눌러 설치하세요." : note,
                             26f, Ltk.Ink, TextAlignmentOptions.Center);
        words.textWrappingMode = TextWrappingModes.Normal;
        words.overflowMode = TextOverflowModes.Ellipsis;
        Ltk.Button(window, 130f, 330f, 280f, 80f, "나중에", Ltk.Card, Ltk.Ink, () => Destroy(canvas.gameObject), 30f);
        Ltk.Button(window, 450f, 330f, 280f, 80f, "받기", Ltk.Gold, Ltk.Ink, () => { Application.OpenURL(address); Destroy(canvas.gameObject); }, 30f);
    }
}
