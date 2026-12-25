using System.Collections.Generic;
using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 유닛 실험실 편성 화면: 아래 목록의 유닛을 양쪽 지점 원에 끌어다 놓는다. 놓은 자리가 시작 위치다.
public static class LabUI
{
    private const float WIDTH = 1840f, CIRCLE = 520f, ICON = 62f, TILE = 150f;

    public static int Stamp { get; private set; } // 바뀌면 로비가 다시 그린다

    private static int tab, picked = -1, research = -1, batch = 1;
    private static bool loaded;
    private static string note = "";
    private static readonly RectTransform[] fields = new RectTransform[2];
    private static RectTransform page;

    private static void Changed(string say = "") { note = say; Stamp++; }

    private static readonly Dictionary<UnitType, Sprite> faces = new Dictionary<UnitType, Sprite>();

    // 그림에는 둘레의 빈 자리가 커서, 몸이 있는 부분만 잘라 칸을 채운다.
    private static Sprite Face(UnitType type)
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
        float half = CIRCLE * 0.5f - ICON * 0.5f;
        for (int i = 0; i < army.units.Count; i++)
        {
            var p = army.units[i];
            var chip = Ltk.Box(field.transform, half + p.x * half, half - p.y * half, ICON, ICON, Ltk.Card);
            chip.raycastTarget = true;
            Picture(chip.transform, 2f, 2f, ICON - 4f, p.type);
            var drag = chip.gameObject.AddComponent<LabDrag>();
            drag.side = side;
            drag.index = i;
        }
        if (army.units.Count == 0)
            Ltk.Text(field.transform, 40f, CIRCLE * 0.5f - 40f, CIRCLE - 80f, 80f, "여기에 유닛을 끌어다 놓으세요", 24f, Ltk.Ink, TextAlignmentOptions.Center);

