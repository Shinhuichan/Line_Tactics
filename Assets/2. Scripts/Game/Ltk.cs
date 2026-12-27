using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// 코드로 만드는 창에서 함께 쓰는 부품. 이름이 Ltk로 시작하면 다른 자동 꾸밈이 건드리지 않는다.
public static class Ltk
{
    public static readonly Color Ink = new Color32(36, 34, 44, 255);
    public static readonly Color Cream = new Color32(255, 248, 228, 255);   // 흰색 대신 쓴다
    public static readonly Color Paper = new Color32(246, 238, 218, 255);
    public static readonly Color Card = new Color32(255, 252, 240, 255);
    public static readonly Color Shade = new Color32(222, 208, 176, 255);
    public static readonly Color Gold = new Color32(246, 190, 60, 255);
    public static readonly Color Blue = new Color32(64, 116, 200, 255);
    public static readonly Color Red = new Color32(204, 74, 62, 255);
    public static readonly Color Green = new Color32(78, 146, 72, 255);
    public static readonly Color Purple = new Color32(126, 90, 168, 255);
    public static readonly Color Orange = new Color32(214, 120, 40, 255);

    private static Sprite round, flat;
    private static TMP_FontAsset gameFont;

    // 화면의 다른 글씨와 같은 글꼴. 배치 코드보다 먼저 불려도 게임 버튼에서 찾아 온다.
    public static TMP_FontAsset Font
    {
        get
        {
            if (UILayout.TmpFont != null) return UILayout.TmpFont;
            if (gameFont != null) return gameFont;
            var button = GameObject.Find("Btn_Advance");
            var label = button != null ? button.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (label != null) gameFont = label.font;
            if (gameFont != null) gameFont.isMultiAtlasTexturesEnabled = true;
            return gameFont;
        }
    }

    // 둥근 모서리에 어두운 테두리를 두른 늘림 그림
    public static Sprite Round
    {
        get
        {
            if (round != null) return round;
            const int size = 56, radius = 18;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius), 0f);
                    float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool edge = d > radius - 4f || x < 4 || y < 4 || x >= size - 4 || y >= size - 4;
                    Color color = edge ? Ink : Color.white;
                    color.a *= Mathf.Clamp01(radius - d + 0.5f);
                    texture.SetPixel(x, y, color);
                }
            texture.Apply();
            round = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                  SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
            round.name = "ltk_round";
            return round;
        }
    }

    public static Sprite Flat
    {
        get
        {
            if (flat != null) return flat;
            flat = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            flat.name = "ltk_flat";
            return flat;
        }
    }

    public static Canvas Canvas(Transform parent, string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return canvas;
    }

    // 왼쪽 위를 기준으로 놓는다.
    public static RectTransform Area(Transform parent, float x, float y, float width, float height, string name = "LtkArea")
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    public static Image Box(Transform parent, float x, float y, float width, float height, Color color, bool rounded = true)
    {
        var image = Area(parent, x, y, width, height, "LtkBox").gameObject.AddComponent<Image>();
        image.sprite = rounded ? Round : Flat;
        image.type = rounded ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        return image;
    }

    public static TextMeshProUGUI Text(Transform parent, float x, float y, float width, float height, string value,
                                       float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        var text = Area(parent, x, y, width, height, "LtkText").gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) text.font = Font;
        // 창의 글씨 크기는 제목, 본문, 작은 글씨 세 가지로 맞춘다.
        size = size >= 30f ? 36f : size >= 19f ? 24f : 20f;
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMax = size;
        text.fontSizeMin = 15f;
        text.color = color;
        text.alignment = align;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    public static Button Button(Transform parent, float x, float y, float width, float height, string label,
                                Color color, Color textColor, UnityAction click, float size = 20f)
    {
        var image = Box(parent, x, y, width, height, color);
        var button = image.gameObject.AddComponent<Button>();
        image.gameObject.AddComponent<TouchReach>();
        if (click != null) button.onClick.AddListener(click);
        if (label.Length > 0) Text(image.transform, 8f, 2f, width - 16f, height - 4f, label, size, textColor, TextAlignmentOptions.Center);
        return button;
    }

    public static void Clear(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i).gameObject;
            child.SetActive(false);
            Object.Destroy(child);
        }
    }
}
