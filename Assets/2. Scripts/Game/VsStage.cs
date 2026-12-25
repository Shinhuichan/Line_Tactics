using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BOT 대 BOT 설정의 VS 화면: 왼쪽 파랑, 오른쪽 빨강 편의 군주가 고른 종족에 따라 나타나 계속 움직인다.
public class VsStage : MonoBehaviour
{
    private const float BOX = 720f, FOOT_Y = 880f;
    private static readonly float[] Middle = { 370f, 1110f };
    private static readonly string[] shown = { null, null };
    private static readonly float[] since = new float[2];

    private readonly Image[] lords = new Image[2];
    private readonly RawImage[] shadows = new RawImage[2];
    private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[2], sides = new TextMeshProUGUI[2], unknown = new TextMeshProUGUI[2];

    public static void Make(RectTransform root)
    {
        var view = root.gameObject.AddComponent<VsStage>();
        for (int t = 0; t < 2; t++)
        {
            float x = Middle[t];
            view.shadows[t] = Raw(root, x - BOX * 0.24f, FOOT_Y - BOX * 0.06f, BOX * 0.48f, BOX * 0.12f, Stage.Shadow);
            var lord = Ltk.Box(root, x - BOX * 0.5f, FOOT_Y + BOX * Stage.Foot - BOX, BOX, BOX, Color.white, false);
            lord.raycastTarget = false;
            lord.preserveAspect = true;
            if (t == 1) // 오른쪽 편은 뒤집어 마주 보게 한다
            {
                var rect = lord.rectTransform;
                rect.pivot = new Vector2(0.5f, rect.pivot.y);
                rect.anchoredPosition += new Vector2(BOX * 0.5f, 0f);
                rect.localScale = new Vector3(-1f, 1f, 1f);
            }
            view.lords[t] = lord;
            view.unknown[t] = Big(root, x - 200f, 480f, 400f, 240f, "?", 200f);
            view.names[t] = Big(root, x - 320f, 40f, 640f, 80f, "", 56f);
            view.sides[t] = Big(root, x - 320f, 930f, 640f, 90f, "", 60f);
        }
        var vs = Stage.Vs;
        if (vs != null)
        {
            float height = 300f * vs.height / vs.width;
            Raw(root, 740f - 150f, 430f - height * 0.5f, 300f, height, vs);
        }
        view.Update();
    }

    private static RawImage Raw(Transform parent, float x, float y, float width, float height, Texture texture)
    {
        var image = new GameObject("Raw", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(parent, false);
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        image.texture = texture;
        image.raycastTarget = false;
        image.enabled = texture != null;
        return image;
    }

    private static TextMeshProUGUI Big(Transform parent, float x, float y, float width, float height, string words, float size)
    {
        var text = Ltk.Text(parent, x, y, width, height, words, 40f, Ltk.Cream, TextAlignmentOptions.Center);
        text.fontSize = text.fontSizeMax = size;
        return text;
    }

    private void Update()
    {
        for (int t = 0; t < 2; t++)
        {
            int race = t == 0 ? Arena.MyRace : Arena.EnemyRace;
            string skin = race < 0 ? "" : Skins.Worn(t == 0 ? "Player" : "Enemy", (UnitRace)race);
            string key = race + "|" + skin;
            if (key != shown[t]) { shown[t] = key; since[t] = Time.unscaledTime; }
            var sprite = race < 0 ? null : Stage.Monarch((UnitRace)race, skin, Time.unscaledTime - since[t]);
            lords[t].sprite = sprite;
            lords[t].enabled = sprite != null;
            shadows[t].enabled = sprite != null;
            unknown[t].enabled = race < 0;
            names[t].text = race < 0 ? "" : Protect.MonarchName((UnitRace)race);
            sides[t].text = Sides.Color(t) + (LaneMap.Team ? " 팀" : " " + (race < 0 ? "무작위" : Modes.RaceName(race)));
        }
    }
}
