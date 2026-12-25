using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 모드마다 다른 겉모습: 전장의 하늘빛과 바닥 색, 시작 깃발, 큰 공세 알림, 결과 창 옆의 장식.
// 보이는 것만 바꾸고 수치와 승패 규칙은 건드리지 않는다.
public class ModeStage : MonoBehaviour
{
    public enum Look { Day, Dusk, Night, Snow, Dry }

    private const float BANNER = 3.2f;
    private static ModeStage instance;

    private CanvasGroup sky, banner;
    private Image veil;
    private Canvas front;
    private RectTransform card;
    private GameObject badge;
    private readonly List<RectTransform> flakes = new List<RectTransform>();
    private SpriteRenderer[] ground;
    private float shown = -1f, leader, comebackAt;
    private bool greeted;
    private Look last = Look.Day;
    private int ahead;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[ModeStage]", typeof(ModeStage));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Awake() => instance = this;

    private static bool Watching => Arena.Enabled || Versus.Watching;

    private static Look LookNow()
    {
        if (Protect.Active)
        {
            float t = SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
            // 밤이 오기 40초 전부터 노을
            return Protect.Night(t) ? Look.Night : t % (Protect.PHASE * 2f) > Protect.PHASE - 40f ? Look.Dusk : Look.Day;
        }
        if (Modes.Active && Modes.Current == Modes.Kind.Expedition) return StageLook(Modes.Stage);
        if (Modes.Active && Modes.Current == Modes.Kind.Daily)
            return Modes.Rule == Challenge.SKY ? Look.Night : Modes.Rule == Challenge.POOR ? Look.Dry : (Look)(Modes.Today % 2 == 0 ? (int)Look.Dusk : (int)Look.Snow);
        if (Watching) return Look.Dusk;
        return Challenge.Active ? Look.Dry : Look.Day;
    }

    public static Look StageLook(int step) => step < 2 ? Look.Day : step < 4 ? Look.Dusk : step == 4 ? Look.Snow : Look.Night;

    private static Color Veil(Look look) =>
        look == Look.Dusk ? new Color(1f, 0.45f, 0.1f, 0.10f) : look == Look.Night ? new Color(0.05f, 0.08f, 0.35f, 0.24f) :
        look == Look.Snow ? new Color(0.92f, 0.96f, 1f, 0.14f) : new Color(1f, 1f, 1f, 0f);

