using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 튜토리얼의 화면: 왼쪽 아래 군주의 말풍선과 선택지, 눌러야 할 곳을 가리키는 화살표와 반짝임.
public class TutorialUI : MonoBehaviour
{
    private Canvas canvas;
    private GameObject panel;
    private RectTransform arrow, frame;
    private string drawn = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[TutorialUI]", typeof(TutorialUI));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void LateUpdate()
    {
        var t = Practice.I;
        var game = GameManager.I;
        bool on = Practice.Active && t != null && t.Topics != null && game != null && game.isGameStarted && !game.IsGameOver &&
                  !GameSettings.MenuOpen && !GameSettings.WindowOpen && Ltk.Font != null; // 업그레이드 창 위에 겹치지 않게
        if (canvas == null)
        {
            if (!on) return;
            canvas = Ltk.Canvas(transform, "LtkTutorial", 350);
            BuildArrow();
        }
        canvas.enabled = on;
        if (!on) return;
        string key = $"{t.State}|{t.TopicIndex}|{t.StepIndex}|{string.Join("", t.Picked.Select(p => p ? 1 : 0))}";
        if (key != drawn) { drawn = key; Draw(t); }
        Point(t);
    }

    private void Draw(Practice t)
    {
        if (panel != null) Destroy(panel);
        var area = Ltk.Area(canvas.transform, 0f, 0f, 760f, 600f);
        area.anchorMin = area.anchorMax = area.pivot = Vector2.zero;
        area.anchoredPosition = new Vector2(200f, 320f); // 왼쪽 아래 단추 줄 위
        panel = area.gameObject;
        panel.transform.SetAsFirstSibling(); // 화살표가 위에 보인다
        UnitRace race = GameManager.I.playerRace;

        if (t.State == Practice.Phase.Menu)
        {
            // 장을 시작할 때: 주제 목록
            float tall = 190f + t.Topics.Length * 58f;
            var box = Bubble(area, race, 600f - tall, tall);
            Ltk.Text(box, 20f, 12f, 520f, 40f, Practice.Name, 36f, Ltk.Ink);
            Ltk.Text(box, 20f, 56f, 520f, 30f, "오늘 배울 이야기야. 어떻게 들려줄까?", 24f, Ltk.Purple);
            for (int i = 0; i < t.Topics.Length; i++)
            {
                int index = i;
                Ltk.Button(box, 20f, 96f + i * 58f, 520f, 50f, t.Topics[i].name + (t.Picked[i] ? "  (듣기)" : "  (건너뛰기)"),
                           t.Picked[i] ? Ltk.Card : Ltk.Shade, Ltk.Ink, () => { t.Toggle(index); }, 24f);
            }
            float y = 108f + t.Topics.Length * 58f;
            Ltk.Button(box, 20f, y, 255f, 62f, "하나씩 물어봐 줘", Ltk.Gold, Ltk.Ink, () => t.Open(true), 24f);
            Ltk.Button(box, 285f, y, 255f, 62f, "체크한 것만 들려줘", Ltk.Card, Ltk.Ink, () => t.Open(false), 24f);
            return;
        }

        var step = t.NowStep;
        var bubble = Bubble(area, race, 360f, 240f);
        string line = t.State == Practice.Phase.Ask ? t.Now.ask : t.State == Practice.Phase.Gist ? t.Now.gist + " 더 들어 볼래?" :
                      t.State == Practice.Phase.Praise ? (step?.mark == "work" || step?.mark == "outpost" ? "다 지었어! 잘했어!" : "잘했어!") : step?.text ?? "";
        Ltk.Text(bubble, 20f, 10f, 520f, 28f, $"{Protect.MonarchName(race)} · {t.Now?.name}", 20f, Ltk.Purple);
        var words = Ltk.Text(bubble, 20f, 42f, 520f, 116f, line, 24f, Ltk.Ink, TextAlignmentOptions.TopLeft);
        words.textWrappingMode = TextWrappingModes.Normal;

        if (t.State == Practice.Phase.Ask)
        {
            Ltk.Button(bubble, 16f, 168f, 190f, 58f, "응, 알려 줘", Ltk.Gold, Ltk.Ink, t.Yes, 24f);
            Ltk.Button(bubble, 212f, 168f, 130f, 58f, "이건 알아", Ltk.Card, Ltk.Ink, t.Know, 24f);
            Ltk.Button(bubble, 348f, 168f, 196f, 58f, "무슨 얘긴지만", Ltk.Card, Ltk.Ink, t.Gist, 24f);
        }
        else if (t.State == Practice.Phase.Gist)
        {
            Ltk.Button(bubble, 16f, 168f, 260f, 58f, "응, 알려 줘", Ltk.Gold, Ltk.Ink, t.Yes, 24f);
            Ltk.Button(bubble, 284f, 168f, 260f, 58f, "이건 알아", Ltk.Card, Ltk.Ink, t.Know, 24f);
        }
        else if (t.State == Practice.Phase.Praise || step?.done == null)
            Ltk.Button(bubble, 360f, 168f, 184f, 58f, "다음", Ltk.Gold, Ltk.Ink, t.Next, 24f);
        else
        {
            Ltk.Text(bubble, 200f, 178f, 340f, 36f, "직접 해 보자!", 24f, Ltk.Orange, TextAlignmentOptions.Right);
            if (step.mark != "enemy") Ltk.Button(bubble, 16f, 168f, 170f, 58f, "넘어가기", Ltk.Card, Ltk.Ink, t.Skip, 24f);
        }
    }

