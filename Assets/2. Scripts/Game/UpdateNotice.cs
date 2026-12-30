using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

// 빌드 번호는 "새 버전 올리기"(Editor/ReleaseUpload.cs)가 Resources/build_number.txt에 적는다.
public class UpdateNotice : MonoBehaviour
{
    private Canvas canvas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if !LT_BALANCE
        if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.WindowsPlayer) return;
        DontDestroyOnLoad(new GameObject("[UpdateNotice]", typeof(UpdateNotice)));
#endif
    }

    private IEnumerator Start()
    {
        var file = Resources.Load<TextAsset>("build_number");
        if (file == null || !int.TryParse(file.text.Trim(), out int mine)) yield break; // 번호 없이 만든 빌드는 묻지 않는다

        if (mine <= 0) yield break;
        bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
        string url = null, note = null;
        // Search multiple pages when only the other platform has shipped recently.
        for (int page = 1; page <= 5; page++)
        {
            using var request = UnityWebRequest.Get($"https://api.github.com/repos/{ReleasePolicy.Repository}/releases?per_page=100&page={page}");
            request.SetRequestHeader("Accept", "application/vnd.github+json");
            request.timeout = 15;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) break;
            ReleasePolicy.Release[] items;
            try { items = JsonUtility.FromJson<ReleasePolicy.Page>("{\"items\":" + request.downloadHandler.text + "}").items; }
            catch (Exception) { break; }
            ReleasePolicy.Select(items, windows, ref mine, ref url, ref note);
            if (items == null || items.Length < 100 || url != null) break;
        }
        if (url == null) yield break;

        // 판을 하는 중에는 끼어들지 않는다.
        while (GameManager.I == null || GameManager.I.isGameStarted || Ltk.Font == null) yield return new WaitForSecondsRealtime(0.5f);
        Show(url, note, windows);
    }

    private void Show(string address, string note, bool windows)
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
        var words = Ltk.Text(window, 40f, 95f, 780f, 120f, note ?? "",
                             26f, Ltk.Ink, TextAlignmentOptions.Center);
        words.richText = false;
        Ltk.Text(window, 40f, 220f, 780f, 95f, windows
            ? "ZIP을 받은 뒤 게임을 종료하세요.\n새 폴더에 모두 풀고 LineTactics.exe를 실행하세요."
            : "APK를 받은 뒤 파일을 눌러 설치하세요.", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        words.textWrappingMode = TextWrappingModes.Normal;
        words.overflowMode = TextOverflowModes.Ellipsis;
        Ltk.Button(window, 130f, 330f, 280f, 80f, "나중에", Ltk.Card, Ltk.Ink, () => Destroy(canvas.gameObject), 30f);
        Ltk.Button(window, 450f, 330f, 280f, 80f, "받기", Ltk.Gold, Ltk.Ink, () => { Application.OpenURL(address); Destroy(canvas.gameObject); }, 30f);
    }
}
