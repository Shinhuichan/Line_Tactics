using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 모드의 최종 보상 광고: 빛이 번갈아 반짝이고 눈이나 폭죽 조각이 내린다. 다른 단추를 가리지 않는 빈자리에만 놓는다.
public class RewardAd : MonoBehaviour
{
    public enum Kind { Christmas, NewYear, Summer }

    private RectTransform[] bits;
    private float[] speed, sway;
    private Image frame, ray;
    private float width, height;
    private Color glow;

    public static void Make(Transform parent, float x, float y, float w, float h, Kind kind, string mode, string goal, string progress, bool earned)
    {
        bool snow = kind == Kind.Christmas;
        Color back = snow ? new Color32(24, 78, 60, 255) : kind == Kind.Summer ? new Color32(16, 86, 130, 255) : new Color32(140, 32, 40, 255);
        var box = Ltk.Box(parent, x, y, w, h, back);
        box.raycastTarget = false;
        var ad = box.gameObject.AddComponent<RewardAd>();
        ad.width = w;
        ad.height = h;
        ad.frame = box;
        ad.glow = back;
        box.gameObject.AddComponent<RectMask2D>();

        ad.ray = Ltk.Box(box.transform, 0f, 8f, 70f, h - 16f, new Color(1f, 0.92f, 0.6f, 0.16f), false);
        ad.ray.raycastTarget = false;

        ad.bits = new RectTransform[26];
        ad.speed = new float[26];
        ad.sway = new float[26];
        for (int i = 0; i < ad.bits.Length; i++)
        {
            Color color = snow ? new Color(1f, 1f, 1f, 0.85f) : i % 3 == 0 ? (Color)Ltk.Gold : i % 3 == 1 ? (Color)Ltk.Orange : new Color(1f, 0.85f, 0.4f, 0.9f);
            float size = snow ? 6f + i % 3 * 3f : 7f + i % 4 * 3f;
            var bit = Ltk.Box(box.transform, 0f, 0f, size, size, color, false);
            bit.raycastTarget = false;
            var rect = bit.rectTransform;
            rect.anchoredPosition = new Vector2(Random.Range(0f, w), -Random.Range(0f, h));
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            ad.bits[i] = rect;
            ad.speed[i] = Random.Range(22f, 60f);
            ad.sway[i] = Random.Range(0f, 6f);
        }

        // 낮은 광고(방식 선택에 셋을 쌓을 때)는 줄 간격을 좁힌다.
        bool low = h < 280f;
        string skin = snow ? "크리스마스 스킨" : kind == Kind.Summer ? "바캉스 스킨" : "설날 스킨";
        Ltk.Text(box.transform, 16f, 10f, w - 32f, 34f, mode + " 최종 보상", 24f, Ltk.Cream, TextAlignmentOptions.Center);
        Ltk.Text(box.transform, 16f, low ? 48f : h * 0.5f - 46f, w - 32f, low ? 52f : 60f, skin, 36f, Ltk.Gold, TextAlignmentOptions.Center);
        Ltk.Text(box.transform, 16f, low ? 106f : h * 0.5f + 14f, w - 32f, 34f, goal, 24f, Ltk.Cream, TextAlignmentOptions.Center);
        Ltk.Text(box.transform, 16f, low ? 148f : h - 78f, w - 32f, 30f, earned ? "획득! 옷장에서 입어 보세요" : progress, 20f, Ltk.Cream, TextAlignmentOptions.Center);
        Ltk.Text(box.transform, 16f, low ? 188f : h - 44f, w - 32f, 28f, "옷장에서 미리 볼 수 있습니다", 19f, Ltk.Shade, TextAlignmentOptions.Center);
    }

    private void Update()
    {
        if (bits == null) return;
        float passed = Time.unscaledDeltaTime, now = Time.unscaledTime;
        for (int i = 0; i < bits.Length; i++)
        {
            var at = bits[i].anchoredPosition;
            at.y -= speed[i] * passed;
            at.x += Mathf.Sin(now * 2f + sway[i]) * 14f * passed;
            if (at.y < -height) at = new Vector2(Random.Range(0f, width), 6f);
            bits[i].anchoredPosition = at;
        }
        ray.rectTransform.anchoredPosition = new Vector2(Mathf.Repeat(now * 260f, width + 500f) - 100f, -8f);
        frame.color = Color.Lerp(glow, glow * 1.3f, 0.5f + 0.5f * Mathf.Sin(now * 3f));
    }
}
