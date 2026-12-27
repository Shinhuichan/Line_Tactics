using System;
using System.Collections.Generic;
using UnityEngine;

// IMGUI 글꼴 설정(GUIStyle)을 한 번만 만들어 다시 쓴다. 화면을 그릴 때마다 새로 만들면 메모리 정리 때 멈칫한다.
// 원본의 바탕 그림이나 글자색이 바뀌면(LTUITheme가 입힐 때) 새로 만든다.
public static class GuiStyles
{
    private static readonly Dictionary<(GUIStyle, Delegate, int), (Texture2D back, Color ink, GUIStyle style)> made =
        new Dictionary<(GUIStyle, Delegate, int), (Texture2D, Color, GUIStyle)>();

    // set은 바깥 변수를 잡지 않는 람다로 넘긴다. 달라지는 값은 arg로 받는다.
    public static GUIStyle From(GUIStyle from, Action<GUIStyle, int> set, int arg = 0)
    {
        var key = (from, (Delegate)set, arg);
        if (made.TryGetValue(key, out var have) && have.back == from.normal.background && have.ink == from.normal.textColor) return have.style;
        var style = new GUIStyle(from);
        set(style, arg);
        made[key] = (from.normal.background, from.normal.textColor, style);
        return style;
    }
}