    // 군주 초상과 말풍선 상자
    private static Transform Bubble(Transform area, UnitRace race, float y, float height)
    {
        ProfileUI.Picture(area, 0f, y + height - 160f, 160f, Profile.Lord(race));
        Ltk.Box(area, 170f, y, 570f, height, Ltk.Ink);
        var box = Ltk.Box(area, 175f, y + 5f, 560f, height - 10f, Ltk.Paper);
        return box.transform;
    }

    // ───────── 화살표 ─────────
    private void BuildArrow()
    {
        frame = Ltk.Area(canvas.transform, 0f, 0f, 10f, 10f);
        frame.anchorMin = frame.anchorMax = Vector2.zero;
        frame.pivot = new Vector2(0.5f, 0.5f);
        foreach (var (min, max, size) in new[]
                 {
                     (new Vector2(0f, 1f), Vector2.one, new Vector2(12f, 6f)), (Vector2.zero, new Vector2(1f, 0f), new Vector2(12f, 6f)),
                     (Vector2.zero, new Vector2(0f, 1f), new Vector2(6f, 12f)), (new Vector2(1f, 0f), Vector2.one, new Vector2(6f, 12f)),
                 })
        {
            var bar = Ltk.Box(frame, 0f, 0f, 0f, 0f, Ltk.Gold, false);
            bar.raycastTarget = false;
            var r = bar.rectTransform;
            r.anchorMin = min;
            r.anchorMax = max;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = size;
        }
        arrow = Ltk.Area(canvas.transform, 0f, 0f, 90f, 100f);
        arrow.anchorMin = arrow.anchorMax = Vector2.zero;
        arrow.pivot = new Vector2(0.5f, 0f);
        var picture = Ltk.Area(arrow, 0f, 0f, 90f, 100f).gameObject.AddComponent<RawImage>();
        picture.texture = Down();
        picture.raycastTarget = false;
    }

