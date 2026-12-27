using UnityEngine;

// 핑의 화면: 고르는 창, 전장 위의 표시. 작은 지도의 점은 MiniMap이 그린다.
// 그림은 LTArt/Pings에서 읽고, 없으면 색 네모와 기호로 대신한다.
public static class PingUI
{
    private static readonly Color[] colors =
    {
        new Color(1f, 0.42f, 0.32f), new Color(0.45f, 0.85f, 0.45f), new Color(1f, 0.82f, 0.3f), new Color(1f, 0.55f, 0.8f)
    };
    private static readonly string[] signs = { "!", "▶", "?", "♡" };
    private static readonly Texture2D[] art = new Texture2D[4];
    private static bool loaded;

    public static Color Tint(Pings.Kind kind) => colors[(int)kind];

    private static Texture2D Art(int kind)
    {
        if (!loaded)
        {
            loaded = true;
            for (int i = 0; i < art.Length; i++) art[i] = Resources.Load<Texture2D>("LTArt/Pings/" + Pings.Art[i]);
        }
        return art[kind];
    }

    private static void Icon(Rect rect, int kind)
    {
        var picture = Art(kind);
        if (picture != null) { GUI.DrawTexture(rect, picture, ScaleMode.ScaleToFit); return; }
        Color old = GUI.color;
        GUI.color = colors[kind];
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
        var sign = GuiStyles.From(GUI.skin.label, (s, size) => { s.alignment = TextAnchor.MiddleCenter; s.fontStyle = FontStyle.Bold; s.fontSize = size; s.normal.textColor = Color.black; },
                                  Mathf.RoundToInt(rect.height * 0.7f));
        GUI.Label(rect, signs[kind], sign);
    }

    private static void Words(Rect rect, string text, Color color)
    {
        var style = GuiStyles.From(GUI.skin.label, (s, _) => { s.alignment = TextAnchor.MiddleCenter; s.fontStyle = FontStyle.Bold; s.fontSize = 22; });
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }

    private static string Who(Pings.Ping ping)
    {
        if (!Versus.Onlooker && ping.seat == Versus.OwnSeat) return "나";
        // 이 화면의 편 번호: 내 편이 0. 관전은 방장의 화면이다.
        int team = Versus.Onlooker ? ping.seat % 2 : ping.seat % 2 == Versus.OwnSeat % 2 ? 0 : 1;
        bool mate = Seats.IsMate(ping.seat);
        // 팀원 자리에 앉은 사람의 화면에서는 우리 편 두 자리가 바뀌어 있다.
        if (!Versus.Onlooker && team == 0 && Seats.IsMate(Versus.OwnSeat)) mate = !mate;
        return Sides.Name(team, mate);
    }

    // 전장 위의 표시. 화면 밖이면 가장자리에 붙여 방향을 알린다.
    public static void DrawMarkers(float width)
    {
        Pings.Tick();
        var view = Camera.main;
        if (view == null) return;
        float height = ScreenFit.Safe.height / ScreenFit.HudScale;
        foreach (var ping in Pings.Live)
        {
            var at = ScreenFit.ToHud(view.WorldToScreenPoint(new Vector3(ping.at.x, ping.at.y, 0f)));
            var p = new Vector2(Mathf.Clamp(at.x, 50f, width - 50f), Mathf.Clamp(at.y, 140f, height - 90f));
            float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) * 8f;
            Icon(new Rect(p.x - 32f, p.y - 64f - bounce, 64f, 64f), (int)ping.kind);
            Words(new Rect(p.x - 110f, p.y + 2f, 220f, 30f), Pings.Words[(int)ping.kind], colors[(int)ping.kind]);
            Words(new Rect(p.x - 140f, p.y + 28f, 280f, 30f), Who(ping), Color.white);
        }
    }

    // 누른 곳 둘레에 네 가지를 띄운다.
    public static void DrawChoices(float width)
    {
        if (!Pings.Usable) { Pings.Cancel(); return; }
        if (Pings.Armed)
        {
            var tip = new Rect((width - 420f) * 0.5f, 120f, 420f, 36f);
            HudBlock.Add(tip);
            GUI.Box(tip, TouchInput.Active ? "핑을 찍을 곳을 누르세요" : "핑을 찍을 곳을 누르세요 (오른쪽 클릭: 취소)");
        }
        if (!Pings.Choosing.HasValue || Camera.main == null) return;
        var spot = Pings.Choosing.Value;
        var at = ScreenFit.ToHud(Camera.main.WorldToScreenPoint(new Vector3(spot.x, spot.y, 0f)));
        float height = ScreenFit.Safe.height / ScreenFit.HudScale;
        const float W = 344f, H = 196f;
        // 위쪽 단추와 작은 지도를 가리지 않는 곳에 둔다.
        float left = Mathf.Clamp(at.x - W * 0.5f, 10f, width - W - 10f);
        float top = Mathf.Clamp(at.y - H * 0.5f, 232f, Mathf.Max(232f, height - H - 10f));
        var area = new Rect(left, top, W, H);
        HudBlock.Add(area);
        GUI.Box(area, "");
        GUI.Box(area, "");
        for (int i = 0; i < 4; i++)
        {
            var cell = new Rect(left + 8f + i % 2 * 166f, top + 8f + i / 2 * 68f, 162f, 62f);
            bool chosen = HudBlock.Button(cell, "");
            Icon(new Rect(cell.x + 6f, cell.y + 9f, 44f, 44f), i);
            Words(new Rect(cell.x + 50f, cell.y + 14f, cell.width - 52f, 34f), Pings.Words[i], Color.white);
            if (chosen) { Pings.Choose((Pings.Kind)i); return; }
        }
        if (HudBlock.Button(new Rect(left + 8f, top + 146f, 196f, 42f), Pings.Muted ? "상대 핑: 끔" : "상대 핑: 보임")) Pings.Muted = !Pings.Muted;
        if (HudBlock.Button(new Rect(left + 212f, top + 146f, 124f, 42f), "취소")) Pings.Cancel();
    }
}
