using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// "나를 지켜라!"의 화면: 새로 깐 길, 적 길목 이름, 군주 머리 위 글, 위쪽 안내와 기술 단추, 지원 고르기.
public class ProtectUI : MonoBehaviour
{
    private static readonly string[] SIGHS = { "심심하구나", "바람이나 쐬자", "다들 어디 갔느냐" };
    private static readonly string[] CRIES = { "살려라!", "물러서라, 물러서!", "호위는 어디 있느냐!" };
    // 몇 초 동안은 같은 말을 한다.
    private static string Line(string[] lines) => lines[(int)(Time.time / 8f) % lines.Length];
    private bool built;
    private TextMeshPro crown;
    private Canvas canvas;
    private TextMeshProUGUI status, plan, skill;
    private GameObject panel, supports;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[ProtectUI]", typeof(ProtectUI));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Update()
    {
        var game = GameManager.I;
        var protect = Protect.I;
        bool on = Protect.Active && game != null && game.isGameStarted && protect != null && protect.Monarch != null;
        // 업그레이드 창이나 설정·백과사전이 열리면 덮지 않도록 감춘다(기술 단축키는 그대로).
        if (canvas != null) canvas.gameObject.SetActive(on && !game.IsGameOver && !GameSettings.WindowOpen && !GameSettings.MenuOpen);
        if (crown != null) crown.gameObject.SetActive(on && !game.IsGameOver);
        if (!on || Ltk.Font == null) return;
        if (!built) Build();

        var race = game.playerRace;
        string name = Protect.MonarchName(race);
        var monarch = protect.Monarch;
        if (!GameSettings.MenuOpen && Input.GetKeyDown(KeyCode.BackQuote)) protect.UseSkill();

        status.text = $"{name} 체력 {(int)monarch.currentHP}/{(int)monarch.maxHP} · 담력 {(int)protect.Courage}";
        plan.text = protect.FinalWave ? "마지막 공세! 적 군주를 쓰러뜨리세요" : protect.Fleeing ? "겁을 먹고 달아나는 중" : protect.Wandering ? "심심해서 밖을 돌아다니는 중" :
            protect.NextShown ? $"{Mathf.CeilToInt(protect.MoveIn)}초 뒤 {ProtectMap.SpotName(protect.NextDestination)}(으)로 행차" :
            "행차: " + ProtectMap.SpotName(protect.Destination);
        skill.text = protect.SkillWait > 0f ? $"{Protect.SkillName(race)} {Mathf.CeilToInt(protect.SkillWait)}초" : Protect.SkillName(race) + Hotkeys.Key("`");
        supports.SetActive(protect.SupportChoices > 0);

        var view = Camera.main;
        if (view == null) return;
        crown.transform.SetPositionAndRotation(monarch.transform.position + view.transform.up * 2.4f, view.transform.rotation);
        crown.text = protect.Sighing ? name + ": " + Line(SIGHS) : protect.Fleeing ? name + ": " + Line(CRIES) : name;
    }

    private void Build()
    {
        built = true;
        shownUI = this;
        LayRoads();
        for (int i = 0; i < ProtectMap.Gates.Length; i++)
        {
            Vector2 at = ProtectMap.Nodes[ProtectMap.Gates[i]];
            var tag = Label("침공 길목 " + (i + 1), new Color32(255, 120, 100, 255), 14f);
            tag.transform.SetPositionAndRotation(new Vector3(at.x, at.y, -1f), Quaternion.Euler(0f, 0f, HorizontalView.ROLL));
        }
        var gate = ProtectMap.Nodes[ProtectMap.GATE];
        Label("증원 길", new Color32(150, 210, 255, 255), 14f).transform.SetPositionAndRotation(new Vector3(gate.x - 4f, gate.y - 9f, -1f), Quaternion.Euler(0f, 0f, HorizontalView.ROLL));
        crown = Label("", Ltk.Gold, 14f);

        canvas = Ltk.Canvas(transform, "LtkProtect", 180);
        var root = Ltk.Area(canvas.transform, 0f, 0f, 0f, 0f);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -112f);
        float more = ScreenFit.Phone ? 28f : 0f; // 휴대폰은 기술 설명을 두 줄로 크게 적는다
        root.sizeDelta = new Vector2(760f, 232f + more);
        var box = Ltk.Box(root, 0f, 0f, 760f, 124f + more, Ltk.Paper);
        panel = box.gameObject;
        status = Ltk.Text(box.transform, 18f, 8f, 480f, 36f, "", 24f, Ltk.Ink);
        plan = Ltk.Text(box.transform, 18f, 48f, 480f, 36f, "", 24f, Ltk.Purple);
        var button = Ltk.Button(box.transform, 510f, 14f, 232f, 64f, "기술", Ltk.Gold, Ltk.Ink, () => Protect.I?.UseSkill(), 24f);
        skill = button.GetComponentInChildren<TextMeshProUGUI>();