    // 아래를 가리키는 노란 화살표(어두운 테두리)
    private static Texture2D Down()
    {
        const int w = 45, h = 50;
        bool Inside(int x, int y) => y >= 24 ? Mathf.Abs(x - 22) <= 8 && y <= 47 : y >= 2 && Mathf.Abs(x - 22) <= y - 2;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool fill = Inside(x, y);
                bool edge = !fill && (Inside(x - 2, y) || Inside(x + 2, y) || Inside(x, y - 2) || Inside(x, y + 2));
                texture.SetPixel(x, y, fill ? Ltk.Gold : edge ? Ltk.Ink : Color.clear);
            }
        texture.Apply();
        return texture;
    }

    private void Point(Practice t)
    {
        string mark = t.State == Practice.Phase.Say ? t.NowStep?.mark : null;
        bool found = Find(mark, t, out Vector2 at, out Vector2 size);
        arrow.gameObject.SetActive(found);
        frame.gameObject.SetActive(found && size.x > 0f);
        if (!found) return;
        float scale = canvas.scaleFactor;
        float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 18f * scale;
        arrow.position = new Vector3(at.x, at.y + size.y * 0.5f + bob, 0f);
        if (size.x <= 0f) return;
        frame.position = new Vector3(at.x, at.y, 0f);
        float pulse = 1.04f + Mathf.Sin(Time.unscaledTime * 6f) * 0.04f;
        frame.sizeDelta = size / Mathf.Max(0.01f, scale) * pulse;
    }

    // 가리킬 곳의 화면 좌표. 단추는 크기도 돌려준다.
    private static bool Find(string mark, Practice t, out Vector2 at, out Vector2 size)
    {
        at = size = Vector2.zero;
        if (mark == null) return false;
        Vector3? world = null;
        if (mark == "home") world = Practice.Home("Player")?.transform.position;
        else if (mark == "enemy") world = Practice.Home("Enemy")?.transform.position;
        else if (mark == "foe") world = t.FoeAt;
        // 일꾼 배정: 먼저 대기 줄을 가리키고, 일꾼을 집으면 놓을 곳(본진)을 가리킨다.
        else if (mark == "post" && SquadPanel.HoldingWorker) world = Practice.Home("Player")?.transform.position;
        else if (mark == "hold")
        {
            var home = Practice.Home("Player");
            if (home != null && Camera.main != null) world = home.transform.position + Camera.main.transform.up * 5.8f;
        }
        // 거점 건설: 단추를 누른 뒤에는 지도에 뜬 '건설하기' 자리를 가리킨다.
        else if (mark == "outpost" && ConstructionManager.Picking && ConstructionManager.I != null)
        {
            var list = ConstructionManager.I.Choices();
            if (list.Count > 0) world = list[0].at;
        }
        if (world.HasValue && Camera.main != null)
        {
            Vector3 screen = Camera.main.WorldToScreenPoint(world.Value);
            at = new Vector2(Mathf.Clamp(screen.x, 60f, Screen.width - 60f), Mathf.Clamp(screen.y + 30f, 60f, Screen.height - 140f));
            return true;
        }
        var target = Button(mark);
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        at = (corners[0] + corners[2]) * 0.5f;
        size = corners[2] - corners[0];
        return true;
    }

    private static RectTransform Button(string mark)
    {
        if (mark == "worker" || mark == "soldier")
        {
            var wanted = mark == "worker" ? Practice.Worker() : Practice.Soldier();
            foreach (var b in FindObjectsByType<UnitSpawnButton>(FindObjectsSortMode.None))
                if (wanted != null && SpawnManager.I.GetUnitData(b.unitIndex) == wanted) return (RectTransform)b.transform;
            return null;
        }
        string name = mark == "pop" ? "PopulationBox" : mark == "queue" ? "QueueBar" : mark == "squad" ? "SquadPanel" : mark == "post" ? "Reserve" :
                      mark == "advance" ? "Btn_Advance" : mark == "retreat" ? "Btn_Retreat" : mark == "lane" ? "LaneRow" :
                      mark == "work" ? "LtkRoadWork" : mark == "outpost" ? "Btn_Outpost" : mark == "upgrade" ? "Btn_Upgrade" : null;
        var found = name == null ? null : GameObject.Find(name);
        return found != null ? found.transform as RectTransform : null;
    }
}
