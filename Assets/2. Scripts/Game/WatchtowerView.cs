using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// 감시탑의 임시 표시: 둥근 테두리와 이름표. 그림은 그래픽 작업에서 바꿀 수 있다.
public class WatchtowerView : MonoBehaviour
{
    private const int POINTS = 40;
    private static readonly Color NEUTRAL = new Color(0.92f, 0.9f, 0.8f), BLUE = new Color(0.25f, 0.55f, 1f), RED = new Color(1f, 0.3f, 0.25f);

    private readonly LineRenderer[] rings = new LineRenderer[Watchtower.COUNT];
    private readonly TextMeshPro[] labels = new TextMeshPro[Watchtower.COUNT];
    private readonly int[] seenOwner = { Watchtower.NONE, Watchtower.NONE };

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
        for (int i = 0; i < Watchtower.COUNT; i++)
        {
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
        for (int i = 0; i < Watchtower.COUNT; i++)
        {
            // 안개 속에서 바뀐 주인은 다시 볼 때까지 알 수 없다.
            if (!FogView.Active || FogOfWar.Sees("Player", Watchtower.At(i))) seenOwner[i] = Watchtower.Owner[i];
            int owner = seenOwner[i];
            Color color = owner == 0 ? BLUE : owner == 1 ? RED : NEUTRAL;
            rings[i].startColor = rings[i].endColor = color;
            string text = "감시탑";
            bool visible = !FogView.Active || FogOfWar.Sees("Player", Watchtower.At(i));
            if (visible && Watchtower.Progress(i) > 0f) text += $" {Mathf.RoundToInt(Watchtower.Progress(i) * 100f)}%";
            labels[i].text = text;
            labels[i].color = color;
            labels[i].transform.rotation = Camera.main.transform.rotation;
        }
    }
}
