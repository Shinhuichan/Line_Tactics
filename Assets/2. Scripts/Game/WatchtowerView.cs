using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// 감시탑 표시: 점령 범위 테두리, 이름표, 그리고 그림.
// 그림은 Resources/LTArt/Buildings의 Watchtower_idle, WatchtowerBlue_idle, WatchtowerRed_idle
// (정사각형 프레임을 가로로 이어 붙인 그림, 월드 4칸 크기). 없으면 테두리와 이름표만 보인다.
public class WatchtowerView : MonoBehaviour
{
    private const int POINTS = 40;
    private static readonly Color NEUTRAL = new Color(0.92f, 0.9f, 0.8f), BLUE = new Color(0.25f, 0.55f, 1f), RED = new Color(1f, 0.3f, 0.25f);

    private readonly LineRenderer[] rings = new LineRenderer[Watchtower.COUNT];
    private readonly TextMeshPro[] labels = new TextMeshPro[Watchtower.COUNT];
    private readonly int[] seenOwner = { Watchtower.NONE };

    private const float ART_SIZE = 4f, FRAME_TIME = 0.125f;
    private readonly SpriteRenderer[] towers = new SpriteRenderer[Watchtower.COUNT];
    private Sprite[][] art; // 중립, 내 편, 상대 편
    private readonly LineRenderer[] arcs = new LineRenderer[Watchtower.COUNT];
    private bool wasOpen;
    private int lastOwner = Watchtower.NONE;

    // 연결 길이 처음 열렸을 때, 감시탑을 얻거나 잃었을 때 알려 준다.
    private void Notice()
    {
        if (Spectator.Active || UIManager.I == null) return;
        bool open = RoadPath.CrossOpen("Player");
        if (open && !wasOpen)
        {
            UIManager.I.ShowToast(TouchInput.Active ? "연결 길이 열렸습니다. 감시탑 단추로 병력을 보낼 수 있습니다" : $"연결 길이 열렸습니다. {Hotkeys.Name(Hotkeys.Act.Tower)} 키로 감시탑에 보낼 수 있습니다");
            Signals.Raise(Signals.Kind.Command, Watchtower.At(0));
        }
        wasOpen = open;
        int owner = Watchtower.Owner[0];
        if (owner == lastOwner) return;
        if (owner == 0) { UIManager.I.ShowToast("감시탑을 차지했습니다"); Signals.Raise(Signals.Kind.Capture, Watchtower.At(0)); }
        else if (lastOwner == 0) { UIManager.I.ShowToast("감시탑을 빼앗겼습니다"); Signals.Raise(Signals.Kind.Alert, Watchtower.At(0)); }
        lastOwner = owner;
    }

