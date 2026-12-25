using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BOT 대 BOT과 플레이어 대 BOT 설정의 VS 화면: 왼쪽 파랑, 오른쪽 빨강 편의 군주가 고른 종족에 따라 나타나 계속 움직인다.
public class VsStage : MonoBehaviour
{
    private const float FOOT_Y = 880f;
    // 2대2는 편마다 두 자리의 군주를 나란히 세운다. 순서: 파랑 1, 빨강 1, 파랑 2, 빨강 2
    private static readonly float[] Solo = { 370f, 1110f }, Pair = { 200f, 960f, 530f, 1290f };
    private static readonly string[] shown = new string[4];
    private static readonly float[] since = new float[4];

    private int count;
    private readonly Image[] lords = new Image[4];
    private readonly RawImage[] shadows = new RawImage[4];
    private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[4], sides = new TextMeshProUGUI[4], unknown = new TextMeshProUGUI[4];

    public static void Make(RectTransform root)
    {
        var view = root.gameObject.AddComponent<VsStage>();
        bool team = LaneMap.Team;
        view.count = team ? 4 : 2;
        float box = team ? 520f : 720f, wide = team ? 320f : 640f;
        for (int i = 0; i < view.count; i++)
        {
            float x = team ? Pair[i] : Solo[i];
            view.shadows[i] = Raw(root, x - box * 0.24f, FOOT_Y - box * 0.06f, box * 0.48f, box * 0.12f, Stage.Shadow);
            var lord = Ltk.Box(root, x - box * 0.5f, FOOT_Y + box * Stage.Foot - box, box, box, Color.white, false);
            lord.raycastTarget = false;
            lord.preserveAspect = true;
            if (i % 2 == 1) // 빨강 편은 뒤집어 마주 보게 한다
            {
                var rect = lord.rectTransform;
                rect.pivot = new Vector2(0.5f, rect.pivot.y);
                rect.anchoredPosition += new Vector2(box * 0.5f, 0f);
                rect.localScale = new Vector3(-1f, 1f, 1f);
            }
            view.lords[i] = lord;
            view.unknown[i] = Big(root, x - 150f, team ? 580f : 480f, 300f, 240f, "?", team ? 150f : 200f);
            view.names[i] = Big(root, x - wide * 0.5f, 40f, wide, 80f, "", team ? 46f : 56f);
            view.sides[i] = Big(root, x - wide * 0.5f, 930f, wide, 90f, "", team ? 38f : 60f);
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
        for (int i = 0; i < count; i++)
        {
            int t = i % 2;
            bool mate = i >= 2;
            bool solo = LobbyUI.Current == LobbyUI.Screens.Solo;
            int race = mate ? Arena.MateRace[t] : t == 0 ? (solo ? Arena.SoloRace : Arena.MyRace)
                     : !solo ? Arena.EnemyRace : Challenge.EnemyRace >= 0 ? Challenge.EnemyRace : Arena.DirectEnemy;
            string skin = race < 0 || mate ? "" : Skins.Worn(t == 0 ? "Player" : "Enemy", (UnitRace)race); // 팀원은 스킨을 입지 않는다
            string key = race + "|" + skin;
            if (key != shown[i]) { shown[i] = key; since[i] = Time.unscaledTime; }
            var sprite = race < 0 ? null : Stage.Monarch((UnitRace)race, skin, Time.unscaledTime - since[i]);
            lords[i].sprite = sprite;
            lords[i].enabled = sprite != null;
            shadows[i].enabled = sprite != null;
            unknown[i].enabled = race < 0;
            names[i].text = race < 0 ? "" : Protect.MonarchName((UnitRace)race);
            sides[i].text = Sides.Color(t) + (count == 4 ? " " + (mate ? 2 : 1) : "") + " " + (race < 0 ? "무작위" : Modes.RaceName(race));
        }
    }
}
