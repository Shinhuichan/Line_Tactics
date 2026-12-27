using UnityEngine;

// 왼쪽 위의 작은 지도. 화면과 같은 방향(내 편 왼쪽, 위쪽 갈래 위)으로 그리고, 누르거나 끌면 그곳을 본다.
// 기본은 확대해서 전장이 다 안 보일 때만 나온다. K로 바꾼다.
public static class MiniMap
{
    public const int ZOOMED = 0, ALWAYS = 1, HIDDEN = 2;
    private const string KEY = "lt.minimap";
    // 가로축은 월드 y(길 방향), 세로축은 월드 x(갈래 방향)
    private const float HALF_Y = 46f, HALF_X = 21f;
    // HUD 좌표. 직접 플레이: 왼쪽 위 자원 창(10~110) 바로 아래.
    // 관전: 아래 조작 창이 없으므로 왼쪽 맨 아래. 왼쪽 정보판(130~630)과 유닛 정보창(바닥에서 290~450) 모두와 떨어진다.
    public static Rect Area => new Rect(24f, Spectator.Active ? ScreenFit.Safe.height / ScreenFit.HudScale - 124f : 120f, 320f, 100f);

    private static ConstructionSpot[] spots;
    private static float spotsAt = -10f;
    private static bool shown;
    private static int shownFrame = -10;