    private static Sprite[] Load(string name)
    {
        var texture = Resources.Load<Texture2D>("LTArt/Buildings/" + name);
        if (texture == null) return null;
        int frames = Mathf.Max(1, texture.width / texture.height), side = texture.width / frames;
        var made = new Sprite[frames];
        for (int i = 0; i < frames; i++)
            made[i] = Sprite.Create(texture, new Rect(i * side, 0, side, texture.height), new Vector2(0.5f, 0.5f), side / ART_SIZE);
        return made;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[Watchtowers]", typeof(WatchtowerView));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Build()
    {
        var neutral = Load("Watchtower_idle");
        art = new[] { neutral, Load("WatchtowerBlue_idle") ?? neutral, Load("WatchtowerRed_idle") ?? neutral };
        for (int i = 0; i < Watchtower.COUNT; i++)
        {
            if (neutral != null)
            {
                var picture = new GameObject("Tower", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                picture.transform.SetParent(transform, false);
                picture.transform.position = Watchtower.At(i);
                picture.sortingOrder = 0; // 병력(1)이 탑 앞에 보인다
                towers[i] = picture;
            }
            var ring = new GameObject("Watchtower", typeof(LineRenderer)).GetComponent<LineRenderer>();
            ring.transform.SetParent(transform, false);
            ring.material = new Material(Shader.Find("Sprites/Default"));
            ring.loop = true;
            ring.positionCount = POINTS;
            ring.startWidth = ring.endWidth = 0.22f;
            ring.sortingOrder = 2;
            for (int p = 0; p < POINTS; p++)
            {
                float a = p * Mathf.PI * 2f / POINTS;
                ring.SetPosition(p, Watchtower.At(i) + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Watchtower.RADIUS);
            }
            rings[i] = ring;

            var arc = new GameObject("Capture", typeof(LineRenderer)).GetComponent<LineRenderer>();
            arc.transform.SetParent(transform, false);
            arc.material = ring.material;
            arc.startWidth = arc.endWidth = 0.5f;
            arc.sortingOrder = 3;
            arc.positionCount = 0;
            arcs[i] = arc;

            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(ring.transform, false);
            label.transform.position = Watchtower.At(i);
            if (Ltk.Font != null) label.font = Ltk.Font;
            label.fontSize = 8f;
            label.alignment = TextAlignmentOptions.Center;
            label.GetComponent<MeshRenderer>().sortingOrder = 100;
            label.rectTransform.sizeDelta = new Vector2(10f, 3f);
            labels[i] = label;
        }
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || Ltk.Font == null || Camera.main == null) return;
        if (rings[0] == null) Build();
        Notice();
        for (int i = 0; i < Watchtower.COUNT; i++)
        {
            // 안개 속에서 바뀐 주인은 다시 볼 때까지 알 수 없다.
            if (!FogView.Active || FogOfWar.Sees("Player", Watchtower.At(i))) seenOwner[i] = Watchtower.Owner[i];
            int owner = seenOwner[i];
            Color color = owner == 0 ? BLUE : owner == 1 ? RED : NEUTRAL;
            rings[i].startColor = rings[i].endColor = color;
            // 색을 구분하기 어려워도 알 수 있게 주인을 글자로도 쓴다.
            string text = owner == 0 ? (Versus.Watching ? "감시탑 (방장)" : Spectator.Active ? $"감시탑 ({Faction(0)})" : "감시탑 (우리)") : owner == 1 ? (Versus.Watching ? "감시탑 (참가자)" : Spectator.Active ? $"감시탑 ({Faction(1)})" : "감시탑 (상대)") : "감시탑";
            bool visible = !FogView.Active || FogOfWar.Sees("Player", Watchtower.At(i));
            if (visible && Watchtower.Progress(i) > 0f) text += $" {Mathf.RoundToInt(Watchtower.Progress(i) * 100f)}%";
            if (!Spectator.Active && !RoadPath.CrossOpen("Player")) text += "\n<size=70%>중앙 거점 필요</size>";
            labels[i].text = text;
            // 차지하는 중이면 테두리 안쪽 선이 그만큼 차오른다.
            float filled = visible ? Watchtower.Progress(i) : 0f;
            int points = filled > 0f ? 2 + Mathf.RoundToInt(filled * (POINTS - 2)) : 0;
            arcs[i].positionCount = points;
            arcs[i].startColor = arcs[i].endColor = Watchtower.Claimant(i) == 0 ? BLUE : RED;
            for (int p = 0; p < points; p++)
            {
                float a = Mathf.PI * 0.5f - p * filled * Mathf.PI * 2f / (points - 1);
                arcs[i].SetPosition(p, Watchtower.At(i) + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (Watchtower.RADIUS - 0.3f));
            }
            labels[i].color = color;
            labels[i].transform.rotation = Camera.main.transform.rotation;
            if (towers[i] != null)
            {
                var strip = art[owner + 1];
                towers[i].sprite = strip[(int)(Time.time / FRAME_TIME) % strip.Length];
                towers[i].transform.rotation = Camera.main.transform.rotation;
            }
            // 그림이 있으면 이름표는 화면에서 그림 아래에 둔다.
            labels[i].transform.position = Watchtower.At(i) - (towers[i] != null ? Camera.main.transform.up * 2.6f : Vector3.zero);
        }
    }

    // 관전에서는 화면 위치가 아니라 진영 이름으로 부른다. 같은 종족끼리면 팀 색을 붙인다.
    private static string Faction(int team)
    {
        string color = team == 0 ? "파랑" : TeamColors.ColorBlind ? "주황" : "빨강";
        var game = GameManager.I;
        if (LaneMap.Team || game == null) return color + " 팀";
        var race = team == 0 ? game.playerRace : game.enemyRace;
        string name = Modes.RaceName((int)race);
        return game.playerRace == game.enemyRace ? color + " " + name : name;
    }
}
