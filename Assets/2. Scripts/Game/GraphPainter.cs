using System.Collections.Generic;
using UnityEngine;

// 전투력 그래프를 점 배열에 직접 그린다(관전 화면과 결과 화면이 함께 쓴다).
// 위: 두 편의 전투력 곡선과 그 아래 옅은 채움. 아래 띠: 그때그때 어느 편이 앞섰는지.
public static class GraphPainter
{
    private static readonly Color32 BACK_TOP = new Color32(34, 36, 56, 245), BACK_BOTTOM = new Color32(20, 21, 34, 245);
    private static readonly Color32 GRID = new Color32(255, 255, 255, 30), EDGE = new Color32(255, 255, 255, 70);

    // 세로축의 맨 위 값: 1, 2, 2.5, 5의 배수로 올림
    public static float Ceiling(float value)
    {
        if (value <= 100f) return 100f;
        float unit = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(value)));
        float n = value / unit;
        return unit * (n <= 1f ? 1f : n <= 2f ? 2f : n <= 2.5f ? 2.5f : n <= 5f ? 5f : 10f);
    }

    public static float Peak(IReadOnlyList<float> a, IReadOnlyList<float> b)
    {
        float top = 0f;
        for (int i = 0; i < a.Count; i++) top = Mathf.Max(top, a[i]);
        for (int i = 0; i < b.Count; i++) top = Mathf.Max(top, b[i]);
        return top;
    }

    // 아래 띠가 차지하는 높이(점). 글자를 올릴 때 쓴다.
    public static int Band(int height) => Mathf.RoundToInt(height * 0.2f);

    public static void Paint(Color32[] px, int w, int h, IReadOnlyList<float> a, IReadOnlyList<float> b,
                             IReadOnlyList<int> lostA, IReadOnlyList<int> lostB, Color32 colorA, Color32 colorB)
    {
        for (int y = 0; y < h; y++)
        {
            var row = Color32.Lerp(BACK_BOTTOM, BACK_TOP, y / (float)(h - 1));
            for (int x = 0; x < w; x++) px[y * w + x] = row;
        }
        int band = Band(h), floor = band + 6, ceil = h - 8;
        int count = Mathf.Min(a.Count, b.Count);
        float top = Ceiling(Peak(a, b));

        // 가로 눈금 네 칸
        for (int g = 0; g <= 4; g++)
        {
            int y = floor + (ceil - floor) * g / 4;
            for (int x = 0; x < w; x++)
                if (g == 0 || x / 6 % 2 == 0) Blend(px, w, h, x, y, GRID, 1f);
        }
        // 세로 눈금: 시간을 네 칸으로
        for (int g = 1; g < 4; g++)
            for (int y = floor; y < ceil; y++)
                if (y / 6 % 2 == 0) Blend(px, w, h, w * g / 4, y, GRID, 1f);
        for (int x = 0; x < w; x++) Blend(px, w, h, x, band / 2, EDGE, 1f); // 우열의 가운데 선
        if (count < 2) return;

        // 거점을 잃은 때: 그 편 색의 점선
        Lost(px, w, h, lostA, count, floor, ceil, colorA, 0);
        Lost(px, w, h, lostB, count, floor, ceil, colorB, 3);

        var va = new float[w];
        var vb = new float[w];
        for (int x = 0; x < w; x++)
        {
            float at = x * (count - 1f) / (w - 1);
            va[x] = Sample(a, count, at);
            vb[x] = Sample(b, count, at);
        }

        // 앞선 편의 곡선을 먼저 채워 뒤진 편이 가려지지 않게 한다.
        bool aBigger = va[w - 1] >= vb[w - 1];
        Fill(px, w, h, aBigger ? va : vb, top, floor, ceil, aBigger ? colorA : colorB);
        Fill(px, w, h, aBigger ? vb : va, top, floor, ceil, aBigger ? colorB : colorA);
        Line(px, w, h, va, top, floor, ceil, colorA);
        Line(px, w, h, vb, top, floor, ceil, colorB);

        // 우열 띠: 가운데에서 위(내 편) 아래(적)로 뻗는다.
        int middle = band / 2;
        for (int x = 0; x < w; x++)
        {
            float sum = va[x] + vb[x];
            float lead = sum > 1f ? (va[x] - vb[x]) / sum : 0f; // -1..1
            int length = Mathf.RoundToInt(Mathf.Clamp(lead * 1.6f, -1f, 1f) * (band / 2 - 1));
            var color = length >= 0 ? colorA : colorB;
            for (int k = 0; k <= Mathf.Abs(length); k++)
                Blend(px, w, h, x, middle + (length >= 0 ? k : -k), color, 0.55f + 0.45f * k / Mathf.Max(1f, Mathf.Abs(length)));
        }

        // 지금 값의 점
        Dot(px, w, h, w - 5, Height(va[w - 1], top, floor, ceil), colorA);
        Dot(px, w, h, w - 5, Height(vb[w - 1], top, floor, ceil), colorB);
    }

    // 표본 사이는 부드러운 곡선으로 잇되, 두 값의 범위를 벗어나지 않게 한다.
    private static float Sample(IReadOnlyList<float> v, int count, float at)
    {
        int i = Mathf.Clamp((int)at, 0, count - 2);
        float t = Mathf.Clamp01(at - i);
        float p0 = v[Mathf.Max(0, i - 1)], p1 = v[i], p2 = v[i + 1], p3 = v[Mathf.Min(count - 1, i + 2)];
        float value = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);
        return Mathf.Clamp(value, Mathf.Min(p1, p2), Mathf.Max(p1, p2));
    }

    private static float Height(float value, float top, int floor, int ceil) => floor + (ceil - floor) * Mathf.Clamp01(value / top);

    private static void Fill(Color32[] px, int w, int h, float[] v, float top, int floor, int ceil, Color32 color)
    {
        for (int x = 0; x < w; x++)
        {
            float height = Height(v[x], top, floor, ceil);
            for (int y = floor; y < height; y++)
                Blend(px, w, h, x, y, color, 0.06f + 0.34f * (y - floor) / Mathf.Max(1f, height - floor));
        }
    }

    // 부드러운 가장자리의 3점 굵기 선
    private static void Line(Color32[] px, int w, int h, float[] v, float top, int floor, int ceil, Color32 color)
    {
        float thick = Mathf.Max(1.6f, h / 120f);
        for (int x = 0; x < w; x++)
        {
            float here = Height(v[x], top, floor, ceil);
            float left = x > 0 ? (here + Height(v[x - 1], top, floor, ceil)) * 0.5f : here;
            float right = x < w - 1 ? (here + Height(v[x + 1], top, floor, ceil)) * 0.5f : here;
            float low = Mathf.Min(here, Mathf.Min(left, right)) - thick * 0.5f, high = Mathf.Max(here, Mathf.Max(left, right)) + thick * 0.5f;
            for (int y = (int)low - 1; y <= (int)high + 1; y++)
            {
                float cover = Mathf.Clamp01(Mathf.Min(y + 1f - low, high - y));
                if (cover > 0f) Blend(px, w, h, x, y, color, cover);
            }
        }
    }

    private static void Lost(Color32[] px, int w, int h, IReadOnlyList<int> marks, int count, int floor, int ceil, Color32 color, int shift)
    {
        if (marks == null) return;
        foreach (int mark in marks)
        {
            int x = Mathf.RoundToInt(Mathf.Min(mark, count - 1) * (w - 1f) / (count - 1)) - shift;
            for (int y = floor; y < ceil; y++)
                if (y / 5 % 2 == 0) { Blend(px, w, h, x, y, color, 0.8f); Blend(px, w, h, x + 1, y, color, 0.8f); }
            Dot(px, w, h, x, ceil - 3, color);
        }
    }

    private static void Dot(Color32[] px, int w, int h, float cx, float cy, Color32 color)
    {
        float radius = Mathf.Max(3f, h / 55f);
        for (int y = (int)(cy - radius * 2f); y <= (int)(cy + radius * 2f); y++)
            for (int x = (int)(cx - radius * 2f); x <= (int)(cx + radius * 2f); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d <= radius - 1.2f) Blend(px, w, h, x, y, new Color32(255, 255, 255, 255), 1f);
                else if (d <= radius + 0.5f) Blend(px, w, h, x, y, color, Mathf.Clamp01(radius + 0.5f - d));
                else if (d <= radius * 2f) Blend(px, w, h, x, y, color, 0.25f * (1f - (d - radius) / radius)); // 은은한 빛
            }
    }

    private static void Blend(Color32[] px, int w, int h, int x, int y, Color32 color, float strength)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return;
        int i = y * w + x;
        float k = strength * color.a / 255f;
        var under = px[i];
        px[i] = new Color32((byte)(under.r + (color.r - under.r) * k), (byte)(under.g + (color.g - under.g) * k),
                            (byte)(under.b + (color.b - under.b) * k), under.a);
    }
}