    private static Color Earth(Look look) =>
        look == Look.Dusk ? new Color(1f, 0.9f, 0.8f) : look == Look.Night ? new Color(0.66f, 0.72f, 0.92f) :
        look == Look.Snow ? new Color(0.84f, 0.94f, 1f) : look == Look.Dry ? new Color(1f, 0.86f, 0.62f) : Color.white;

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || Ltk.Font == null)
        {
            if (sky != null) sky.alpha = 0f;
            return;
        }
        if (sky == null) BuildSky();
        sky.alpha = 1f;
        Paint();
        if (!greeted && !VersusIntro.Holding && !game.IsGameOver)
        {
            greeted = true;
            Greet();
        }
        Animate();
        if (!game.IsGameOver && Watching) Comeback();
        bool result = game.IsGameOver && GameHUD.ResultOpen && !Replay.Playing;
        if (result && badge == null) BuildBadge();
        if (badge != null) badge.SetActive(result);
    }

    // ───────── 하늘과 바닥 ─────────
    private void BuildSky()
    {
        var canvas = Ltk.Canvas(transform, "LtkSky", -100); // 모든 화면 요소보다 아래, 전장보다 위
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
        sky = canvas.gameObject.AddComponent<CanvasGroup>();
        sky.blocksRaycasts = false;
        veil = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, Color.clear, false);
        veil.raycastTarget = false;
        var all = veil.rectTransform;
        all.anchorMin = Vector2.zero;
        all.anchorMax = Vector2.one;
        all.offsetMin = all.offsetMax = Vector2.zero;
        for (int i = 0; i < 70; i++)
        {
            float size = 5f + i % 4 * 2f;
            var flake = Ltk.Box(canvas.transform, 0f, 0f, size, size, new Color(1f, 1f, 1f, 0.8f));
            flake.raycastTarget = false;
            var rect = flake.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(i * 0.618034f % 1f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(i * 0.3819f % 1f) * 1100f);
            flake.gameObject.SetActive(false);
            flakes.Add(rect);
        }
        var root = GameObject.Find("[LineTacticsGround]");
        ground = root != null ? root.GetComponentsInChildren<SpriteRenderer>() : new SpriteRenderer[0];
    }

    private void Paint()
    {
        Look look = LookNow();
        float step = Time.unscaledDeltaTime * 0.3f;
        Color wanted = Veil(look), now = veil.color;
        if (now.a < 0.001f) now = new Color(wanted.r, wanted.g, wanted.b, 0f);
        veil.color = new Color(Mathf.MoveTowards(now.r, wanted.r, step), Mathf.MoveTowards(now.g, wanted.g, step),
                               Mathf.MoveTowards(now.b, wanted.b, step), Mathf.MoveTowards(now.a, wanted.a, step));
        Color earth = Earth(look);
        foreach (var r in ground)
            if (r != null)
                r.color = new Color(Mathf.MoveTowards(r.color.r, earth.r, step), Mathf.MoveTowards(r.color.g, earth.g, step),
                                    Mathf.MoveTowards(r.color.b, earth.b, step), r.color.a);
        for (int i = 0; i < flakes.Count; i++)
        {
            var f = flakes[i];
            f.gameObject.SetActive(look == Look.Snow);
            if (look != Look.Snow) continue;
            var p = f.anchoredPosition;
            p.y -= (40f + i % 5 * 14f) * Time.unscaledDeltaTime;
            p.x = Mathf.Sin(Time.unscaledTime * 0.8f + i) * 18f;
            if (p.y < -1100f) p.y = 10f;
            f.anchoredPosition = p;
        }
        if (Protect.Active && look != last && greeted)
        {
            if (look == Look.Dusk) Show("해가 집니다", "곧 밤이 옵니다", null);
            if (look == Look.Night) Show("밤이 되었습니다", "새 호위가 군주 곁에 모였습니다", null);
            if (look == Look.Day) Show("날이 밝았습니다", "새 호위가 군주 곁에 모였습니다", null);
        }
        last = look;
    }

    // 구워 둔 그림을 얹는다. 그림이 없으면 false.
    public static bool Art(Transform parent, float x, float y, float width, float height, string path)
    {
        var texture = Resources.Load<Texture2D>("LTArt/" + path);
        if (texture == null) return false;
        var image = Ltk.Area(parent, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return true;
    }

    private static string Flag()
    {
        string mode = Protect.Active ? "Protect" : Modes.Active ? (Modes.Current == Modes.Kind.Daily ? "Daily" : "Expedition") :
                      Watching ? "Watch" : Challenge.Active ? "Challenge" : Versus.Active ? "Versus" : "Bot";
        return "Icons/ModeFlag_" + mode;
    }

    // ───────── 깃발 알림 ─────────
    public static void Announce(string title, string line)
    {
        if (instance != null && instance.greeted) instance.Show(title, line, null);
    }

    private static string Lord(UnitRace race) => Protect.MonarchName(race);

    private static string Taunt(UnitRace race) =>
        race == UnitRace.Demonic ? "네 곳간까지 어둠이 삼킬 것이다." : race == UnitRace.Angelic ? "빛 앞에 무릎을 꿇어라." : "성문을 열어라. 물러서지 않는다!";

    private static string LastWords(UnitRace race) =>
        race == UnitRace.Demonic ? "이 밤이 끝이라고 생각하느냐..." : race == UnitRace.Angelic ? "하늘이 너를 지켜보겠다." : "오늘은 그대가 강했다.";

    private void Greet()
    {
        var game = GameManager.I;
        if (Replay.Playing || Practice.Active) return;
        UnitRace foe = game.enemyRace;
        if (Protect.Active) Show("나를 지켜라!", $"{Lord(game.playerRace)}이 쓰러지지 않게 지키세요", game.playerRace);
        else if (Modes.Active && Modes.Current == Modes.Kind.Expedition)
        {
            bool final = Modes.Stage == Modes.STAGES - 1;
            string rule = Modes.Rule < 0 ? "규칙 없음" : Challenge.All[Modes.Rule].rule;
            if (final) Show("밤의 결전", $"{Lord(foe)}: {Taunt(foe)}", foe);
            else Show($"원정 {Modes.Stage + 1}/{Modes.STAGES}", $"{Modes.RaceName((int)foe)} 토벌 · {rule}", foe);
        }
        else if (Modes.Active) Show("오늘의 전장", Modes.Rule < 0 ? "적 본진을 부수세요" : Challenge.All[Modes.Rule].rule, foe);
        else if (Watching)
            Show("BOT 대 BOT", Versus.Watching ? $"{Sides.Team(0)} · {Sides.Team(1)}" :
                 $"{Sides.Team(0)} '{StrategyDirector.PlayerPlanName}'  VS  {Sides.Team(1)} '{StrategyDirector.EnemyPlanName}'", null);
        else if (Challenge.Active) Show("도전 과제", $"{Challenge.Name} · {Challenge.All[Challenge.Current].rule}", foe);
        else if (Versus.Active) Show("함께 하기", "적 본진을 먼저 부수면 승리", null);
        else Show("플레이어 대 BOT", $"{Lord(foe)}: {Taunt(foe)}", foe);
    }

    private void Show(string title, string line, UnitRace? face)
    {
        if (front == null)
        {
            front = Ltk.Canvas(transform, "LtkModeFront", 300);
            front.GetComponent<GraphicRaycaster>().enabled = false; // 아래의 단추는 그대로 눌린다
        }
        if (card != null) Destroy(card.gameObject);
        card = Ltk.Area(front.transform, 0f, 0f, 900f, 150f);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 1f);
        card.pivot = new Vector2(0.5f, 1f);
        banner = card.gameObject.AddComponent<CanvasGroup>();
        banner.blocksRaycasts = false;
        Color cloth = Protect.Active ? Ltk.Purple : Modes.Active ? (Modes.Current == Modes.Kind.Daily ? Ltk.Orange : Ltk.Red) : Watching ? Ltk.Ink : Ltk.Blue;
        Ltk.Box(card, 0f, 0f, 900f, 150f, Ltk.Gold);
        Ltk.Box(card, 8f, 8f, 884f, 134f, cloth);
        float left = 24f;
        if (face.HasValue)
        {
            ProfileUI.Picture(card, 22f, 19f, 112f, Profile.Lord(face.Value));
            left = 150f;
        }
        var head = Ltk.Text(card, left, 16f, 876f - left, 62f, title, 36f, Ltk.Gold, TextAlignmentOptions.Center);
        head.fontSize = head.fontSizeMax = 50f;
        Ltk.Text(card, left, 86f, 876f - left, 44f, line, 24f, Ltk.Cream, TextAlignmentOptions.Center);
        Art(card, -104f, 0f, 96f, 128f, Flag()); // 모드 깃발
        shown = 0f;
    }

    private void Animate()
    {
        if (card == null) return;
        shown += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float enter = Mathf.Clamp01(shown / 0.3f);
        card.anchoredPosition = new Vector2(0f, -150f + 60f * (1f - enter) * (1f - enter));
        banner.alpha = GameSettings.MenuOpen ? 0f : Mathf.Min(enter, Mathf.Clamp01((BANNER - shown) / 0.4f));
        if (shown >= BANNER) Destroy(card.gameObject);
    }

    // 관전 중 크게 밀리던 편이 전투력을 뒤집으면 알려 준다.
    private void Comeback()
    {
        if (Time.unscaledTime < comebackAt) return;
        comebackAt = Time.unscaledTime + 1f;
        float a = ArmyPower.Team("Player"), b = ArmyPower.Team("Enemy");
        if (a + b <= 0f) return;
        float share = a / (a + b);
        if (share > 0.68f) ahead = 1;
        else if (share < 0.32f) ahead = -1;
        else if (ahead == 1 && share < 0.45f) { ahead = 0; Show("역전!", $"{Sides.Team(1)}의 병력이 앞서기 시작합니다", null); }
        else if (ahead == -1 && share > 0.55f) { ahead = 0; Show("역전!", $"{Sides.Team(0)}의 병력이 앞서기 시작합니다", null); }
    }

    // ───────── 결과 창 옆 ─────────
    private void BuildBadge()
    {
        var game = GameManager.I;
        if (front == null)
        {
            front = Ltk.Canvas(transform, "LtkModeFront", 300);
            front.GetComponent<GraphicRaycaster>().enabled = false;
        }
        if (card != null) Destroy(card.gameObject);
        var area = Ltk.Area(front.transform, 0f, 0f, 340f, 470f);
        area.anchorMin = area.anchorMax = new Vector2(0.5f, 1f);
        area.pivot = new Vector2(1f, 1f);
        area.anchoredPosition = new Vector2(-400f, -126f); // 가운데 결과 창의 왼쪽
        badge = area.gameObject;
        Ltk.Box(area, 0f, 0f, 340f, 470f, Ltk.Ink).raycastTarget = false;
        Ltk.Box(area, 6f, 6f, 328f, 458f, Ltk.Paper).raycastTarget = false;

        bool win = game.PlayerWon;
        UnitRace face = Protect.Active ? game.playerRace : Watching ? (win ? game.playerRace : game.enemyRace) : game.enemyRace;
        ProfileUI.Picture(area, 70f, 24f, 200f, Profile.Lord(face));
        string line = Protect.Active ? $"{Lord(face)}: 여기까지인가..." : Watching ? $"{Sides.Team(win ? 0 : 1)} 승리" :
                      $"{Lord(face)}: {(win ? LastWords(face) : Taunt(face))}";
        var words = Ltk.Text(area, 20f, 236f, 300f, 74f, line, 24f, Ltk.Ink, TextAlignmentOptions.Center);
        words.textWrappingMode = TextWrappingModes.Normal;

        if (Protect.Active)
        {
            int seconds = SpawnManager.I != null ? (int)SpawnManager.I.MatchSeconds : 0;
            Ltk.Text(area, 20f, 320f, 300f, 30f, "버틴 시간", 24f, Ltk.Purple, TextAlignmentOptions.Center);
            var big = Ltk.Text(area, 20f, 356f, 300f, 90f, $"{seconds / 60}:{seconds % 60:00}", 36f, Ltk.Ink, TextAlignmentOptions.Center);
            big.fontSize = big.fontSizeMax = 72f;
        }
        else if (Modes.Active && Modes.Current == Modes.Kind.Expedition)
        {
            int done = Modes.Stage + (win ? 1 : 0);
            Ltk.Text(area, 20f, 320f, 300f, 30f, $"원정 진행 {done}/{Modes.STAGES}", 24f, Ltk.Purple, TextAlignmentOptions.Center);
            for (int i = 0; i < Modes.STAGES; i++)
            {
                var dot = Ltk.Box(area, 25f + i * 50f, 368f, 40f, 40f, i < done ? Ltk.Gold : i == Modes.Stage ? Ltk.Red : Ltk.Shade);
                dot.raycastTarget = false;
                Ltk.Text(dot.transform, 0f, 4f, 40f, 32f, $"{i + 1}", 20f, Ltk.Ink, TextAlignmentOptions.Center);
            }
        }
        else if (win && !Watching && (Modes.Active || Challenge.Active))
            Stamp(area, Modes.Active ? $"{System.DateTime.Now.Month}월 {System.DateTime.Now.Day}일\n승리" : "도전\n성공");
        else if (win && !Watching && Art(area, 100f, 316f, 140f, 140f, "Icons/Stamp_Win")) { }
        else
            Ltk.Text(area, 20f, 350f, 300f, 60f, Watching ? "" : win ? "승리!" : "다음에는 이깁니다", 36f, win ? Ltk.Blue : Ltk.Red, TextAlignmentOptions.Center);
    }

    private static void Stamp(Transform parent, string text)
    {
        var holder = Ltk.Area(parent, 90f, 300f, 160f, 160f);
        if (Art(holder, 0f, 0f, 160f, 160f, "Icons/Stamp_Ring"))
        {
            Ltk.Text(holder, 28f, 32f, 104f, 96f, text, 24f, Ltk.Red, TextAlignmentOptions.Center);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.anchoredPosition = new Vector2(170f, -380f);
            holder.localRotation = Quaternion.Euler(0f, 0f, 12f);
            return;
        }
        var ring = Ltk.Box(parent, 90f, 310f, 160f, 140f, Ltk.Red);
        ring.raycastTarget = false;
        Ltk.Box(ring.transform, 8f, 8f, 144f, 124f, Ltk.Paper).raycastTarget = false;
        Ltk.Text(ring.transform, 12f, 14f, 136f, 112f, text, 36f, Ltk.Red, TextAlignmentOptions.Center);
        var rect = ring.rectTransform;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(170f, -380f);
        rect.localRotation = Quaternion.Euler(0f, 0f, 12f);
    }
}