        var race = GameManager.I.playerRace;
        string about = $"{Protect.SkillName(race)}: {Protect.SkillText(race)}";
        var hint = Ltk.Text(box.transform, 18f, 86f, 724f, 32f + more, about, 20f, Ltk.Ink);
        hint.fontSizeMax = 20f;
        hint.fontSizeMin = 14f;
        hint.enableAutoSizing = true;
        if (ScreenFit.Phone) { hint.textWrappingMode = TextWrappingModes.Normal; hint.fontSizeMax = 24f; hint.fontSizeMin = 18f; }

        var card = Ltk.Box(root, 0f, 132f + more, 760f, 96f, Ltk.Card);
        supports = card.gameObject;
        Ltk.Text(card.transform, 16f, 4f, 728f, 30f, "대장을 잡았습니다. 지원 하나를 고르세요", 20f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = 0; i < Protect.Supports.Length; i++)
        {
            int pick = i;
            Ltk.Button(card.transform, 12f + i * 248f, 38f, 240f, 50f, Protect.Supports[i], Ltk.Gold, Ltk.Ink, () => Protect.I?.Choose(pick), 20f);
        }
        supports.SetActive(false);
    }

    private static ProtectUI shownUI;
    private readonly Vector3[] corners = new Vector3[4];

    // 안내 판(지원 고르기 포함)의 아랫변. 화면 위에서부터 잰 픽셀이고, 판이 없으면 0.
    public static float Bottom
    {
        get
        {
            var ui = shownUI;
            if (ui == null || ui.panel == null || !ui.panel.activeInHierarchy) return 0f;
            var lowest = ui.supports != null && ui.supports.activeInHierarchy ? ui.supports : ui.panel;
            ((RectTransform)lowest.transform).GetWorldCorners(ui.corners);
            return Screen.height - ui.corners[0].y;
        }
    }

    private TextMeshPro Label(string value, Color color, float size)
    {
        var text = new GameObject("LtkProtectTag").AddComponent<TextMeshPro>();
        text.transform.SetParent(transform, false);
        text.font = Ltk.Font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(20f, 2f);
        text.GetComponent<MeshRenderer>().sortingOrder = 40;
        return text;
    }

    private static void LayRoads()
    {
        var ground = GameObject.Find("[LineTacticsGround]");
        var road = ground != null ? ground.transform.Find("road") : null;
        var source = road != null ? road.GetComponent<SpriteRenderer>() : null;
        if (source == null) return;
        for (int i = 0; i < ProtectMap.NewRoads.GetLength(0); i++)
        {
            Vector2 a = ProtectMap.Nodes[ProtectMap.NewRoads[i, 0]], b = ProtectMap.Nodes[ProtectMap.NewRoads[i, 1]], d = b - a;
            var piece = Instantiate(road.gameObject, ground.transform).GetComponent<SpriteRenderer>();
            piece.enabled = true;
            piece.transform.position = new Vector3((a.x + b.x) / 2f, (a.y + b.y) / 2f, road.position.z - 0.0001f);
            piece.transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
            piece.transform.localScale = new Vector3(0.55f, 1f, 1f);
            piece.size = new Vector2(source.size.x, d.magnitude + 2f);
        }
    }
}
