using UnityEngine;

// 전투력 그래프 그림 한 장. 새 표본이 쌓였을 때만 다시 그린다.
public class PowerGraph
{
    private readonly int width, height;
    private readonly Color32[] pixels;
    public readonly Texture2D Picture;
    private int drawn = -1;
    private float drawnA, drawnB;
    private readonly System.Collections.Generic.List<float> a = new System.Collections.Generic.List<float>(), b = new System.Collections.Generic.List<float>();
    public float Top { get; private set; } // 세로축 맨 위 값

    private readonly bool output; // 전투력 대신 생산력을 그린다

    public PowerGraph(int width, int height, bool output = false)
    {
        this.output = output;
        this.width = width;
        this.height = height;
        pixels = new Color32[width * height];
        Picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
    }

    public static Color32 Mine => new Color32(70, 150, 255, 255);
    public static Color32 Theirs => TeamColors.ColorBlind ? new Color32(255, 165, 50, 255) : new Color32(255, 95, 80, 255);

    public void Refresh()
    {
        var mine = MatchStats.Sides[0];
        var theirs = MatchStats.Sides[1];
        var listA = output ? mine.output : mine.power;
        var listB = output ? theirs.output : theirs.power;
        float nowA = output ? mine.outputNow : mine.powerNow, nowB = output ? theirs.outputNow : theirs.powerNow;
        if (drawn == listA.Count && drawnA == nowA && drawnB == nowB) return;
        drawn = listA.Count;
        drawnA = nowA;
        drawnB = nowB;
        a.Clear(); b.Clear();
        a.AddRange(listA); b.AddRange(listB);
        a.Add(nowA); b.Add(nowB); // 맨 오른쪽은 지금 값
        Top = GraphPainter.Ceiling(GraphPainter.Peak(a, b));
        GraphPainter.Paint(pixels, width, height, a, b, mine.lostMarks, theirs.lostMarks, Mine, Theirs);
        Picture.SetPixels32(pixels);
        Picture.Apply();
    }
}