    public static int Mode
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(KEY, ZOOMED), 0, 2);
        set => PlayerPrefs.SetInt(KEY, value);
    }

    public static string ModeName(int mode) => mode == ALWAYS ? "항상" : mode == HIDDEN ? "끔" : "확대할 때";

    public static bool Visible
    {
        get
        {
            var view = Camera.main;
            if (view == null || Mode == HIDDEN) return false;
            return Mode == ALWAYS || view.orthographicSize < HorizontalView.SIZE - 0.1f || view.orthographicSize * view.aspect < HALF_Y - 1f;
        }
    }

    // 지금 지도가 그려져 있고 그 화면 좌표(Input.mousePosition)가 지도 위인가. 뒤의 전장이 눌리지 않게 한다.
    public static bool Blocks(Vector3 mouse)
    {
        if (!shown || Time.frameCount - shownFrame > 2) return false;
        return Area.Contains(ScreenFit.ToHud(mouse));
    }

    private static Vector2 Place(float worldX, float worldY) => new Vector2(
        Area.x + 4f + Mathf.InverseLerp(-HALF_Y, HALF_Y, worldY) * (Area.width - 8f),
        Area.y + 4f + Mathf.InverseLerp(-HALF_X, HALF_X, worldX) * (Area.height - 8f));

    // 지금 화면에 보이는 범위를 흰 테두리로 그린다.
    private static void DrawViewFrame()
    {
        var view = Camera.main;
        if (view == null || !view.orthographic) return;
        Vector3 a = view.ViewportToWorldPoint(new Vector3(0f, 0f, 0f)), b = view.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
        Vector2 p = Place(a.x, a.y), q = Place(b.x, b.y);
        var rect = Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y));
        Frame(rect, 1.5f, new Color(1f, 1f, 1f, 0.65f));
    }

    private static void Box(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }

    private static void Mark(Vector3 at, float size, Color color)
    {
        var p = Place(at.x, at.y);
        Box(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), color);
    }

    private static void Frame(Rect r, float thick, Color color)
    {
        Box(new Rect(r.x, r.y, r.width, thick), color);
        Box(new Rect(r.x, r.yMax - thick, r.width, thick), color);
        Box(new Rect(r.x, r.y, thick, r.height), color);
        Box(new Rect(r.xMax - thick, r.y, thick, r.height), color);
    }

    // 작은 네모를 이어 찍어 비스듬한 선도 긋는다.
    private static void Line(Vector2 from, Vector2 to, Color color)
    {
        int count = Mathf.CeilToInt(Vector2.Distance(from, to) / 2f);
        for (int i = 0; i <= count; i++)
        {
            var p = Vector2.Lerp(from, to, count == 0 ? 0f : (float)i / count);
            Box(new Rect(p.x - 1.5f, p.y - 1.5f, 3f, 3f), color);
        }
    }

    // pings: 최근 알림 자리 (월드 x, y). jump: (y, x)를 보는 함수.
    public static void Draw(System.Collections.Generic.List<Vector2> pings, System.Action<float, float> jump)
    {
        shown = Visible;
        if (!shown) return;
        shownFrame = Time.frameCount;

        var input = Event.current;
        if ((input.type == EventType.MouseDown || input.type == EventType.MouseDrag) && input.button == 0 && Area.Contains(input.mousePosition))
        {
            float y = Mathf.Lerp(-HALF_Y, HALF_Y, (input.mousePosition.x - Area.x - 4f) / (Area.width - 8f));
            float x = Mathf.Lerp(-HALF_X, HALF_X, (input.mousePosition.y - Area.y - 4f) / (Area.height - 8f));
            jump(y, x);
            input.Use();
        }
        if (input.type != EventType.Repaint) return;

        Color old = GUI.color;
        Box(Area, new Color(0.08f, 0.1f, 0.09f, 0.88f));
        Frame(Area, 2f, new Color(0.95f, 0.9f, 0.75f, 0.9f));

        // 두 갈래 길
        var road = new Color(0.85f, 0.72f, 0.5f, 0.75f);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * LaneMap.LANE_X;
            if (LaneMap.Team)
            {
                Line(Place(x, -LaneMap.END), Place(x, LaneMap.END), road);
                Line(Place(0f, side * LaneMap.END), Place(-LaneMap.LANE_X, side * LaneMap.END), road);
                Line(Place(0f, side * LaneMap.END), Place(LaneMap.LANE_X, side * LaneMap.END), road);
                continue;
            }
            Line(Place(0f, -LaneMap.END), Place(x, -LaneMap.BEND), road);
            Line(Place(x, -LaneMap.BEND), Place(x, LaneMap.BEND), road);
            Line(Place(x, LaneMap.BEND), Place(0f, LaneMap.END), road);
        }

        if (Protect.Active)
            for (int i = 0; i < ProtectMap.NewRoads.GetLength(0); i++)
            {
                Vector2 from = ProtectMap.Nodes[ProtectMap.NewRoads[i, 0]], to = ProtectMap.Nodes[ProtectMap.NewRoads[i, 1]];
                Line(Place(from.x, from.y), Place(to.x, to.y), road);
            }

        // 거점을 지을 수 있는 자리
        if (spots == null || Time.unscaledTime - spotsAt > 2f)
        {
            spots = Object.FindObjectsByType<ConstructionSpot>(FindObjectsSortMode.None);
            spotsAt = Time.unscaledTime;
        }
        foreach (var spot in spots)
            if (spot != null) Mark(spot.transform.position, 7f, new Color(0.6f, 0.62f, 0.55f, 0.7f));

        var blue = new Color(0.35f, 0.65f, 1f);
        var red = TeamColors.Enemy(new Color(1f, 0.38f, 0.33f));
        // 연결 길: 열리기 전에는 흐리게
        var top = Place(-LaneMap.LANE_X, 0f);
        var bottom = Place(LaneMap.LANE_X, 0f);
        bool linked = Spectator.Active || RoadPath.CrossOpen("Player");
        Box(new Rect(top.x - 1.5f, top.y, 3f, bottom.y - top.y), new Color(0.85f, 0.72f, 0.5f, linked ? 0.9f : 0.35f));
        // 감시탑: 속이 빈 네모. 보이지 않는 곳의 주인은 표시하지 않는다.
        for (int i = 0; i < Watchtower.COUNT; i++)
        {
            var at = Watchtower.At(i);
            var p = Place(at.x, at.y);
            bool known = !FogView.Active || FogOfWar.Sees("Player", at);
            Color color = !known || Watchtower.Owner[i] == Watchtower.NONE ? new Color(0.92f, 0.9f, 0.8f) : Watchtower.Owner[i] == 0 ? blue : red;
            Frame(new Rect(p.x - 5f, p.y - 5f, 10f, 10f), 2f, color);
            if (ProductionRally.AtTower) Box(new Rect(p.x - 2f, p.y - 2f, 4f, 4f), Color.white);
        }
        bool blink = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f;
        var threatened = Spectator.Active ? null : BotHelpers.FindThreatenedBase("Player");

        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            bool mine = b.CompareTag("Player");
            if (!mine && FogView.Active && !FogOfWar.Knows(0, b)) continue;
            float size = b.isOutpost ? 10f : 14f;
            Color color = mine ? blue : red;
            var p = Place(b.transform.position.x, b.transform.position.y);
            var rect = new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size);
            // 짓는 중인 건물은 속이 빈 네모
            if (b.isConstructed) Box(rect, color);
            else Frame(rect, 2f, color);
            if (LaneHold.IsHeld(b) && mine) Frame(new Rect(rect.x - 3f, rect.y - 3f, size + 6f, size + 6f), 2f, Color.white);
            if (ProductionRally.Target == b) Box(new Rect(p.x - 2f, p.y - 2f, 4f, 4f), Color.white);
            if (threatened == b && blink) Frame(new Rect(rect.x - 3f, rect.y - 3f, size + 6f, size + 6f), 3f, Color.yellow);
        }

        foreach (var unit in UnitController.activeUnits)
        {
            if (unit == null || unit.isDead) continue;
            bool mine = unit.CompareTag("Player");
            if (!mine && FogView.Active && !FogOfWar.Sees("Player", unit.transform.position)) continue;
            Color color = mine ? new Color(0.65f, 0.85f, 1f) : TeamColors.Enemy(new Color(1f, 0.6f, 0.5f));
            if (unit.roadWork != null) Mark(unit.transform.position, 6f, mine ? blue : red);
            else if (!mine && TeamColors.ColorBlind) // 적은 속이 빈 점
            {
                var p = Place(unit.transform.position.x, unit.transform.position.y);
                Frame(new Rect(p.x - 3f, p.y - 3f, 6f, 6f), 1.5f, color);
            }
            else Mark(unit.transform.position, UnitKinds.IsWorker(unit.unitType) ? 3f : 4.5f, color);
        }

        // 군주와 다음 행차지
        var protect = Protect.Active ? Protect.I : null;
        if (protect != null && protect.Monarch != null)
        {
            Mark(protect.Monarch.transform.position, 11f, new Color(1f, 0.82f, 0.2f));
            if (protect.NextShown)
            {
                Vector2 next = ProtectMap.Nodes[protect.NextDestination];
                var p = Place(next.x, next.y);
                Frame(new Rect(p.x - 9f, p.y - 9f, 18f, 18f), 2f, new Color(1f, 0.82f, 0.2f));
            }
        }

        DrawViewFrame();

        // 분대 번호: 분대가 모여 있는 가운데에 적는다.
        var number = GuiStyles.From(GUI.skin.label, (s, _) => { s.fontSize = 20; s.fontStyle = FontStyle.Bold; s.alignment = TextAnchor.MiddleCenter; });
        for (int s = 0; s < ArmySquads.COUNT && !Spectator.Active; s++)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var u in UnitController.activeUnits)
                if (ArmySquads.IsArmy(u) && u.squadSlot == s) { sum += u.transform.position; n++; }
            if (n == 0) continue;
            var p = Place(sum.x / n, sum.y / n);
            var at = new Rect(p.x - 12f, p.y - 15f, 24f, 28f);
            GUI.color = Color.white;
            number.normal.textColor = Color.black;
            GUI.Label(new Rect(at.x + 1.5f, at.y + 1.5f, at.width, at.height), $"{s + 1}", number);
            number.normal.textColor = Color.white;
            GUI.Label(at, $"{s + 1}", number);
        }

        // 최근 알림 자리
        if (blink)
            foreach (var ping in pings)
            {
                var p = Place(ping.x, ping.y);
                Frame(new Rect(p.x - 9f, p.y - 9f, 18f, 18f), 2f, Color.white);
            }

        // 멀티 핑: 종류 색의 겹네모
        foreach (var ping in Pings.Live)
        {
            var p = Place(ping.at.x, ping.at.y);
            float grow = blink ? 12f : 9f;
            Frame(new Rect(p.x - grow, p.y - grow, grow * 2f, grow * 2f), 3f, PingUI.Tint(ping.kind));
            Box(new Rect(p.x - 3f, p.y - 3f, 6f, 6f), PingUI.Tint(ping.kind));
        }

        // 지금 보고 있는 범위
        var view = Camera.main;
        Vector3 eye = view.transform.position;
        float tall = view.orthographicSize, wide = tall * view.aspect;
        var a = Place(eye.x - tall, eye.y - wide);
        var c = Place(eye.x + tall, eye.y + wide);
        Frame(Rect.MinMaxRect(a.x, a.y, c.x, c.y), 1.5f, new Color(1f, 1f, 1f, 0.8f));
        GUI.color = old;
    }
}
