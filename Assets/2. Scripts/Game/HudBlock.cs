using System.Collections.Generic;
using UnityEngine;

// 코드로 그린 화면 단추(IMGUI)를 누를 때 뒤의 전장까지 눌리지 않게, 그린 자리를 기억해 둔다.
// 전장 클릭은 Update에서 처리하므로 지난 프레임에 그린 자리를 본다.
public static class HudBlock
{
    private static readonly List<Rect> areas = new List<Rect>(); // HUD 좌표
    private static float scale = 1f;
    private static int frame = -10;

    public static void Begin(float hudScale)
    {
        if (Event.current.type != EventType.Repaint) return;
        areas.Clear();
        scale = Mathf.Max(0.01f, hudScale);
        frame = Time.frameCount;
    }

    public static void Add(Rect rect)
    {
        if (Event.current.type == EventType.Repaint) areas.Add(rect);
    }

    public static bool Button(Rect rect, string text) { Add(rect); return GUI.Button(rect, text); }
    public static bool Button(Rect rect, string text, GUIStyle style) { Add(rect); return GUI.Button(rect, text, style); }
    public static bool Button(Rect rect, GUIContent content, GUIStyle style) { Add(rect); return GUI.Button(rect, content, style); }

    // mouse는 Input.mousePosition(아래가 0)
    public static bool Over(Vector3 mouse)
    {
        if (Time.frameCount - frame > 2) return false;
        var at = new Vector2(mouse.x / scale, (Screen.height - mouse.y) / scale);
        foreach (var area in areas)
            if (area.Contains(at)) return true;
        return false;
    }
}
