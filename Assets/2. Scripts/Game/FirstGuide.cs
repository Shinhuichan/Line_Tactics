using UnityEngine;

// 전진 명령 여부(튜토리얼이 본다)와, 도전 과제의 규칙을 화면 위쪽에 보여 주는 줄.
// 첫 게임의 한 줄 안내는 튜토리얼(Practice)로 합쳤다.
public static class FirstGuide
{
    public static bool Advanced; // 전진 명령을 내렸는가
    public static bool UsedHotkey, UsedMap;

    public static void NewGame() => Advanced = UsedHotkey = UsedMap = false;

    // 그린 높이를 돌려준다. 알림은 그만큼 아래에서 시작한다.
    public static float Draw(float width, float top)
    {
        var plain = GuiStyles.From(GUI.skin.label, (s, _) => s.wordWrap = true);
        string course = Challenge.Line;
        if (course == null) return 0f;
        float tall = Mathf.Max(40f, plain.CalcHeight(new GUIContent(course), 700f) + 10f);
        float from = (width - 720f) * 0.5f;
        HudBlock.Add(new Rect(from, top, 720f, tall));
        GUI.Box(new Rect(from, top, 720f, tall), "");
        GUI.Label(new Rect(from + 12f, top + 5f, 700f, tall - 8f), course, plain);
        return tall + 6f;
    }
}
