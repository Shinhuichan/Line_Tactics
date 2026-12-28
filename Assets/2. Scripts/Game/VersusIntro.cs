using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 대전을 시작할 때 양쪽의 프로필 아이콘이 부딪치고, 로딩이 끝나면 경기가 시작된다. 그동안 시간은 멈춘다.
public class VersusIntro : MonoBehaviour
{
    private const float HIT = 0.6f, LENGTH = 3f;

    public static bool Holding { get; private set; }
    // 사람이 앉은 자리의 아이콘 id (team, 팀원 여부). 없으면 그 종족의 군주.
    public static System.Func<string, bool, string> Icon;

    // 다른 PC를 기다려야 하면 true를 돌려준다(멀티). 연출이 끝나도 그동안 화면을 붙잡는다.
    public static System.Func<bool> Wait;

    private float time;
    private bool built;
    private int waited;
    private RectTransform left, right, flash, bar, stage;
    private TextMeshProUGUI versus;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook() => Holding = false;

    public static void Show()
    {
        if (Protect.Active || Practice.Active || Replay.Playing || Lab.Active) return;
        Holding = true;
        new GameObject("[VersusIntro]", typeof(VersusIntro));
    }

    private void OnDestroy() => Holding = false;

    // 다른 코드가 배속을 다시 넣어도 여기서 마지막에 멈춘다.
    private void LateUpdate()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || Ltk.Font == null) { Finish(); return; }
        // 2대2는 팀원의 종족이 정해지도록 한 프레임 기다렸다가 만든다.
        if (!built && LaneMap.Team && waited++ < 1) { Time.timeScale = 0f; return; }
        if (!built) Build();
        float before = time;
        time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (before < HIT && time >= HIT) Feedback.Clash();
        if (time >= LENGTH && !(Wait?.Invoke() ?? false)) { Finish(); return; }
        Time.timeScale = 0f;

        float run = Mathf.Clamp01(time / HIT), after = Mathf.Max(0f, time - HIT);
        float rebound = time < HIT ? 0f : Mathf.Exp(-after * 5f) * Mathf.Cos(after * 14f);
        // 가속하며 달려와 부딪친 뒤 튕겨 물러난다.
        float away = time < HIT ? Mathf.Lerp(1000f, 0f, run * run) : 190f * (1f - rebound);
        left.anchoredPosition = new Vector2(-190f - away, 0f);
        right.anchoredPosition = new Vector2(190f + away, 0f);
        float shake = time < HIT ? 0f : Mathf.Max(0f, 0.35f - after) * 60f;
        stage.anchoredPosition = new Vector2(Mathf.Sin(time * 90f), Mathf.Cos(time * 73f)) * shake;
        flash.gameObject.SetActive(time >= HIT && after < 0.3f);
        flash.localScale = Vector3.one * (0.4f + after * 8f);
        versus.gameObject.SetActive(time >= HIT + 0.1f);
        bar.sizeDelta = new Vector2(600f * Mathf.Clamp01(time / LENGTH), 20f);
    }

    private void Finish()
    {
        if (GameManager.I != null && !GameManager.I.IsGameOver && GameManager.I.isGameStarted) Time.timeScale = Arena.Running ? Arena.Speed : 1f;
        Holding = false;
        Destroy(gameObject);
    }

    private void Build()
    {
        built = true;
        var canvas = Ltk.Canvas(transform, "LtkVersus", 600);
        var back = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color32(36, 34, 44, 245), false);
        var all = back.rectTransform;
        all.anchorMin = Vector2.zero;
        all.anchorMax = Vector2.one;
        all.offsetMin = all.offsetMax = Vector2.zero;
        back.raycastTarget = true; // 아래의 단추가 눌리지 않게

        stage = Centered(canvas.transform, 0f, 0f);
        var burst = Ltk.Box(stage, 0f, 0f, 220f, 220f, new Color(1f, 0.93f, 0.6f, 0.8f));
        flash = Middle(burst.rectTransform, 0f, 0f);
        left = Side(0, "Player");
        right = Side(1, "Enemy");
        versus = Ltk.Text(stage, 0f, 0f, 200f, 120f, "VS", 80f, Ltk.Gold, TextAlignmentOptions.Center);
        versus.fontSize = versus.fontSizeMax = 80f;
        Middle(versus.rectTransform, 0f, 0f);

        var track = Ltk.Box(stage, 0f, 0f, 608f, 28f, Ltk.Shade);
        Middle(track.rectTransform, 0f, -380f);
        bar = Ltk.Box(track.transform, 4f, 4f, 0f, 20f, Ltk.Gold, false).rectTransform;
        var note = Ltk.Text(stage, 0f, 0f, 600f, 40f, "전장으로 가는 중", 24f, Ltk.Cream, TextAlignmentOptions.Center);
        Middle(note.rectTransform, 0f, -430f);
    }

    private static RectTransform Middle(RectTransform rect, float x, float y)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    private static RectTransform Centered(Transform parent, float x, float y) => Middle(Ltk.Area(parent, 0f, 0f, 0f, 0f), x, y);

    // 한 편의 아이콘들. 팀전은 위아래로 둘.
    private RectTransform Side(int team, string tag)
    {
        var group = Centered(stage, 0f, 0f);
        var seats = new List<bool> { false };
        if (LaneMap.Team && TeamMate.Of(tag) != null) seats.Add(true);
        float size = seats.Count > 1 ? 240f : 320f;
        for (int i = 0; i < seats.Count; i++)
        {
            bool mate = seats[i];
            var mated = mate ? TeamMate.Of(tag) : null;
            var race = mated != null ? mated.Race : team == 0 ? GameManager.I.playerRace : GameManager.I.enemyRace;
            string id = Icon?.Invoke(tag, mate);
            // 화면 앞의 사람은 자기 프로필, 나머지는 그 종족의 군주
            if (string.IsNullOrEmpty(id)) id = team == 0 && !mate && !Arena.Enabled && !Versus.Onlooker ? Profile.Current : Profile.Lord(race);

            float y = seats.Count > 1 ? (LaneMap.Top(tag, mate) ? 165f : -165f) : 20f; // 전장의 위·아래와 같게
            var color = team == 0 ? new Color32(70, 130, 230, 255) : TeamColors.ColorBlind ? new Color32(240, 140, 40, 255) : new Color32(220, 70, 60, 255);
            var frame = Ltk.Box(group, 0f, 0f, size + 24f, size + 24f, color);
            Middle(frame.rectTransform, 0f, y);
            ProfileUI.Picture(frame.transform, 12f, 12f, size, id);
            var name = Ltk.Text(group, 0f, 0f, 420f, 44f, Sides.Name(team, mate), 30f, Ltk.Cream, TextAlignmentOptions.Center);
            Middle(name.rectTransform, 0f, y - size / 2f - 38f);
        }
        return group;
    }
}
