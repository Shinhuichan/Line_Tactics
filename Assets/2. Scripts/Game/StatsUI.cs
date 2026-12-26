using System.Linq;
using TMPro;
using UnityEngine;

// 로비의 기록실 창: 종족별 요약, 유닛별 기록, 최근 경기.
public class StatsUI : MonoBehaviour
{
    private static readonly string[] TABS = { "종족 요약", "유닛 기록", "최근 경기", "업적" };
    private static readonly string[] WHO = { "1대1 전체", "직접 조작", "봇", "2대2" };
    private RectTransform root;
    private int tab, who;
    private string note = "";
    private bool confirming;

    public bool Open => root != null;

    public void Show(Canvas canvas)
    {
        Close();
        GameSettings.MenuOpen = true;
        var dim = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color(0.08f, 0.07f, 0.1f, 0.75f), false);
        root = (RectTransform)dim.transform;
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = root.sizeDelta = Vector2.zero;

        var window = (RectTransform)Ltk.Box(root, 0f, 0f, 1400f, 900f, Ltk.Paper).transform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        Ltk.Text(window, 30f, 18f, 220f, 50f, "기록실", 36f, Ltk.Ink);
        for (int i = 0; i < TABS.Length; i++)
        {
            int value = i;
            Ltk.Button(window, 260f + i * 140f, 20f, 132f, 50f, TABS[i], tab == i ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { tab = value; confirming = false; Show(canvas); }, 22f);
        }
        if (tab < 2)
            for (int i = 0; i < WHO.Length; i++)
            {
                int value = i;
                Ltk.Button(window, 826f + i * 105f, 20f, 100f, 50f, WHO[i], who == i ? Ltk.Gold : Ltk.Shade, Ltk.Ink, () => { who = value; Show(canvas); }, 19f);
            }
        Ltk.Button(window, 1250f, 20f, 120f, 50f, "닫기", Ltk.Card, Ltk.Ink, Hide);

        var data = StatsDatabase.Load();
        if (tab == 3) Medals(window, canvas);
        else if (tab == 2) Matches(window, data);
        else
        {
            string control = who == 0 ? null : who == 1 ? StatsDatabase.PLAYED : who == 2 ? StatsDatabase.BOT : StatsDatabase.TEAM;
            string[] races = { "휴머닉", "데모닉", "엔젤릭" };
            Color[] colors = { Ltk.Blue, Ltk.Red, Ltk.Orange };
            for (int r = 0; r < 3; r++)
            {
                float x = 30f + r * 453f;
                var head = Ltk.Box(window, x, 88f, 440f, 44f, colors[r]);
                Ltk.Text(head.transform, 8f, 5f, 424f, 34f, races[r], 24f, Ltk.Cream, TextAlignmentOptions.Center);
                var total = StatsDatabase.Total(data, races[r], control);
                var card = Ltk.Box(window, x, 138f, 440f, 640f, Ltk.Card).transform;
                if (total.games == 0) Ltk.Text(card, 10f, 280f, 420f, 40f, "아직 기록이 없습니다", 24f, Ltk.Purple, TextAlignmentOptions.Center);
                else if (tab == 0) Summary(card, total, data, control);
                else Units(card, total);
            }
        }