        int count = army.research.Count;
        Ltk.Button(panel, x, 640f, 250f, 50f, count > 0 ? $"연구 {count}개 켬" : "연구 (꺼짐)", count > 0 ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                   () => { research = side; Changed(); }, 24f);
        Ltk.Button(panel, x + 270f, 640f, 250f, 50f, "비우기", Ltk.Card, Ltk.Ink, () => { Lab.Armies[side].units.Clear(); Changed(); }, 24f);
    }

    private static void DrawMiddle(Transform panel)
    {
        float x = 600f;
        Ltk.Text(panel, x, 108f, 640f, 70f, "왼쪽과 오른쪽 지점 사이에는 길 하나뿐입니다.\n놓은 자리에서 그대로 시작합니다.", 22f, Ltk.Ink, TextAlignmentOptions.Center);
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
        Ltk.Text(panel, x, 556f, 640f, 70f, "놓은 유닛을 누르거나 원 밖으로 끌면 뺍니다.\nShift를 누르거나 길게 누르면 5명을 놓습니다.", 20f, Ltk.Purple, TextAlignmentOptions.Center);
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
    // 화면의 점이 그 편 원 안이면 -1~1 자리를 돌려준다.
    private static bool Within(int side, Vector2 screen, out Vector2 at)
    {
        at = Vector2.zero;
        var field = fields[side];
        if (field == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(field, screen, null, out var local)) return false;
        float half = CIRCLE * 0.5f - ICON * 0.5f;
        at = new Vector2((local.x - CIRCLE * 0.5f) / half, (local.y + CIRCLE * 0.5f) / half);
        if (at.magnitude > 1.15f) return false;
        at = Vector2.ClampMagnitude(at, 1f);
        return true;
    }

    private static void Put(int side, UnitType type, Vector2 at, int count)
    {
        var units = Lab.Armies[side].units;
        int added = 0;
        for (int i = 0; i < count && units.Count < Lab.LIMIT; i++, added++)
        {
            var spot = i == 0 ? at : Vector2.ClampMagnitude(at + new Vector2(Mathf.Cos(i * 1.57f), Mathf.Sin(i * 1.57f)) * 0.14f, 1f);
            units.Add(new Lab.Place { type = type, x = spot.x, y = spot.y });
        }
        Changed(added < count ? $"한 편은 {Lab.LIMIT}명까지입니다" : "");
    }

    private static int Count(bool held) => held || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 5 : batch;

    public static void Tap(LabDrag source, Vector2 screen, bool held)
    {
        if (source.side < 0) // 목록: 고른다
        {
            picked = (int)source.type;
            Changed("원 안을 누르면 놓입니다");
        }
        else if (source.index >= 0) Remove(source.side, source.index);
        else if (picked >= 0 && Within(source.side, screen, out var at)) Put(source.side, (UnitType)picked, at, Count(held));
    }

    private static void Remove(int side, int index)
    {
        var units = Lab.Armies[side].units;
        if (index < 0 || index >= units.Count) return;
        units.RemoveAt(index);
        Changed();
    }

    private static RectTransform ghost;

    public static void Lift(LabDrag source)
    {
        if (source.side >= 0 && source.index < 0) return;
        var type = source.side < 0 ? source.type : Lab.Armies[source.side].units[source.index].type;
        ghost = Ltk.Box(page, 0f, 0f, 90f, 90f, Ltk.Gold).rectTransform;
        ghost.GetComponent<Image>().raycastTarget = false;
        Picture(ghost, 3f, 3f, 84f, type);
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
        var type = source.side < 0 ? source.type : Lab.Armies[source.side].units[source.index].type;
        for (int side = 0; side < 2; side++)
        {
            if (!Within(side, screen, out var at)) continue;
            if (source.side >= 0) // 놓은 유닛을 옮긴다
            {
                if (side != source.side && Lab.Armies[side].units.Count >= Lab.LIMIT) return;
                Lab.Armies[source.side].units.RemoveAt(source.index);
                Put(side, type, at, 1);
            }
            else Put(side, type, at, Count(held));
            return;
        }
        if (source.side >= 0) Remove(source.side, source.index);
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

// 실험실 대전 중의 화면과 결과 창(IMGUI, GameHUD가 부른다).
public static class LabHud
{
    private static float leaveAt = -9f;
    private static Vector2 scroll;
    private static string saved;
    private static Lab.Result shown;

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

    private static string Name(UnitType type) => Lab.DataOf(type)?.unitName ?? type.ToString();

    public static void Result(float width)
    {
        var r = Lab.Last;
        if (r != shown) { shown = r; saved = null; scroll = Vector2.zero; }
        var box = new Rect((width - 1000f) * 0.5f, 100f, 1000f, 860f);
        HudBlock.Add(box);
        GUI.Box(box, "");
        GUI.Box(box, "");
        var title = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
        var head = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        var cell = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };

        string words = r == null ? "다시 보기가 끝났습니다" : r.winner < 0 ? "무승부" : Sides.Color(r.winner) + " 승리";
        GUI.Label(new Rect(box.x, box.y + 14f, box.width, 48f), words, title);
        if (r != null)
        {
            GUI.Label(new Rect(box.x, box.y + 64f, box.width, 32f), $"걸린 시간 {(int)r.seconds / 60:00}:{(int)r.seconds % 60:00}", head);
            var area = new Rect(box.x + 20f, box.y + 104f, box.width - 40f, 560f);
            float tall = 0f;
            for (int side = 0; side < 2; side++) tall += 90f + r.rows[side].Count * 30f;
            scroll = GUI.BeginScrollView(area, scroll, new Rect(0f, 0f, area.width - 30f, tall));
            float y = 0f;
            for (int side = 0; side < 2; side++)
            {
                GUI.Label(new Rect(0f, y, area.width - 30f, 32f), $"{Sides.Color(side)}: 남은 유닛 {r.left[side]}명 (철 {r.iron[side]}, 기름 {r.oil[side]})", head);
                y += 36f;
                Line(y, "유닛", "배치", "생존", "준 피해", "처치", cell);
                y += 30f;
                foreach (var row in r.rows[side])
                {
                    Line(y, Name(row.type), row.placed.ToString(), row.left.ToString(), Mathf.RoundToInt(row.damage).ToString(), row.kills.ToString(), cell);
                    y += 30f;
                }
                y += 24f;
            }
            GUI.EndScrollView();
        }
        if (saved != null) GUI.Label(new Rect(box.x + 10f, box.y + 670f, box.width - 20f, 30f), saved, cell);

        float top = box.y + 708f;
        if (HudBlock.Button(new Rect(box.x + 40f, top, 300f, 60f), "다시 하기" + Hotkeys.Key("R"))) Lab.Fight();
        if (HudBlock.Button(new Rect(box.x + 350f, top, 300f, 60f), "편성 고치기")) Lab.Compose();
        GUI.enabled = Replay.Available && Replay.LabTape;
        if (HudBlock.Button(new Rect(box.x + 660f, top, 300f, 60f), "다시 보기")) Replay.Play();
        GUI.enabled = r != null;
        if (HudBlock.Button(new Rect(box.x + 195f, top + 72f, 300f, 60f), "파일 내보내기"))
        {
            string path = Lab.Export();
            saved = path != null ? "저장했습니다: lab 폴더의 " + System.IO.Path.GetFileName(path) : "저장하지 못했습니다";
            if (path != null && !Application.isMobilePlatform) Application.OpenURL(new System.Uri(Lab.Folder).AbsoluteUri);
        }
        GUI.enabled = true;
        if (HudBlock.Button(new Rect(box.x + 505f, top + 72f, 300f, 60f), "로비로" + Hotkeys.Key("L"))) GameHUD.BackToLobby();
    }

    private static void Line(float y, string name, string placed, string left, string damage, string kills, GUIStyle style)
    {
        GUI.Label(new Rect(20f, y, 320f, 30f), name, style);
        GUI.Label(new Rect(360f, y, 120f, 30f), placed, style);
        GUI.Label(new Rect(490f, y, 120f, 30f), left, style);
        GUI.Label(new Rect(620f, y, 150f, 30f), damage, style);
        GUI.Label(new Rect(780f, y, 120f, 30f), kills, style);
    }
}
