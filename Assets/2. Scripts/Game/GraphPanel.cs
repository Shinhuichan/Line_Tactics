using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 관전 화면의 펼친 그래프 한 장(전투력 또는 생산력). 가로는 경기 시간, 세로는 값이며 눈금을 적는다.
public class GraphPanel
{
    public const float WIDTH = 1040f, HEIGHT = 396f;
    private const float LEFT = 80f, TOP = 76f, WIDE = 940f, HIGH = 260f;

    private readonly bool output;
    private readonly PowerGraph graph;
    private readonly RectTransform rect, line;
    private readonly RawImage image;
    private readonly TextMeshProUGUI title, scale, foot, readout;
    private readonly GameObject cursor;
    private readonly TextMeshProUGUI[] up = new TextMeshProUGUI[5], along = new TextMeshProUGUI[5];

    public bool Open { get; private set; }

    public GraphPanel(Transform canvas, bool output, System.Action close)
    {
        this.output = output;
        graph = new PowerGraph((int)WIDE, (int)HIGH, output);
        var back = Ltk.Box(canvas, 0f, 0f, WIDTH, HEIGHT, new Color(0.12f, 0.12f, 0.19f, 0.97f));
        rect = back.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        title = Ltk.Text(rect, 20f, 10f, 880f, 32f, "", 24f, Ltk.Cream);
        Ltk.Button(rect, WIDTH - 120f, 8f, 104f, 40f, "닫기", Ltk.Paper, Ltk.Ink, () => close(), 20f);
        scale = Ltk.Text(rect, 20f, 46f, 880f, 26f, "", 18f, Ltk.Cream);
        image = Ltk.Area(rect, LEFT, TOP, WIDE, HIGH, "Graph").gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        for (int i = 0; i < 5; i++)
        {
            float y = HIGH - PowerGraph.TickHeight((int)HIGH, i);
            up[i] = Ltk.Text(rect, 4f, TOP + y - 13f, LEFT - 12f, 26f, "", 18f, Ltk.Cream, TextAlignmentOptions.Right);
            along[i] = Ltk.Text(rect, Mathf.Clamp(LEFT + WIDE * i / 4f - 45f, LEFT, LEFT + WIDE - 90f), TOP + HIGH + 4f, 90f, 26f, "", 18f, Ltk.Cream,
                                i == 0 ? TextAlignmentOptions.Left : i == 4 ? TextAlignmentOptions.Right : TextAlignmentOptions.Center);
        }
        foot = Ltk.Text(rect, 20f, TOP + HIGH + 32f, 1000f, 24f, "", 18f, Ltk.Cream);
        var layer = Ltk.Area(rect, 0f, 0f, WIDTH, HEIGHT, "Cursor");
        cursor = layer.gameObject;
        var bar = Ltk.Box(layer, LEFT, TOP, 2f, HIGH, new Color(1f, 1f, 1f, 0.7f), false);
        bar.raycastTarget = false;
        line = bar.rectTransform;
        var plate = Ltk.Box(layer, LEFT + 8f, TOP + 6f, 440f, 34f, new Color(0.05f, 0.05f, 0.09f, 0.92f));
        plate.raycastTarget = false;
        readout = Ltk.Text(plate.transform, 10f, 3f, 420f, 28f, "", 20f, Ltk.Cream);
        cursor.SetActive(false);
        rect.gameObject.SetActive(false);
    }

    public void Show(bool open)
    {
        Open = open;
        rect.gameObject.SetActive(open);
        if (!open) cursor.SetActive(false);
    }

    public void Place(float y) => rect.anchoredPosition = new Vector2(0f, y);

    public bool Under(Vector2 screen) => Open && RectTransformUtility.RectangleContainsScreenPoint(rect, screen, null);

    public void Draw(string blueName, string redName)
    {
        if (!Open) return;
        var mine = MatchStats.Sides[0];
        var theirs = MatchStats.Sides[1];
        string blue = ColorUtility.ToHtmlStringRGB(PowerGraph.Mine), red = ColorUtility.ToHtmlStringRGB(PowerGraph.Theirs);
        graph.Refresh();
        image.texture = graph.Picture;
        float a = output ? mine.outputNow : mine.powerNow, b = output ? theirs.outputNow : theirs.powerNow;
        float sum = a + b;
        int share = sum > 0f ? Mathf.RoundToInt(100f * a / sum) : 50;
        title.text = $"<b>{(output ? "생산력" : "전투력")} 흐름</b>    <color=#{blue}>● {blueName} {a:0}</color>    <color=#{red}>● {redName} {b:0}</color>    우세 {share} : {100 - share}";
        float peakA = output ? mine.peakOutput : mine.peakPower, peakB = output ? theirs.peakOutput : theirs.peakPower;
        scale.text = $"세로: {(output ? "분당 캐낸 자원" : "전투력")}    최고 <color=#{blue}>{peakA:0}</color> / <color=#{red}>{peakB:0}</color>    점선: 거점을 잃은 때";
        for (int i = 0; i < 5; i++)
        {
            up[i].text = $"{graph.Top * i / 4f:0}";
            along[i].text = PowerGraph.Clock(graph.Seconds * i / 4f);
        }
        foot.text = $"가로: 경기 시간(분:초)    아래 띠: 위는 {blueName}, 아래는 {redName} 우세    그래프를 {(TouchInput.Active ? "누르면" : "가리키면")} 그때 값";
    }

    // 그래프 위를 가리키면 그 시각의 두 편 값을 읽어 준다.
    public void Read(bool shown)
    {
        var area = image.rectTransform;
        bool on = Open && shown && graph.Count > 1 &&
                  RectTransformUtility.ScreenPointToLocalPointInRectangle(area, Input.mousePosition, null, out var at) &&
                  at.x >= 0f && at.x <= WIDE && at.y <= 0f && at.y >= -HIGH;
        cursor.SetActive(on);
        if (!on) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, Input.mousePosition, null, out var point);
        int i = Mathf.Clamp(Mathf.RoundToInt(point.x / WIDE * (graph.Count - 1)), 0, graph.Count - 1);
        float x = WIDE * i / (graph.Count - 1);
        line.anchoredPosition = new Vector2(LEFT + x - 1f, -TOP);
        var plate = (RectTransform)readout.transform.parent;
        plate.anchoredPosition = new Vector2(LEFT + (x > WIDE - 456f ? x - 448f : x + 8f), -(TOP + 6f));
        readout.text = graph.Read(i);
    }
}
