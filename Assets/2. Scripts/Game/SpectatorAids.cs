using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 관전 편의: 자동 배속(F10), 자동 시야, 지난 장면 다시 가기(F11), 큰일이 벌어진 뒤의 알림 자막.
// 모두 보는 방법만 바꾸며 경기 규칙에는 손대지 않는다. 예고는 하지 않고 이미 벌어진 일만 알린다.
public class SpectatorAids : MonoBehaviour
{
    private const int BIG_FIGHT = 8;       // 맞고 있는 유닛이 이만큼이면 큰 교전
    private const float QUIET = 2.5f, VERY_QUIET = 7f, HANDS = 10f; // 마지막 값: 손으로 바꾼 뒤 자동이 쉬는 시간
    private const string KEY = "lt.watch.skim", SIGHT_KEY = "lt.watch.sight";

    private bool pace, driving, sight;
    private float driven, quietFor, calmFor, paceRest, look;
    private float sightRest, sightHeld, wantedFor;
    private int sightSet = FogView.BOTH, wanted = FogView.BOTH;
    private int told, back;
    private float backAt = -100f;
    private TextMeshProUGUI paceText, sightText;
    private GameObject paceButton;

    public void Build(Transform canvas)
    {
        pace = PlayerPrefs.GetInt(KEY, 0) == 1;
        sight = PlayerPrefs.GetInt(SIGHT_KEY, 0) == 1;
        // 글자 없이 만들면 글자 칸이 생기지 않으므로 처음부터 이름을 넣는다.
        var fast = Ltk.Button(canvas, 0f, 0f, 250f, 44f, "자동 배속", Ltk.Paper, Ltk.Ink, TogglePace, 17f);
        fast.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap; // 켜졌을 때의 긴 글도 한 줄
        Place(fast, -280f);
        paceButton = fast.gameObject;
        paceText = fast.GetComponentInChildren<TextMeshProUGUI>();
        var eyes = Ltk.Button(canvas, 0f, 0f, 200f, 44f, "자동 시야", Ltk.Paper, Ltk.Ink, ToggleSight, 17f);
        eyes.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
        Place(eyes, 420f);
        sightText = eyes.GetComponentInChildren<TextMeshProUGUI>();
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

    private void TogglePace()
    {
        pace = !pace;
        PlayerPrefs.SetInt(KEY, pace ? 1 : 0);
        paceRest = 0f;
        if (!pace) Restore();
        Paint();
    }

    private void ToggleSight()
    {
        sight = !sight;
        PlayerPrefs.SetInt(SIGHT_KEY, sight ? 1 : 0);
        sightRest = wantedFor = 0f;
        sightHeld = 100f;
        sightSet = FogView.Watching;
        if (!sight) FogView.Watching = sightSet = FogView.BOTH; // 끄면 기본(합친 시야)으로
        Paint();
    }

    private void Paint()
    {
        if (paceText != null)
            paceText.text = (!pace ? "자동 배속" : paceRest > 0f ? "자동 배속 잠시 멈춤" : "자동 배속 켜짐") + Hotkeys.Key("F10");
        if (sightText != null) sightText.text = !sight ? "자동 시야" : sightRest > 0f ? "자동 시야 잠시 멈춤" : "자동 시야 켜짐";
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

    private static int Fighting()
    {
        int count = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.RecentlyHit) count++;
        return count;
    }

    // 자동 배속을 끄면 로비에서 고른 배속으로 돌린다.
    private void Restore()
    {
        if (driving && Mathf.Approximately(Time.timeScale, driven)) Time.timeScale = Arena.Speed;
        driving = false;
        quietFor = calmFor = 0f;
    }

    // 큰 교전은 1배, 작은 싸움은 2배, 조용하면 4배, 오래 조용하면 8배. 느려지는 건 바로, 빨라지는 건 한 단계씩.
    private void DrivePace(float passed)
    {
        if (Time.timeScale == 0f) return;
        if (driving && !Mathf.Approximately(Time.timeScale, driven)) { driving = false; paceRest = HANDS; } // 손으로 바꿈
        if (paceRest > 0f) { paceRest -= passed; return; }

        int fight = Fighting();
        quietFor = fight == 0 ? quietFor + passed : 0f;
        float target = fight >= BIG_FIGHT ? 1f : fight > 0 ? 2f : quietFor >= VERY_QUIET ? 8f : quietFor >= QUIET ? 4f : 2f;
        float now = driving ? driven : Time.timeScale;
        if (target > now)
        {
            calmFor += passed;
            if (calmFor < 1f) target = now;
            else { target = Mathf.Min(target, now * 2f); calmFor = 0f; }
        }
        else calmFor = 0f;
        Time.timeScale = driven = target;
        driving = true;
    }

    // 화면에 한 편의 병력만 있으면 그 편의 시야로, 두 편이 만났거나 비었으면 합친 시야.
    private static int SceneSide()
    {
        var view = Camera.main;
        if (view == null) return FogView.BOTH;
        float reach = view.orthographicSize * 1.3f;
        int mine = 0, theirs = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || UnitKinds.IsWorker(u.unitType) || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsFixed(u.unitType)) continue;
            if (((Vector2)(u.transform.position - view.transform.position)).sqrMagnitude > reach * reach) continue;
            if (u.CompareTag("Player")) mine++; else theirs++;
        }
        return mine >= 3 && theirs == 0 ? 0 : theirs >= 3 && mine == 0 ? 1 : FogView.BOTH;
    }

    private void DriveSight(float passed)
    {
        if (FogView.Watching != sightSet) { sightSet = FogView.Watching; sightRest = HANDS; } // F8로 바꿈
        if (sightRest > 0f) { sightRest -= passed; return; }
        int side = SceneSide();
        wantedFor = side == wanted ? wantedFor + passed : 0f;
        wanted = side;
        sightHeld += passed;
        // 화면이 깜박거리지 않게, 같은 장면이 이어지고 지금 시야를 충분히 보여 준 뒤에 바꾼다.
        if (side == sightSet || wantedFor < 1.5f || sightHeld < 6f) return;
        FogView.Watching = sightSet = side;
        sightHeld = 0f;
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null) return;
        bool live = Spectator.Active && game.isGameStarted && !game.IsGameOver;
        bool arena = live && Arena.Enabled && !Versus.Active && !Replay.Playing; // 배속은 봇 대 봇에서만
        if (paceButton != null) paceButton.SetActive(arena);
        if (!Spectator.Active) { Restore(); return; }
        if (GameSettings.MenuOpen) return;

        if (Input.GetKeyDown(KeyCode.F11)) Recall();
        if (arena && Input.GetKeyDown(KeyCode.F10)) TogglePace();

        look += Time.unscaledDeltaTime;
        if (look < 0.25f) return;
        float passed = Mathf.Min(look, 0.5f);
        look = 0f;
        Tell();
        Paint();

        if (arena && pace) DrivePace(passed); else Restore();
        if (live && sight && Time.timeScale > 0f) DriveSight(passed);
    }

    private void OnDisable() => Restore();
}
