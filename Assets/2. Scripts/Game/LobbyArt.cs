using UnityEngine;
using UnityEngine.UI;

// 로비 그림을 잘리지 않게 놓는다: 아래 띠를 뺀 자리에 그림 전체를 맞추고,
// 남는 좌우(좁은 화면은 위)는 그림 가장자리 색을 흐리게 늘려 채운 뒤 경계를 섞는다.
public class LobbyArt : MonoBehaviour
{
    private const float BAND = 160f, SKY_SPARE = 40f, BLEND = 90f;
    private RawImage art, left, right, top, fadeLeft, fadeRight, fadeTop;
    private bool band;
    private Vector2 laid;

    public static GameObject Make(Transform canvas, bool withBand)
    {
        var texture = Resources.Load<Texture2D>("LTArt/World/lobby");
        if (texture == null) return null;
        var holder = new GameObject("LobbyPicture", typeof(RectTransform));
        holder.transform.SetParent(canvas, false);
        holder.transform.SetAsFirstSibling();
        var rect = (RectTransform)holder.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var view = holder.AddComponent<LobbyArt>();
        view.band = withBand;
        view.Build(texture);
        view.Layout();
        return holder;
    }

    private void Build(Texture2D texture)
    {
        const int W = 48, H = 27;
        Color[] small = Shrink(texture, W, H); // 아랫줄부터
        var columnLeft = new Color[H];
        var columnRight = new Color[H];
        for (int y = 0; y < H; y++) { columnLeft[y] = small[y * W]; columnRight[y] = small[y * W + W - 1]; }
        var rowTop = new Color[W];
        for (int x = 0; x < W; x++) rowTop[x] = small[(H - 1) * W + x];

        left = Piece(Strip(1, H, (x, y) => columnLeft[y]));
        right = Piece(Strip(1, H, (x, y) => columnRight[y]));
        top = Piece(Strip(W, 1, (x, y) => rowTop[x]));
        art = Piece(texture);
        fadeLeft = Piece(Strip(2, H, (x, y) => Faded(columnLeft[y], x == 0 ? 1f : 0f)));
        fadeRight = Piece(Strip(2, H, (x, y) => Faded(columnRight[y], x == 1 ? 1f : 0f)));
        fadeTop = Piece(Strip(W, 2, (x, y) => Faded(rowTop[x], y == 1 ? 1f : 0f)));
    }

    private static Color Faded(Color color, float alpha) { color.a = alpha; return color; }

    // 절반씩 줄여 가며 읽으면 가장자리가 흐리게 뭉개진다.
    private static Color[] Shrink(Texture2D source, int width, int height)
    {
        var before = RenderTexture.active;
        Texture current = source;
        RenderTexture held = null;
        int w = source.width, h = source.height;
        while (w > width || h > height)
        {
            w = Mathf.Max(width, w / 2);
            h = Mathf.Max(height, h / 2);
            var next = RenderTexture.GetTemporary(w, h, 0);
            Graphics.Blit(current, next);
            if (held != null) RenderTexture.ReleaseTemporary(held);
            current = held = next;
        }
        RenderTexture.active = held;
        var read = new Texture2D(width, height, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        read.Apply();
        RenderTexture.active = before;
        if (held != null) RenderTexture.ReleaseTemporary(held);
        var pixels = read.GetPixels();
        Destroy(read);
        return pixels;
    }

    private static Texture2D Strip(int width, int height, System.Func<int, int, Color> color)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) texture.SetPixel(x, y, color(x, y));
        texture.Apply();
        return texture;
    }

    private RawImage Piece(Texture texture)
    {
        var piece = new GameObject("Piece", typeof(RectTransform)).AddComponent<RawImage>();
        piece.transform.SetParent(transform, false);
        piece.texture = texture;
        piece.raycastTarget = false;
        var rect = piece.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        return piece;
    }

    private static void Put(RawImage piece, float x, float y, float width, float height)
    {
        piece.enabled = width > 0.5f && height > 0.5f;
        piece.rectTransform.anchoredPosition = new Vector2(x, -y);
        piece.rectTransform.sizeDelta = new Vector2(width, height);
    }

    private void Update() => Layout();

    // 새 캔버스는 첫 화면을 그리기 직전에야 배율이 잡힌다. 그때 바로 다시 놓지 않으면, 경기를 불러오느라
    // 멈춘 그 한 장에 그림이 왼쪽 위로 몰리고 오른쪽 아래가 빈다.
    private void OnRectTransformDimensionsChange()
    {
        if (art != null && fadeTop != null) Layout();
    }

    private void Layout()
    {
        var size = ((RectTransform)transform).rect.size;
        if (size == laid || size.x <= 0f || size.y <= 0f) return;
        laid = size;
        // 로비의 배치는 화면 가운데의 1920x1080 안에 있으므로 띠의 윗변도 거기서 잰다.
        // 휴대폰은 단추들이 안전 영역 가운데에 놓이므로 띠의 윗변도 그만큼 옮겨 잰다.
        float shift = (Screen.height * 0.5f - ScreenFit.Safe.center.y) * size.y / Mathf.Max(1, Screen.height);
        float area = band ? (size.y - 1080f) * 0.5f + 1080f - BAND + shift : size.y;
        float k = Mathf.Min(area / (1080f - (band ? SKY_SPARE : 0f)), size.x / 1920f);
        float width = 1920f * k, height = 1080f * k;
        float x = (size.x - width) * 0.5f, y = area - height, seen = Mathf.Max(0f, y);
        Put(art, x, y, width, height);
        Put(left, 0f, seen, x + 1f, area - seen);
        Put(right, x + width - 1f, seen, size.x - x - width + 1f, area - seen);
        Put(top, 0f, 0f, size.x, y > 0.5f ? y + 1f : 0f);
        float side = x > 0.5f ? BLEND : 0f;
        Put(fadeLeft, x, seen, side, area - seen);
        Put(fadeRight, x + width - side, seen, side, area - seen);
        Put(fadeTop, x, y, width, y > 0.5f ? BLEND : 0f);
    }

    private void OnDestroy()
    {
        foreach (var piece in new[] { left, right, top, fadeLeft, fadeRight, fadeTop })
            if (piece != null && piece.texture != null) Destroy(piece.texture);
    }
}
