using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BOT 대 BOT과 플레이어 대 BOT 설정의 VS 화면: 왼쪽 파랑, 오른쪽 빨강 편의 군주가 고른 종족에 따라 나타나 계속 움직인다.
public class VsStage : MonoBehaviour
{
    private const float FOOT_Y = 880f;
    // 2대2는 편마다 두 자리의 군주를 나란히 세운다. 순서: 파랑 1, 빨강 1, 파랑 2, 빨강 2
    // MIDDLE: 오른쪽 설정 창을 뺀 자리의 한가운데. 배경의 사선도 여기를 지나고, 두 편의 자리는 좌우 대칭이다.
    private const float MIDDLE = 740f;
    private static readonly float[] Solo = { 370f, 1110f }, Pair = { 195f, 945f, 535f, 1285f };
    private static readonly string[] shown = new string[4];
    private static readonly float[] since = new float[4];

    private int count;
    private readonly Image[] lords = new Image[4];
    private readonly RawImage[] shadows = new RawImage[4];
    private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[4], sides = new TextMeshProUGUI[4], unknown = new TextMeshProUGUI[4];

    // 배경은 화면 비율에 따라 커지지만 1920x1080 배치는 그대로다. 커진 만큼 옮겨 사선과 바닥 띠를 배치에 맞춘다.
    public static void Fit(RawImage backdrop) => backdrop.gameObject.AddComponent<Backdrop>();

    private sealed class Backdrop : MonoBehaviour
    {
        private const float WIDE = 1920f, TALL = 1080f, BAND = 880f; // 그림 크기와 바닥 띠의 높이

        private void Start() => Update();

        private void Update()
        {
            var rect = (RectTransform)transform;
            var screen = ((RectTransform)transform.parent).rect.size;
            if (screen.x <= 0f || screen.y <= 0f) return;
            float aside = WIDE * 0.5f - MIDDLE, floor = BAND - TALL * 0.5f;
            float scale = Mathf.Max(screen.y / TALL, (screen.x * 0.5f - aside) / MIDDLE, (screen.x * 0.5f + aside) / (WIDE - MIDDLE));
            float spare = (TALL * scale - screen.y) * 0.5f;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(WIDE, TALL) * scale;
            rect.anchoredPosition = new Vector2(aside * (scale - 1f), Mathf.Clamp(floor * (scale - 1f), -spare, spare));
        }
    }

    public static void Make(RectTransform root)
    {
        var view = root.gameObject.AddComponent<VsStage>();
        bool team = LaneMap.Team;
        view.count = team ? 4 : 2;
        float box = team ? 520f : 720f, wide = team ? 320f : 640f;
        for (int i = 0; i < view.count; i++)
        {
            float x = !team ? Solo[i] : Pair[i % 2 + (Upper(i) ? 0 : 2)]; // 위쪽 자리를 왼쪽에 둔다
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
            Raw(root, MIDDLE - 150f, 430f - height * 0.5f, 300f, height, vs);
        }
        view.Update();
    }

    private static bool Upper(int i) => LaneMap.Top(i % 2 == 0 ? "Player" : "Enemy", i >= 2);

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
            string skin = race < 0 ? "" : Skins.Worn(t == 0 ? "Player" : "Enemy", (UnitRace)race, mate);
            string key = race + "|" + skin;
            if (key != shown[i]) { shown[i] = key; since[i] = Time.unscaledTime; }
            var sprite = race < 0 ? null : Stage.Monarch((UnitRace)race, skin, Time.unscaledTime - since[i]);
            lords[i].sprite = sprite;
            lords[i].enabled = sprite != null;
            shadows[i].enabled = sprite != null;
            unknown[i].enabled = race < 0;
            names[i].text = race < 0 ? "" : Protect.MonarchName((UnitRace)race);
            sides[i].text = Sides.Color(t) + (count == 4 ? (Upper(i) ? " 위" : " 아래") + (solo && i == 0 ? "(나)" : "") : "") + " " + (race < 0 ? "무작위" : Modes.RaceName(race));
        }
    }
}
