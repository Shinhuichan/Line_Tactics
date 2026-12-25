using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 관전 편의: 조용하면 빨리 감기(F10), 지난 장면 다시 가기(F11), 큰일이 벌어진 뒤의 알림 자막.
// 모두 보는 방법만 바꾸며 경기 규칙에는 손대지 않는다. 예고는 하지 않고 이미 벌어진 일만 알린다.
public class SpectatorAids : MonoBehaviour
{
    private const float CALM = 2.5f;  // 이만큼(실제 초) 조용하면 빨리 감는다
    private const string KEY = "lt.watch.skim";

    private bool skim, boosting;
    private float usual, boosted, quietFor, look;
    private int told, back;
    private float backAt = -100f;
    private TextMeshProUGUI skimLabel;
    private GameObject skimButton;

    public void Build(Transform canvas)
    {
        skim = PlayerPrefs.GetInt(KEY, 0) == 1;
        // 글자 없이 만들면 글자 칸이 생기지 않으므로 처음부터 이름을 넣는다.
        var fast = Ltk.Button(canvas, 0f, 0f, 250f, 44f, "조용하면 빨리", Ltk.Paper, Ltk.Ink, ToggleSkim, 17f);
        fast.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap; // 켜졌을 때의 긴 글도 한 줄
        Place(fast, -280f);
        skimButton = fast.gameObject;
        skimLabel = fast.GetComponentInChildren<TextMeshProUGUI>();
        var past = Ltk.Button(canvas, 0f, 0f, 150f, 44f, "지난 장면" + Hotkeys.Key("F11"), Ltk.Paper, Ltk.Ink, Recall, 17f);
        Place(past, -490f);
        Paint();
    }

    private static void Place(Button button, float x)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x, 46f);
    }

    private void ToggleSkim()
    {
        skim = !skim;
        PlayerPrefs.SetInt(KEY, skim ? 1 : 0);
        if (!skim) Restore();
        Paint();
    }

    private void Paint()
    {
        if (skimLabel != null) skimLabel.text = (skim ? "빨리 감기 켜짐" : "조용하면 빨리") + Hotkeys.Key("F10");
    }

    // 가장 최근 일부터 하나씩 거슬러 올라간다. 6초 안에 다시 누르면 그 앞의 일.
    private void Recall()
    {
        var list = MatchStats.Timeline;
        back = Time.unscaledTime - backAt < 6f ? back + 1 : 0;
        backAt = Time.unscaledTime;
        var found = list.FindAll(m => m.placed);
        if (found.Count == 0) { Spectator.Announce("아직 다시 볼 장면이 없습니다"); return; }
        found.Sort((p, q) => q.at.CompareTo(p.at));
        var moment = found[back % found.Count];
        Spectator.Look(moment.place.x, moment.place.y);
        Spectator.Announce($"{(int)(moment.at / 60f):00}:{(int)(moment.at % 60f):00} {Spectator.SideName(moment.team)} {moment.text}");
    }

    // 큰 방송처럼, 방금 벌어진 큰일을 자막으로 알린다.
    private void Tell()
    {
        var list = MatchStats.Timeline;
        if (list.Count < told) told = 0;
        for (; told < list.Count; told++)
        {
            var m = list[told];
            if (m.text.StartsWith("연구:") || m.text.StartsWith("수비병") || m.text == "거점 건설") continue;
            if (MatchStats.Now - m.at > 30f) continue;
            int cut = m.text.IndexOf(" 교전, ");
            if (cut < 0) { Spectator.Announce($"{Spectator.SideName(m.team)} {m.text}"); continue; }
            // 교전은 편마다 한 줄씩 적히므로 한 자막으로 합친다.
            var words = $"{m.text.Substring(0, cut)} 교전 끝:";
            for (int i = told; i < list.Count && list[i].at == m.at && list[i].text.Contains(" 교전, "); i++, told++)
                words += $"  {Spectator.SideName(list[i].team)} {list[i].text.Substring(list[i].text.IndexOf(", ") + 2)}";
            told--;
            Spectator.Announce(words);
        }
    }

    private static bool Fighting()
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.RecentlyHit) return true;
        return false;
    }

    private void Restore()
    {
        // 그 사이 배속을 손으로 바꿨거나 멈췄으면 그대로 둔다.
        if (boosting && Mathf.Approximately(Time.timeScale, boosted)) Time.timeScale = usual;
        boosting = false;
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null) return;
        bool live = Spectator.Active && game.isGameStarted && !game.IsGameOver;
        bool arena = live && Arena.Enabled && !Versus.Active && !Replay.Playing; // 배속은 봇 대 봇에서만
        if (skimButton != null) skimButton.SetActive(arena);
        if (!Spectator.Active) { Restore(); return; }
        if (GameSettings.MenuOpen) return;

        if (Input.GetKeyDown(KeyCode.F11)) Recall();
        if (arena && Input.GetKeyDown(KeyCode.F10)) ToggleSkim();

        look -= Time.unscaledDeltaTime;
        if (look > 0f) return;
        look = 0.25f;
        Tell();
        Paint();

        if (!arena || !skim || Time.timeScale == 0f) { Restore(); quietFor = 0f; return; }
        if (boosting && !Mathf.Approximately(Time.timeScale, boosted)) { boosting = false; quietFor = 0f; }
        if (Fighting()) { quietFor = 0f; Restore(); return; }
        quietFor += 0.25f;
        if (boosting || quietFor < CALM) return;
        usual = Time.timeScale;
        boosted = Mathf.Min(8f, Mathf.Max(usual * 2f, 4f));
        if (boosted <= usual) return;
        Time.timeScale = boosted;
        boosting = true;
    }

    private void OnDisable() => Restore();
}