        Ltk.Button(window, 30f, 798f, 240f, 46f, "CSV로 내보내기", Ltk.Card, Ltk.Ink, () =>
        {
            string folder = StatsDatabase.Export();
            note = folder != null ? "저장한 곳: " + folder : "저장하지 못했습니다. 열어 둔 CSV 파일을 닫아 주세요.";
            Show(canvas);
        }, 22f);
        Ltk.Button(window, 290f, 798f, 200f, 46f, "폴더 열기", Ltk.Card, Ltk.Ink,
                   () => Application.OpenURL(new System.Uri(StatsDatabase.Folder).AbsoluteUri), 22f);
        if (tab == 3) // 업적 탭에서는 업적만 되돌린다
            Ltk.Button(window, 1110f, 798f, 260f, 46f, confirming ? "한 번 더 누르면 지움" : "업적 초기화", confirming ? Ltk.Red : Ltk.Shade,
                       confirming ? Ltk.Cream : Ltk.Ink, () =>
            {
                if (confirming) { Achievements.Reset(); note = "업적을 처음으로 되돌렸습니다."; }
                confirming = !confirming;
                Show(canvas);
            }, 22f);
        else Ltk.Button(window, 1110f, 798f, 260f, 46f, confirming ? "한 번 더 누르면 새로 시작" : "새로 기록하기", confirming ? Ltk.Red : Ltk.Shade,
                   confirming ? Ltk.Cream : Ltk.Ink, () =>
        {
            if (confirming) { StatsDatabase.Archive(); note = "이전 기록은 날짜가 붙은 파일로 남겼습니다."; }
            confirming = !confirming;
            Show(canvas);
        }, 22f);
        if (Replay.Available)
            Ltk.Button(window, 770f, 798f, 320f, 46f, $"지난 경기 다시 보기 ({(int)(Replay.Length / 60f)}:{(int)(Replay.Length % 60f):00})", Ltk.Card, Ltk.Ink,
                       () => { Close(); Replay.Play(); }, 22f);
        Ltk.Button(window, 500f, 798f, 250f, 46f, "경기 상세 기록", Ltk.Card, Ltk.Ink, () =>
        {
            System.IO.Directory.CreateDirectory(MatchExport.Folder);
            note = "경기마다 저장: " + MatchExport.Folder;
            GUIUtility.systemCopyBuffer = MatchExport.Folder;
            if (!Application.isMobilePlatform) Application.OpenURL(new System.Uri(MatchExport.Folder).AbsoluteUri);
            Show(canvas);
        }, 22f);
        // 안내 글은 아래 단추 줄과 겹치지 않게 그 밑의 한 줄에 둔다.
        if (note.Length > 0) Ltk.Text(window, 30f, 854f, 1340f, 34f, note, 20f, Ltk.Ink, TextAlignmentOptions.Center);
    }

    public void Hide()
    {
        confirming = false;
        Close();
    }

    private void Close()
    {
        if (root == null) return;
        Destroy(root.gameObject);
        root = null;
        GameSettings.MenuOpen = false;
    }

    private static void Row(Transform card, float y, string name, string value)
    {
        Ltk.Text(card, 18f, y, 220f, 32f, name, 24f, Ltk.Ink);
        Ltk.Text(card, 222f, y, 200f, 32f, value, 24f, Ltk.Ink, TextAlignmentOptions.Right);
    }

    // 판당 평균. 작은 값은 소수 첫째 자리까지 보인다.
    private static string PerGame(long total, int games)
    {
        double value = games > 0 ? (double)total / games : 0;
        return value >= 100 ? $"{value:N0}" : $"{value:0.#}";
    }

    private static void Summary(Transform card, StatsDatabase.RaceRow t, StatsDatabase.Data data, string control)
    {
        long average = t.seconds / t.games;
        string[,] rows =
        {
            { "전적", $"{t.wins}승 {t.losses}패 ({Mathf.RoundToInt(100f * t.wins / t.games)}%)" },
            { "평균 경기 시간", $"{average / 60:00}:{average % 60:00}" },
            { "획득한 철", PerGame(t.iron, t.games) },
            { "획득한 기름", PerGame(t.oil, t.games) },
            { "생산한 병력", PerGame(t.army, t.games) },
            { "생산한 일꾼", PerGame(t.workers, t.games) },
            { "처치한 유닛", PerGame(t.kills, t.games) },
            { "사망한 병력", PerGame(t.lostArmy, t.games) },
            { "사망한 일꾼", PerGame(t.lostWorkers, t.games) },
            { "가한 피해", PerGame(t.damage, t.games) },
            { "지은 거점", PerGame(t.outpostsBuilt, t.games) },
            { "잃은 거점", PerGame(t.outpostsLost, t.games) },
            { "판별 최대 병력", t.peakGames > 0 ? PerGame(t.peakSum, t.peakGames) : "-" },
        };
        for (int i = 0; i < rows.GetLength(0); i++) Row(card, 10f + i * 40f, rows[i, 0], rows[i, 1]);
        Ltk.Text(card, 18f, 524f, 404f, 24f, "전적과 상대별 승패를 뺀 수치는 판당 평균", 17f, Ltk.Purple);

        // 내 편으로 뛴 최근 경기에서 상대 종족별 승패
        Ltk.Text(card, 18f, 546f, 400f, 30f, "상대 종족별 (최근 경기)", 24f, Ltk.Purple);
        var line = new System.Text.StringBuilder();
        foreach (var enemy in new[] { "휴머닉", "데모닉", "엔젤릭" })
        {
            StatsDatabase.Against(data, t.race, control, enemy, out int wins, out int losses);
            line.Append($"{enemy} {wins}-{losses}   ");
        }
        Ltk.Text(card, 18f, 586f, 404f, 34f, line.ToString(), 24f, Ltk.Ink);
    }

    private static void Units(Transform card, StatsDatabase.RaceRow t)
    {
        Ltk.Text(card, 18f, 8f, 180f, 30f, "내 유닛 (판당)", 24f, Ltk.Purple);
        Ltk.Text(card, 200f, 8f, 100f, 30f, "생산", 24f, Ltk.Purple, TextAlignmentOptions.Right);
        Ltk.Text(card, 320f, 8f, 100f, 30f, "사망", 24f, Ltk.Purple, TextAlignmentOptions.Right);
        float y = 44f;
        foreach (var u in t.units.Where(u => u.produced > 0 || u.died > 0).OrderByDescending(u => u.produced).Take(10))
        {
            Ltk.Text(card, 18f, y, 180f, 30f, u.name, 24f, Ltk.Ink);
            Ltk.Text(card, 200f, y, 100f, 30f, PerGame(u.produced, t.games), 24f, Ltk.Ink, TextAlignmentOptions.Right);
            Ltk.Text(card, 320f, y, 100f, 30f, PerGame(u.died, t.games), 24f, Ltk.Ink, TextAlignmentOptions.Right);
            y += 34f;
        }
        Ltk.Text(card, 18f, 396f, 400f, 30f, "많이 처치한 상대 유닛 (판당)", 24f, Ltk.Purple);
        y = 432f;
        foreach (var u in t.units.Where(u => u.defeated > 0).OrderByDescending(u => u.defeated).Take(6))
        {
            Row(card, y, u.name, PerGame(u.defeated, t.games));
            y += 34f;
        }
    }

    private static bool hardMedals; // 업적 탭의 둘째 쪽(도전 업적)

    private void Medals(Transform window, Canvas canvas)
    {
        Achievements.Sync();
        Ltk.Text(window, 30f, 90f, 260f, 34f, $"업적 {Achievements.Count} / {Achievements.All.Length}", 24f, Ltk.Purple);
        for (int p = 0; p < 2; p++)
        {
            bool second = p == 1;
            Ltk.Button(window, 300f + p * 186f, 84f, 176f, 40f, second ? "도전 업적" : "기본 업적", hardMedals == second ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { hardMedals = second; Show(canvas); }, 22f);
        }
        Ltk.Text(window, 690f, 90f, 690f, 34f, Records.Summary(), 20f, Ltk.Ink, TextAlignmentOptions.Right);
        int first = hardMedals ? Achievements.BASIC : 0;
        int shown = (hardMedals ? Achievements.All.Length : Achievements.BASIC) - first;
        for (int i = 0; i < shown; i++)
        {
            var e = Achievements.All[first + i];
            bool done = Achievements.Has(e.id);
            // 두 줄 세로로: 왼쪽을 채우고 오른쪽으로 넘어간다.
            int half = (shown + 1) / 2;
            var line = Ltk.Box(window, 20f + (i / half) * 685f, 128f + (i % half) * 50f, 675f, 46f, done ? Ltk.Gold : Ltk.Shade).transform;
            Ltk.Text(line, 14f, 5f, 180f, 36f, e.name, 22f, Ltk.Ink);
            Ltk.Text(line, 200f, 2f, 375f, 42f, e.how, 19f, Ltk.Ink).textWrappingMode = TextWrappingModes.Normal;
            Ltk.Text(line, 580f, 5f, 82f, 36f, done ? "달성" : "-", 20f, Ltk.Ink, TextAlignmentOptions.Right);
        }
    }

    private static void Matches(Transform window, StatsDatabase.Data data)
    {
        float[] x = { 30f, 270f, 370f, 620f, 870f, 1000f, 1120f, 1240f };
        string[] head = { "날짜", "난이도", "파랑", "빨강", "결과", "시간", "처치", "손실" };
        for (int i = 0; i < head.Length; i++) Ltk.Text(window, x[i], 90f, 230f, 30f, head[i], 24f, Ltk.Purple);
        if (data.matches.Count == 0) { Ltk.Text(window, 30f, 380f, 1340f, 40f, "아직 기록이 없습니다", 24f, Ltk.Ink, TextAlignmentOptions.Center); return; }
        int row = 0;
        for (int i = data.matches.Count - 1; i >= 0 && row < 17; i--, row++)
        {
            var m = data.matches[i];
            var line = Ltk.Box(window, 20f, 126f + row * 39f, 1360f, 36f, row % 2 == 0 ? Ltk.Card : Ltk.Shade).transform;
            string[] cells = { m.when, m.difficulty, $"{m.mine.race} ({m.mine.control})", $"{m.enemy.race} ({m.enemy.control})", m.mine.won ? "승리" : "패배",
                               $"{m.seconds / 60:00}:{m.seconds % 60:00}", $"{m.mine.kills}", $"{m.mine.lostArmy}" };
            float[] width = { 230f, 95f, 240f, 240f, 110f, 110f, 110f, 110f };
            for (int c = 0; c < cells.Length; c++) Ltk.Text(line, x[c] - 20f, 2f, width[c], 32f, cells[c], 20f, Ltk.Ink);
        }
    }
}
