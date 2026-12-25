using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 휴대폰 화면 맞춤. 카메라 구멍에 가리는 자리를 비우고(안전 영역), 상태 표시줄을 감추고,
// 가로로 긴 화면에 남는 폭만큼 직접 플레이의 조작 창을 키운다. PC에서는 아무것도 바꾸지 않는다.
[DefaultExecutionOrder(1000)] // 화면을 배치하는 코드보다 뒤에 돈다
public class ScreenFit : MonoBehaviour
{
    private const float MAX_BOOST = 1.18f;

    public static bool Phone => Application.isMobilePlatform;

    private static Rect safe;
    private static int safeFrame = -1;

    // 가려지지 않는 자리(화면 좌표, 아래가 0)
    public static Rect Safe
    {
        get
        {
            if (!Phone) return new Rect(0f, 0f, Screen.width, Screen.height);
            if (safeFrame == Time.frameCount) return safe;
            safeFrame = Time.frameCount;
            var area = Screen.safeArea;
            float left = area.xMin, right = area.xMax;
            foreach (var hole in Screen.cutouts) // 안전 영역에 빠진 기기를 위해 구멍도 따로 본다
            {
                if (hole.xMin <= 2f) left = Mathf.Max(left, hole.xMax);
                else if (hole.xMax >= Screen.width - 2f) right = Mathf.Min(right, hole.xMin);
            }
            safe = Rect.MinMaxRect(left, area.yMin, right, area.yMax);
            return safe;
        }
    }

    // 1920x1080 화면이 안전 영역에 꼭 들어가는 배율
    private static float Base => Mathf.Min(Safe.width / UILayout.Reference.x, Safe.height / UILayout.Reference.y);

    // 키우는 것은 직접 플레이 중에만 한다. 관전 판과 창, 결과 화면은 높이 1080을 다 쓴다.
    public static float Boost
    {
        get
        {
            var game = GameManager.I;
            if (!Phone || game == null || !game.isGameStarted || game.IsGameOver || Spectator.Active || GameSettings.WindowOpen) return 1f;
            return Mathf.Clamp(Safe.width / (UILayout.Reference.x * Base), 1f, MAX_BOOST);
        }
    }

    public static float HudScale => Base * Boost;

    // 화면 좌표(Input.mousePosition)를 HUD 좌표(안전 영역의 왼쪽 위가 0)로 바꾸고, 거꾸로도 바꾼다.
    public static Vector2 ToHud(Vector3 screen)
    {
        var area = Safe;
        float s = HudScale;
        return new Vector2((screen.x - area.xMin) / s, (area.yMax - screen.y) / s);
    }

    public static Vector2 ToScreen(float x, float y)
    {
        var area = Safe;
        float s = HudScale;
        return new Vector2(area.xMin + x * s, area.yMax - y * s);
    }

    public static Matrix4x4 HudMatrix
    {
        get
        {
            var area = Safe;
            float s = HudScale;
            return Matrix4x4.TRS(new Vector3(area.xMin, Screen.height - area.yMax, 0f), Quaternion.identity, new Vector3(s, s, 1f));
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!Phone) return;
        Screen.fullScreen = true;
        var go = new GameObject("[ScreenFit]");
        DontDestroyOnLoad(go);
        go.AddComponent<ScreenFit>();
    }

    private void OnApplicationFocus(bool focus) { if (focus) Screen.fullScreen = true; }

    private struct Anchors { public Vector2 min, max, fitMin, fitMax; }

    private readonly Dictionary<RectTransform, Anchors> moved = new Dictionary<RectTransform, Anchors>();
    private readonly List<RectTransform> gone = new List<RectTransform>();
    private Canvas[] canvases = new Canvas[0];
    private float refresh;
    private Vector2 low, high;

    private void LateUpdate()
    {
        refresh -= Time.unscaledDeltaTime;
        if (refresh <= 0f)
        {
            refresh = 0.3f;
            canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            gone.Clear();
            foreach (var pair in moved)
                if (pair.Key == null) gone.Add(pair.Key);
            foreach (var key in gone) moved.Remove(key);
        }

        var area = Safe;
        low = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        high = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        float boost = Boost;
        foreach (var canvas in canvases)
        {
            if (canvas == null || !canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
            // 배율은 안전 영역에 맞춘다. 직접 만든 창(로비, 메뉴, 관전)은 1080 높이를 다 쓰므로 키우지 않는다.
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                float s = canvas.name.StartsWith("Ltk") ? Base : Base * boost;
                scaler.referenceResolution = new Vector2(Screen.width / s, Screen.height / s);
            }
            Fit(canvas.transform);
        }
    }

    // 화면 전체를 덮는 배경은 그대로 두고, 그 안의 것과 나머지 창의 기준점을 안전 영역 안으로 옮긴다.
    private void Fit(Transform parent)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            var rect = parent.GetChild(i) as RectTransform;
            if (rect == null || FollowsWorld(rect)) continue;
            // 화면을 다 덮는 그림은 옮기지 않는다. 옮기면 비운 자리에 지난 그림이 남아 두 겹으로 보인다.
            if (rect.GetComponent<LobbyArt>() != null || rect.name == "MenuBackdrop") continue;
            if (rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one && rect.offsetMin == Vector2.zero && rect.offsetMax == Vector2.zero)
            {
                if (rect.GetComponent<ScrollRect>() == null && rect.GetComponent<LayoutGroup>() == null) Fit(rect);
                continue;
            }
            if (!moved.TryGetValue(rect, out var a) || rect.anchorMin != a.fitMin || rect.anchorMax != a.fitMax)
            {
                a.min = rect.anchorMin;
                a.max = rect.anchorMax;
            }
            a.fitMin = low + Vector2.Scale(a.min, high - low);
            a.fitMax = low + Vector2.Scale(a.max, high - low);
            if (rect.anchorMin != a.fitMin) rect.anchorMin = a.fitMin;
            if (rect.anchorMax != a.fitMax) rect.anchorMax = a.fitMax;
            moved[rect] = a;
        }
    }

    // 전장의 자리나 손가락 자리를 따라 놓는 것은 옮기지 않는다.
    private static bool FollowsWorld(RectTransform rect)
    {
        var floating = FloatingTextManager.I;
        return rect.GetComponent<TooltipManager>() != null || rect.GetComponent<FloatingTextManager>() != null ||
               floating != null && floating.floatingPointTransform == rect;
    }
}
