using System.Collections.Generic;
using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 유닛 실험실 편성 화면: 아래 목록의 유닛을 양쪽 지점 원에 끌어다 놓는다. 놓은 자리가 시작 위치다.
public static class LabUI
{
    private const float WIDTH = 1840f, CIRCLE = 520f, TILE = 150f;

    public static int Stamp { get; private set; } // 바뀌면 로비가 다시 그린다

    private static int tab, picked = -1, research = -1, batch = 1;
    private static bool loaded;
    private static string note = "";
    private static readonly RectTransform[] fields = new RectTransform[2];
    private static RectTransform page;

    private static void Changed(string say = "") { note = say; Stamp++; }

    private static readonly Dictionary<UnitType, Sprite> faces = new Dictionary<UnitType, Sprite>();

    // 그림에는 둘레의 빈 자리가 커서, 몸이 있는 부분만 잘라 칸을 채운다.
    public static Sprite Face(UnitType type)
    {
        if (faces.TryGetValue(type, out var cut) && cut != null) return cut;
        var whole = Whole(type);
        return whole != null ? faces[type] = Trim(whole) : null;
    }

    private static Sprite Trim(Sprite whole)
    {
        var tex = whole.texture;
        var area = whole.textureRect;
        int w = (int)area.width, h = (int)area.height;
        var render = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(tex, render, new Vector2(area.width / tex.width, area.height / tex.height), new Vector2(area.x / tex.width, area.y / tex.height));
        var before = RenderTexture.active;
        RenderTexture.active = render;
        var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
        copy.Apply();
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(render);

        var pixels = copy.GetPixels32();
        int left = w, right = -1, bottom = h, top = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].a <= 40) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < bottom) bottom = y;
                if (y > top) top = y;
            }
        if (right < left) return whole;
        return Sprite.Create(copy, new Rect(left, bottom, right - left + 1, top - bottom + 1), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite Whole(UnitType type)
    {
        var sprite = Skins.FrontSprite(type, "", Anim.Idle, 0) ?? Skins.UnitSprite(type, "", Anim.Idle, 0, 0);
        return sprite != null ? sprite : Lab.DataOf(type)?.icon;
    }

    private static void Picture(Transform parent, float x, float y, float size, UnitType type) => Picture(parent, x, y, size, size, type);

    private static void Picture(Transform parent, float x, float y, float width, float height, UnitType type)
    {
        var sprite = Face(type);
        if (sprite == null) return;
        var image = Ltk.Box(parent, x, y, width, height, Color.white, false);
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    public static void Draw(RectTransform panel, System.Action back)
    {
        page = panel;
        if (SpawnManager.I == null) return;
        Angelic.Install();
        if (!loaded) { loaded = true; if (!Lab.Ready) Lab.LoadLast(); }

        Ltk.Text(panel, 20f, 12f, WIDTH - 40f, 48f, "유닛 실험실", 36f, Ltk.Ink, TextAlignmentOptions.Center);
        if (research >= 0) { DrawResearch(panel); return; }

        for (int side = 0; side < 2; side++) DrawSide(panel, side, side == 0 ? 40f : WIDTH - 40f - CIRCLE);
        DrawMiddle(panel);
        DrawPalette(panel);

        Ltk.Button(panel, 40f, 940f, 300f, 64f, "← 뒤로", Ltk.Card, Ltk.Ink, () => back(), 26f);
        Ltk.Text(panel, 360f, 954f, 1020f, 36f, note.Length > 0 ? note : Lab.Ready ? "상대를 전멸시키면 승리입니다" : "양쪽에 한 명 이상 놓아야 시작합니다",
                 22f, Ltk.Purple, TextAlignmentOptions.Center);
        Ltk.Button(panel, WIDTH - 440f, 940f, 400f, 64f, "대전 시작", Lab.Ready ? Ltk.Gold : Ltk.Shade, Ltk.Ink, () => Lab.Fight(), 34f);
    }

    private static void DrawSide(Transform panel, int side, float x)
    {
        var army = Lab.Armies[side];
        Ltk.Text(panel, x, 66f, CIRCLE, 36f, $"{Sides.Color(side)}  {army.units.Count}/{Lab.LIMIT}명  ·  철 {Lab.Cost(side, false)}  ·  기름 {Lab.Cost(side, true)}",
                 28f, side == 0 ? Ltk.Blue : Ltk.Red, TextAlignmentOptions.Center);

        var field = Ltk.Box(panel, x, 108f, CIRCLE, CIRCLE, side == 0 ? new Color(0.72f, 0.81f, 0.95f) : new Color(0.96f, 0.76f, 0.72f));
        field.raycastTarget = true;
        fields[side] = field.rectTransform;
        var drop = field.gameObject.AddComponent<LabDrag>();
        drop.side = side;
        drop.index = -1;
        Groups(field.transform, side);
        if (army.units.Count == 0)
            Ltk.Text(field.transform, 40f, CIRCLE * 0.5f - 40f, CIRCLE - 80f, 80f, "여기에 유닛을 끌어다 놓으세요", 24f, Ltk.Ink, TextAlignmentOptions.Center);

        int count = army.research.Count;
        Ltk.Button(panel, x, 640f, 250f, 50f, count > 0 ? $"연구 {count}개 켬" : "연구 (꺼짐)", count > 0 ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                   () => { research = side; Changed(); }, 24f);
        Ltk.Button(panel, x + 270f, 640f, 250f, 50f, "비우기", Ltk.Card, Ltk.Ink, () => { Lab.Armies[side].units.Clear(); Changed(); }, 24f);
    }

    // 놓은 유닛은 종류별로 묶어, 앞줄에 설 것부터 칸에 가지런히 보여 준다.
    private static void Groups(Transform field, int side)
    {
        var count = new Dictionary<UnitType, int>();
        foreach (var p in Lab.Armies[side].units) { count.TryGetValue(p.type, out int n); count[p.type] = n + 1; }
        var types = new List<UnitType>(count.Keys);
        types.Sort(Lab.Order);
        int columns = types.Count <= 16 ? 4 : 6;
        int rows = Mathf.Max(columns, (types.Count + columns - 1) / columns);
        float cell = (CIRCLE - 16f) / rows;
        float left = (CIRCLE - cell * columns) * 0.5f;
        for (int i = 0; i < types.Count; i++)
        {
            var chip = Ltk.Box(field, left + i % columns * cell + 3f, 8f + i / columns * cell + 3f, cell - 6f, cell - 6f, Ltk.Card);
            chip.raycastTarget = true;
            Picture(chip.transform, 4f, 4f, cell - 14f, cell - 38f, types[i]);
            Ltk.Text(chip.transform, 2f, cell - 36f, cell - 10f, 28f, "×" + count[types[i]], 20f, Ltk.Ink, TextAlignmentOptions.Center);
            var drag = chip.gameObject.AddComponent<LabDrag>();
            drag.side = side;
            drag.index = i;
            drag.type = types[i];
        }
    }

    private static void DrawMiddle(Transform panel)
    {
        float x = 600f;
        Ltk.Text(panel, x, 108f, 640f, 70f, "왼쪽과 오른쪽 지점 사이에는 길 하나뿐입니다.\n시작하면 방패·근접·원거리·지원 순서로 진형을 갖춥니다.", 22f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Button(panel, x + 60f, 190f, 520f, 54f, batch > 1 ? "한 번에 5명씩 놓기" : "한 번에 1명씩 놓기", batch > 1 ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                   () => { batch = batch > 1 ? 1 : 5; Changed(); }, 24f);
        Ltk.Button(panel, x + 60f, 254f, 520f, 54f, "왼쪽 편성을 오른쪽에 복사", Ltk.Card, Ltk.Ink, () => { Mirror(); Changed("오른쪽에 복사했습니다"); }, 24f);
        Ltk.Button(panel, x + 60f, 318f, 520f, 54f, "내보낸 파일에서 불러오기", Ltk.Card, Ltk.Ink,
                   () => Changed(Lab.Import() ? "가장 최근 파일의 편성을 불러왔습니다" : "불러올 파일이 없습니다"), 24f);
        Ltk.Text(panel, x, 388f, 640f, 34f, "편성 저장 5칸", 24f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = 0; i < Lab.SLOTS; i++)
        {
            int slot = i;
            float left = x + 60f + i * 106f;
            Ltk.Button(panel, left, 428f, 96f, 50f, $"{i + 1} 저장", Ltk.Card, Ltk.Ink, () => { Lab.Save(slot); Changed($"{slot + 1}번 칸에 저장했습니다"); }, 20f);
            Ltk.Button(panel, left, 486f, 96f, 50f, "열기", Lab.Saved(i) ? Ltk.Gold : Ltk.Shade, Ltk.Ink,
                       () => { if (Lab.Load(slot)) Changed($"{slot + 1}번 칸을 불러왔습니다"); }, 20f);
        }
        Ltk.Text(panel, x, 556f, 640f, 70f, "놓은 칸을 누르면 빼고, 밖으로 끌면 그 종류를 모두 뺍니다.\n" + (TouchInput.Active ? "길게 누르면 5명씩 놓고 뺍니다." : "Shift를 누르거나 길게 누르면 5명씩 놓고 뺍니다."), 20f, Ltk.Purple, TextAlignmentOptions.Center);
    }

    private static readonly string[] Races = { "휴머닉", "데모닉", "엔젤릭" };

    private static void DrawPalette(Transform panel)
    {
        for (int i = 0; i < 3; i++)
        {
            int race = i;
            Ltk.Button(panel, 40f + i * 230f, 708f, 216f, 48f, Races[i], tab == i ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { tab = race; Changed(); }, 24f);
        }
        var units = SpawnManager.I.UnitsOf((UnitRace)tab).FindAll(u => u != null && !UnitKinds.IsWorker(u.type) && !UnitKinds.IsFixed(u.type) && !UnitKinds.IsDrone(u.type));
        float step = Mathf.Min(TILE, (WIDTH - 80f) / Mathf.Max(1, units.Count));
        for (int i = 0; i < units.Count; i++)
        {
            var data = units[i];
            var tile = Ltk.Box(panel, 40f + i * step, 766f, step - 6f, 160f, picked == (int)data.type ? Ltk.Gold : Ltk.Card);
            tile.raycastTarget = true;
            Picture(tile.transform, 4f, 4f, step - 14f, 90f, data.type);
            Ltk.Text(tile.transform, 4f, 94f, step - 14f, 30f, data.unitName, 20f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(tile.transform, 4f, 126f, step - 14f, 28f, $"{data.ironCost} · {data.oilCost}", 20f, Ltk.Purple, TextAlignmentOptions.Center);
            var drag = tile.gameObject.AddComponent<LabDrag>();
            drag.side = -1;
            drag.type = data.type;
        }
    }

    private static void DrawResearch(Transform panel)
    {
        int side = research;
        var army = Lab.Armies[side];
        Ltk.Text(panel, 20f, 70f, WIDTH - 40f, 36f, $"{Sides.Color(side)} 편 연구: 누르면 켜고 끕니다", 28f, side == 0 ? Ltk.Blue : Ltk.Red, TextAlignmentOptions.Center);
        var races = new HashSet<UnitRace>();
        foreach (var p in army.units)
            if (Lab.DataOf(p.type) is { } data) races.Add(data.race);
        var list = new List<UpgradeData>();
        if (UpgradeManager.I != null && UpgradeManager.I.allUpgrades != null)
            list = UpgradeManager.I.allUpgrades.FindAll(u => u != null && (u.isCommonUpgrade || races.Contains(u.raceRequirement)));
        if (races.Count == 0) Ltk.Text(panel, 20f, 130f, WIDTH - 40f, 36f, "유닛을 먼저 놓으면 그 종족의 연구도 나옵니다", 22f, Ltk.Purple, TextAlignmentOptions.Center);
        const int COLUMNS = 6;
        float row = Mathf.Min(70f, 720f / Mathf.Max(1, (list.Count + COLUMNS - 1) / COLUMNS));
        for (int i = 0; i < list.Count; i++)
        {
            string id = list[i].id;
            bool on = army.research.Contains(id);
            Ltk.Button(panel, 40f + i % COLUMNS * 294f, 176f + i / COLUMNS * row, 284f, row - 8f, list[i].upgradeName, on ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { if (!Lab.Armies[side].research.Remove(id)) Lab.Armies[side].research.Add(id); Changed(); }, 22f);
        }
        Ltk.Button(panel, 40f, 940f, 300f, 64f, "모두 켜기", Ltk.Card, Ltk.Ink, () => { foreach (var u in list) Lab.Armies[side].research.Add(u.id); Changed(); }, 26f);
        Ltk.Button(panel, 360f, 940f, 300f, 64f, "모두 끄기", Ltk.Card, Ltk.Ink, () => { Lab.Armies[side].research.Clear(); Changed(); }, 26f);
        Ltk.Button(panel, WIDTH - 440f, 940f, 400f, 64f, "확인", Ltk.Gold, Ltk.Ink, () => { research = -1; Changed(); }, 30f);
    }

    private static void Mirror()
    {
        var from = Lab.Armies[0];
        var to = Lab.Armies[1];
        to.Clear();
        foreach (var p in from.units) to.units.Add(new Lab.Place { type = p.type, x = -p.x, y = p.y });
        foreach (var id in from.research) to.research.Add(id);
    }

    // ───────── 놓기 ─────────
    // 화면의 점이 그 편 칸 안인가
    private static bool Within(int side, Vector2 screen) =>
        fields[side] != null && RectTransformUtility.RectangleContainsScreenPoint(fields[side], screen, null);

    private static void Put(int side, UnitType type, int count)
    {
        var units = Lab.Armies[side].units;
        int added = 0;
        for (int i = 0; i < count && units.Count < Lab.LIMIT; i++, added++) units.Add(new Lab.Place { type = type });
        Changed(added < count ? $"한 편은 {Lab.LIMIT}명까지입니다" : "");
    }

    private static int Take(int side, UnitType type, int count)
    {
        var units = Lab.Armies[side].units;
        int taken = 0;
        for (int i = units.Count - 1; i >= 0 && taken < count; i--)
            if (units[i].type == type) { units.RemoveAt(i); taken++; }
        Changed();
        return taken;
    }

    private static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    private static int Count(bool held) => held || Shift ? 5 : batch;

    public static void Tap(LabDrag source, Vector2 screen, bool held)
    {
        if (source.side < 0) // 목록: 고른다
        {
            picked = (int)source.type;
            Changed("놓을 편의 칸을 누르세요");
        }
        else if (source.index >= 0) Take(source.side, source.type, held || Shift ? 5 : 1);
        else if (picked >= 0) Put(source.side, (UnitType)picked, Count(held));
    }

    private static RectTransform ghost;

    public static void Lift(LabDrag source)
    {
        if (source.side >= 0 && source.index < 0) return;
        ghost = Ltk.Box(page, 0f, 0f, 90f, 90f, Ltk.Gold).rectTransform;
        ghost.GetComponent<Image>().raycastTarget = false;
        Picture(ghost, 3f, 3f, 84f, source.type);
    }

    public static void Carry(Vector2 screen)
    {
        if (ghost == null || page == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(page, screen, null, out var local)) return;
        ghost.anchoredPosition = new Vector2(local.x - 45f, local.y + 45f);
    }

    public static void Drop(LabDrag source, Vector2 screen, bool held)
    {
        if (ghost != null) Object.Destroy(ghost.gameObject);
        ghost = null;
        if (source.side >= 0 && source.index < 0) return;
        for (int side = 0; side < 2; side++)
        {
            if (!Within(side, screen)) continue;
            if (source.side < 0) Put(side, source.type, Count(held));
            else if (side != source.side) // 그 종류를 통째로 옮긴다
                Put(side, source.type, Take(source.side, source.type, Lab.LIMIT - Lab.Armies[side].units.Count));
            return;
        }
        if (source.side >= 0) Take(source.side, source.type, Lab.LIMIT);
    }
}

public class LabDrag : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float LONG = 0.45f;
    public int side = -1, index = -1; // side -1: 아래 목록, index -1: 원 바닥
    public UnitType type;
    private float pressed;
    private bool dragged;

    private bool Held => Time.unscaledTime - pressed >= LONG;

    public void OnPointerDown(PointerEventData data) { pressed = Time.unscaledTime; dragged = false; }
    public void OnPointerClick(PointerEventData data) { if (!dragged) LabUI.Tap(this, data.position, Held); }
    public void OnBeginDrag(PointerEventData data) { dragged = true; LabUI.Lift(this); }
    public void OnDrag(PointerEventData data) => LabUI.Carry(data.position);
    public void OnEndDrag(PointerEventData data) => LabUI.Drop(this, data.position, false);
}

// 실험실 대전 중의 화면(IMGUI, GameHUD가 부른다).
public static class LabHud
{
    private static float leaveAt = -9f;

    public static void Battle(float width)
    {
        var left = new int[2];
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isDecoy && !UnitKinds.IsDrone(u.unitType)) left[u.CompareTag("Enemy") ? 1 : 0]++;
        float seconds = SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
        var status = new Rect(10f, 10f, 420f, 46f);
        HudBlock.Add(status);
        GUI.Box(status, $"{(int)seconds / 60:00}:{(int)seconds % 60:00}   {Sides.Color(0)} {left[0]}명 : {Sides.Color(1)} {left[1]}명");

        float x = width - 10f;
        bool Press(float wide, string label)
        {
            x -= wide;
            bool hit = HudBlock.Button(new Rect(x, 10f, wide, 46f), label);
            x -= 6f;
            return hit;
        }
        bool armed = Time.unscaledTime - leaveAt < 3f;
        if (Press(180f, armed ? "한 번 더: 편성" : "그만두기"))
        {
            if (armed) { leaveAt = -9f; Lab.Compose(); }
            else leaveAt = Time.unscaledTime;
        }
        for (int i = 3; i >= 0; i--)
            if (Press(62f, Mathf.Approximately(Time.timeScale, 1 << i) ? $"[x{1 << i}]" : $"x{1 << i}")) LabRunner.SetSpeed(i);
        if (Press(130f, LabRunner.AutoSpeed ? "[자동 배속]" : "자동 배속")) LabRunner.AutoSpeed = !LabRunner.AutoSpeed;
        if (Press(90f, Time.timeScale == 0f ? "재개" : "정지")) TimeManager.I.TogglePause();
        if (Press(150f, LabRunner.AutoCamera ? "[자동 카메라]" : "자동 카메라")) LabRunner.AutoCamera = !LabRunner.AutoCamera;
    }
}

// 실험실 결과 창: 위에는 남은 병력 값의 흐름, 아래에는 유닛별 막대. 두 편을 좌우에 같은 눈금으로 둔다.
public static class LabResult
{
    private const float WIDTH = 1600f, COLUMN = 760f, LINE = 46f;
    private static readonly string[] Metrics = { "준 피해", "처치", "생존" };
    private static Canvas canvas;
    private static RectTransform panel;
    private static Lab.Result shown;
    private static string saved;
    private static int metric;
    private static bool dirty, replayable;

    public static void Tick(Transform owner)
    {
        var game = GameManager.I;
        if (!Lab.Active || game == null || !game.isGameStarted || !game.IsGameOver || Ltk.Font == null)
        {
            if (canvas != null) Object.Destroy(canvas.gameObject);
            canvas = null;
            return;
        }
        bool ready = Replay.Available && Replay.LabTape; // 기록은 끝난 다음 프레임에 담긴다
        if (canvas == null)
        {
            canvas = Ltk.Canvas(owner, "LtkLabResult", 400);
            var veil = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.45f), false);
            veil.raycastTarget = true;
            var all = veil.rectTransform;
            all.anchorMin = Vector2.zero;
            all.anchorMax = Vector2.one;
            all.offsetMin = all.offsetMax = Vector2.zero;
            panel = null;
            dirty = true;
        }
        if (shown != Lab.Last) { shown = Lab.Last; saved = null; dirty = true; }
        if (ready != replayable) { replayable = ready; dirty = true; }
        if (!dirty) return;
        dirty = false;
        Draw();
    }

    private static Color SideColor(int side) => side == 0 ? Ltk.Blue : Ltk.Red;
    private static string Clock(float s) => $"{(int)s / 60:00}:{(int)s % 60:00}";

    private static void Draw()
    {
        if (panel != null) Object.Destroy(panel.gameObject);
        var r = shown;
        int lines = r == null ? 0 : Mathf.Max(r.rows[0].Count, r.rows[1].Count);
        float bars = r == null ? 0f : Mathf.Clamp(lines * LINE, LINE, 368f);
        float height = r == null ? 220f : 500f + bars + 124f;

        var back = Ltk.Box(canvas.transform, 0f, 0f, WIDTH, height, Ltk.Paper);
        panel = back.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;

        string words = r == null ? "다시 보기가 끝났습니다" : r.winner < 0 ? "무승부" : Sides.Color(r.winner) + " 승리";
        Ltk.Text(panel, 20f, 14f, WIDTH - 40f, 48f, words, 36f, r == null || r.winner < 0 ? Ltk.Ink : SideColor(r.winner), TextAlignmentOptions.Center);

        if (r != null)
        {
            Ltk.Text(panel, 20f, 64f, WIDTH - 40f, 32f, "걸린 시간 " + Clock(r.seconds), 24f, Ltk.Ink, TextAlignmentOptions.Center);
            for (int side = 0; side < 2; side++)
                Ltk.Text(panel, 40f + side * (COLUMN), 100f, COLUMN, 32f, $"{Sides.Color(side)}  남은 {r.left[side]}명  ·  철 {r.iron[side]}  ·  기름 {r.oil[side]}",
                         24f, SideColor(side), TextAlignmentOptions.Center);
            Flow(r, 40f, 142f, WIDTH - 80f, 280f);
            for (int i = 0; i < Metrics.Length; i++)
            {
                int which = i;
                Ltk.Button(panel, WIDTH * 0.5f - 330f + i * 220f, 434f, 208f, 50f, Metrics[i], metric == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                           () => { metric = which; dirty = true; }, 24f);
            }
            Bars(r, 40f, 496f, bars, lines);
        }

        if (saved != null) Ltk.Text(panel, 20f, height - 118f, WIDTH - 40f, 30f, saved, 20f, Ltk.Purple, TextAlignmentOptions.Center);
        float top = height - 82f, step = 306f, left = (WIDTH - step * 5f + 16f) * 0.5f;
        Ltk.Button(panel, left, top, 290f, 62f, "다시 하기" + Hotkeys.Key("R"), Ltk.Gold, Ltk.Ink, () => Lab.Fight(), 26f);
        Ltk.Button(panel, left + step, top, 290f, 62f, "편성 고치기", Ltk.Card, Ltk.Ink, () => Lab.Compose(), 26f);
        Ltk.Button(panel, left + step * 2f, top, 290f, 62f, "다시 보기", replayable ? Ltk.Card : Ltk.Shade, Ltk.Ink, () => { if (replayable) Replay.Play(); }, 26f);
        Ltk.Button(panel, left + step * 3f, top, 290f, 62f, "파일 내보내기", r != null ? Ltk.Card : Ltk.Shade, Ltk.Ink, () => Export(), 26f);
        Ltk.Button(panel, left + step * 4f, top, 290f, 62f, "로비로" + Hotkeys.Key("L"), Ltk.Card, Ltk.Ink, () => GameHUD.BackToLobby(), 26f);
    }

    private static void Export()
    {
        if (shown == null) return;
        string path = Lab.Export();
        saved = path != null ? "저장했습니다: lab 폴더의 " + System.IO.Path.GetFileName(path) : "저장하지 못했습니다";
        if (path != null && !Application.isMobilePlatform) Application.OpenURL(new System.Uri(Lab.Folder).AbsoluteUri);
        dirty = true;
    }

    private static void Segment(Vector2 a, Vector2 b, Color color)
    {
        var line = Ltk.Box(panel, a.x, a.y, Vector2.Distance(a, b) + 2f, 5f, color, false);
        line.raycastTarget = false;
        var rect = line.rectTransform;
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(a.x, -a.y);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(a.y - b.y, b.x - a.x) * Mathf.Rad2Deg);
    }

    // 시간에 따른 양 편의 남은 병력 값
    private static void Flow(Lab.Result r, float x, float y, float width, float height)
    {
        Ltk.Box(panel, x, y, width, height, Ltk.Card);
        Ltk.Text(panel, x + 16f, y + 6f, 500f, 30f, "남은 병력 값(철+기름)", 20f, Ltk.Ink);
        float left = x + 90f, right = x + width - 40f, top = y + 48f, bottom = y + height - 40f;
        float most = 1f, last = 1f;
        foreach (var p in r.power) { most = Mathf.Max(most, p.y, p.z); last = Mathf.Max(last, p.x); }
        for (int i = 0; i <= 4; i++)
        {
            float at = Mathf.Lerp(bottom, top, i / 4f);
            var grid = Ltk.Box(panel, left, at, right - left, 1f, new Color(0f, 0f, 0f, 0.15f), false);
            grid.raycastTarget = false;
            Ltk.Text(panel, x + 4f, at - 14f, 78f, 28f, Mathf.RoundToInt(most * i / 4f).ToString(), 20f, Ltk.Ink, TextAlignmentOptions.Right);
            Ltk.Text(panel, Mathf.Lerp(left, right, i / 4f) - 50f, bottom + 6f, 100f, 28f, Clock(last * i / 4f), 20f, Ltk.Ink, TextAlignmentOptions.Center);
        }
        int count = r.power.Count, stride = Mathf.Max(1, count / 100);
        for (int side = 0; side < 2; side++)
        {
            Vector2 Point(Vector3 p) => new Vector2(Mathf.Lerp(left, right, p.x / last), Mathf.Lerp(bottom, top, (side == 0 ? p.y : p.z) / most));
            for (int i = 0; i + 1 < count; i += stride) Segment(Point(r.power[i]), Point(r.power[Mathf.Min(i + stride, count - 1)]), SideColor(side));
        }
    }

    private static float Value(Lab.Row row) => metric == 0 ? row.damage : metric == 1 ? row.kills : row.left;

    private static void Bars(Lab.Result r, float x, float y, float height, int lines)
    {
        // 유닛 종류가 많으면 아래로 끌어서 본다.
        var view = Ltk.Box(panel, x, y, WIDTH - 80f, height, new Color(0f, 0f, 0f, 0f), false);
        view.raycastTarget = true;
        view.gameObject.AddComponent<RectMask2D>();
        var content = Ltk.Area(view.transform, 0f, 0f, WIDTH - 80f, Mathf.Max(height, lines * LINE));
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        float most = 1f;
        for (int side = 0; side < 2; side++)
            foreach (var row in r.rows[side]) most = Mathf.Max(most, metric == 2 ? row.placed : Value(row));
        for (int side = 0; side < 2; side++)
        {
            var rows = new List<Lab.Row>(r.rows[side]);
            rows.Sort((a, b) => Value(b).CompareTo(Value(a)));
            float left = side * COLUMN;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                float at = i * LINE;
                var face = LabUI.Face(row.type);
                if (face != null)
                {
                    var icon = Ltk.Box(content, left + 4f, at + 2f, 42f, 42f, Color.white, false);
                    icon.sprite = face;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                Ltk.Text(content, left + 54f, at + 8f, 140f, 30f, Lab.DataOf(row.type)?.unitName ?? row.type.ToString(), 20f, Ltk.Ink);
                const float FULL = 420f;
                Ltk.Box(content, left + 200f, at + 11f, metric == 2 ? Mathf.Max(6f, FULL * row.placed / most) : FULL, 24f, Ltk.Shade, false);
                if (Value(row) > 0f) Ltk.Box(content, left + 200f, at + 11f, Mathf.Max(6f, FULL * Value(row) / most), 24f, SideColor(side), false);
                string number = metric == 2 ? $"{row.left} / {row.placed}" : Mathf.RoundToInt(Value(row)).ToString();
                Ltk.Text(content, left + 630f, at + 8f, 110f, 30f, number, 20f, Ltk.Ink);
            }
        }
    }
}
