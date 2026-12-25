using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 안개를 화면에 그린다: 안 보이는 땅은 어둡게 덮고, 안 보이는 적 유닛과 아직 못 본 적 거점은 감춘다.
// 봇 대 봇 관전에서는 모두 보인다.
public class FogView : MonoBehaviour
{
    private const float DARK = 0.5f, FADE = 0.6f; // 안개가 걷히고 덮이는 데 걸리는 시간(초)
    private bool fading;
    private Texture2D texture;
    private SpriteRenderer cover;
    private Color32[] pixels;
    private int drawn = -1, shown = -1;
    private readonly HashSet<GameObject> hidden = new HashSet<GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[FogView]", typeof(FogView));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    // 관전 시야. 기본은 두 편의 시야를 합친 것(BOTH)이고, F8로 한 편의 시야나 전부 보기(-1)로 바꾼다.
    public const int BOTH = 2;
    public static int Watching = BOTH;

    private static bool Running => FogOfWar.Enabled && GameManager.I != null && GameManager.I.isGameStarted && !GameManager.I.IsGameOver;
    public static bool Active => Running && !Spectator.Active;
    // 관전 시야: 합친 시야 → 파랑 → 빨강 → 전부
    public static void NextView()
    {
        Watching = Watching == BOTH ? 0 : Watching == 0 ? 1 : Watching == 1 ? -1 : BOTH;
        Spectator.Announce("시야: " + (Watching == BOTH ? "두 편 합침" : Watching == -1 ? "안개 없음" : Sides.Team(Watching)));
    }
    private static int Viewer => !Running ? -1 : Spectator.Active ? Watching : 0;

    private void LateUpdate()
    {
        if (Spectator.Active && Input.GetKeyDown(KeyCode.F8)) NextView();
        int me = Viewer;
        if (me != shown)
        {
            foreach (var go in hidden) if (go != null) Show(go, true);
            hidden.Clear();
            foreach (var go in barless) if (go != null) Show(go, true);
            barless.Clear();
            shown = me;
            drawn = -1;
        }
        if (me < 0)
        {
            if (cover != null) cover.gameObject.SetActive(false);
            return;
        }
        if (cover == null) Build();
        cover.gameObject.SetActive(true);
        FogOfWar.Refresh();

        string other = me == 0 ? "Enemy" : "Player";
        bool both = me == BOTH; // 유닛과 건물은 제 편 눈에 늘 보이므로 감출 것이 없고, 아무도 못 보는 땅만 어둡다
        foreach (var u in UnitController.activeUnits)
            if (u != null) Apply(u.gameObject, both || !u.CompareTag(other) || FogOfWar.Sees(me, u.transform.position)); // 재사용된 유닛은 다시 보이게
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            bool known = both || !b.CompareTag(other) || FogOfWar.Knows(me, b);
            Apply(b.gameObject, known);
            // 알고는 있지만 지금 안 보이는 적 거점은 건물만 남기고 체력바는 감춘다.
            if (known) Bars(b.gameObject, both || !b.CompareTag(other) || FogOfWar.Sees(me, b.transform.position));
        }

        if (drawn == FogOfWar.Version && !fading) return;
        drawn = FogOfWar.Version;
        // 관전에서는 시야가 화면과 함께 바뀌므로 서서히 걷고 덮는다. 플레이 중 안개는 전과 같다.
        bool smooth = Spectator.Active;
        float step = smooth ? Mathf.Max(1, Mathf.CeilToInt(DARK * 255f * Mathf.Min(Time.unscaledDeltaTime, 0.1f) / FADE)) : 70f;
        fading = false;
        for (int i = 0; i < pixels.Length; i++)
        {
            float goal = (both ? FogOfWar.Cell(0, i) || FogOfWar.Cell(1, i) : FogOfWar.Cell(me, i)) ? 0f : DARK * 255f;
            pixels[i].a = (byte)Mathf.MoveTowards(pixels[i].a, goal, step);
            if (smooth && Mathf.Abs(pixels[i].a - goal) >= 1f) fading = true;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false);
    }

    // 새로 붙는 그림(그래픽 시트, 체력바)까지 매번 다시 감춘다.
    private void Apply(GameObject go, bool visible)
    {
        if (visible)
        {
            if (hidden.Remove(go)) Show(go, true);
        }
        else
        {
            hidden.Add(go);
            Show(go, false);
        }
    }

    private readonly HashSet<GameObject> barless = new HashSet<GameObject>();

    private void Bars(GameObject go, bool visible)
    {
        if (visible && !barless.Remove(go)) return;
        if (!visible) barless.Add(go);
        go.GetComponentsInChildren(true, canvases);
        foreach (var c in canvases) c.enabled = visible;
    }

    private static readonly List<Renderer> renderers = new List<Renderer>();
    private static readonly List<Canvas> canvases = new List<Canvas>();

    private static void Show(GameObject go, bool visible)
    {
        go.GetComponentsInChildren(true, renderers);
        foreach (var r in renderers) r.forceRenderingOff = !visible;
        go.GetComponentsInChildren(true, canvases);
        foreach (var c in canvases) c.enabled = visible;
    }

    private void Build()
    {
        texture = new Texture2D(FogOfWar.WIDTH, FogOfWar.HEIGHT, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        pixels = new Color32[FogOfWar.WIDTH * FogOfWar.HEIGHT];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(12, 18, 30, 0);
        cover = new GameObject("FogCover").AddComponent<SpriteRenderer>();
        cover.transform.SetParent(transform, false);
        cover.sprite = Sprite.Create(texture, new Rect(0, 0, FogOfWar.WIDTH, FogOfWar.HEIGHT), Vector2.zero, 1f);
        cover.transform.position = new Vector3(FogOfWar.Min.x, FogOfWar.Min.y, 0f);
        cover.sortingOrder = 60;
        Surround();
    }

    // 지도 밖까지 화면에 들어오면(전체 보기, 넓은 화면) 그 둘레도 같은 어둠으로 덮는다.
    private const float MARGIN = 300f;

    private void Surround()
    {
        var white = new Texture2D(1, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        white.SetPixel(0, 0, Color.white);
        white.Apply(false);
        var square = Sprite.Create(white, new Rect(0, 0, 1, 1), Vector2.zero, 1f);
        float x = FogOfWar.Min.x, y = FogOfWar.Min.y, w = FogOfWar.WIDTH, h = FogOfWar.HEIGHT;
        Band(square, x - MARGIN, y - MARGIN, w + MARGIN * 2f, MARGIN); // 아래
        Band(square, x - MARGIN, y + h, w + MARGIN * 2f, MARGIN);      // 위
        Band(square, x - MARGIN, y, MARGIN, h);                        // 왼쪽
        Band(square, x + w, y, MARGIN, h);                             // 오른쪽
    }

    private void Band(Sprite square, float x, float y, float w, float h)
    {
        var band = new GameObject("FogEdge").AddComponent<SpriteRenderer>();
        band.transform.SetParent(cover.transform, false);
        band.transform.position = new Vector3(x, y, 0f);
        band.transform.localScale = new Vector3(w, h, 1f);
        band.sprite = square;
        band.color = new Color32(12, 18, 30, (byte)(DARK * 255f));
        band.sortingOrder = cover.sortingOrder;
    }
}
