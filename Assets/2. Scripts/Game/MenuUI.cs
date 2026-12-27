using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 백과사전(I)과 환경설정(Esc). 열려 있는 동안 게임은 멈춘다.
public class MenuUI : MonoBehaviour
{
    private enum Page { None, Codex, Settings }

    private static MenuUI instance;
    private Canvas canvas;
    private RectTransform shade, window, body, cornerBar;
    private Page page;
    private int armed; // 1 다시 시작, 2 종료: 한 번 더 누르면 실행
    private float timeBefore = 1f;
    private int tab;               // 0 휴머닉, 1 데모닉, 2 엔젤릭, 3 업그레이드
    private int upgradeRace, upgradeTab;
    private UnitData chosen;
    private const float W = 1400f, H = 860f;

    private class Entry { public UnitData data; public string kind; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[Menu]", typeof(MenuUI));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    // 에디터에서는 Application.Quit이 아무 일도 하지 않으므로 플레이 모드를 끈다.
    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public static void ToggleSettings() { if (instance != null) instance.Toggle(Page.Settings); }
    public static void ToggleCodex() { if (instance != null) instance.Toggle(Page.Codex); }
    public static void CloseMenu() { if (instance != null) instance.Close(); }

    private void Awake()
    {
        instance = this;
        GameSettings.MenuOpen = false;
        Load();
    }

    private System.Collections.IEnumerator Start()
    {
        // 게임 글꼴이 정해진 뒤에 글씨를 만든다. 그 전에 만들면 한글이 네모로 나온다.
        for (int i = 0; i < 30 && UILayout.TmpFont == null; i++) yield return null;
        canvas = Ltk.Canvas(transform, "LtkMenu", 1000);
        var root = canvas.transform;
        var corner = cornerBar = Ltk.Area(root, 0f, 0f, 0f, 0f);
        corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1f, 1f);
        corner.anchoredPosition = new Vector2(-10f, -56f);
        float high = TouchInput.Active ? 52f : 40f, size = TouchInput.Active ? 22f : 18f; // 손가락으로 누를 단추는 크게
        corner.sizeDelta = new Vector2(306f, high);
        Ltk.Button(corner, 0f, 0f, 160f, high, "백과사전" + Hotkeys.Key("I"), Ltk.Paper, Ltk.Ink, () => Toggle(Page.Codex), size);
        Ltk.Button(corner, 166f, 0f, 140f, high, "설정" + Hotkeys.Key("Esc"), Ltk.Paper, Ltk.Ink, () => Toggle(Page.Settings), size);
    }

    private void OnDestroy() => GameSettings.MenuOpen = false;

    private void Update()
    {
        CaptureKey();
        // 휴대폰에서 위쪽 단추가 커지면 그만큼 아래로 내려 겹치지 않게 한다.
        if (cornerBar != null) cornerBar.anchoredPosition = new Vector2(-10f, Replay.Playing ? -108f : -(TouchInput.Active ? 70f : 56f) * ScreenFit.Boost); // 손가락용 단추는 더 높다
        // 다시 보기는 위에 단추가 두 줄(아래 줄은 98까지)이라 그 밑에 둔다.
        if (cornerBar != null) cornerBar.gameObject.SetActive(!GameSettings.WindowOpen &&
            (GameManager.I == null || GameManager.I.isGameStarted || LobbyUI.Current == LobbyUI.Screens.Solo));
        if (canvas != null && Input.GetKeyDown(KeyCode.I) && !LobbyUI.Typing) Toggle(Page.Codex);
        if (page == Page.Codex && tab < 3)
        {
            int step = Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
            if (step != 0) Turn(step);
        }
    }

    private void Toggle(Page next)
    {
        if (canvas == null || VersusIntro.Holding) return;
        if (page == next) { Close(); return; }
        if (page == Page.None)
        {
            timeBefore = Time.timeScale;
            if (!Versus.Active) Time.timeScale = 0f; // 멀티 대전은 창을 열어도 멈추지 않는다
            GameSettings.MenuOpen = true;
        }
        page = next;
        Build();
    }

    private void Close()
    {
        if (page == Page.None) return;
        page = Page.None;
        armed = 0;
        waiting = -1;
        rebinding = false;
        Save();
        if (shade != null) Destroy(shade.gameObject);
        if (!Versus.Active) Time.timeScale = timeBefore;
        GameSettings.MenuOpen = false;
    }

    private void Build()
    {
        if (shade != null) Destroy(shade.gameObject);
        var dim = Ltk.Box(canvas.transform, 0f, 0f, 0f, 0f, new Color(0.08f, 0.07f, 0.1f, 0.72f), false);
        shade = dim.rectTransform;
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.pivot = new Vector2(0.5f, 0.5f);
        shade.anchoredPosition = Vector2.zero;
        shade.sizeDelta = Vector2.zero;

        window = Ltk.Box(shade, 0f, 0f, W, H, Ltk.Paper).rectTransform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;

        var head = Ltk.Box(window, 16f, 14f, W - 32f, 66f, page == Page.Codex ? Ltk.Blue : Ltk.Purple);
        Ltk.Text(head.transform, 24f, 8f, 500f, 50f, page == Page.Codex ? "백과사전" : "환경설정", 34f, Ltk.Cream);
        Ltk.Button(head.transform, W - 32f - 150f, 10f, 134f, 46f, "닫기", Ltk.Cream, Ltk.Ink, Close);
        if (page == Page.Settings && GameManager.I != null && GameManager.I.isGameStarted) LobbyButton(head.transform);
        body = Ltk.Area(window, 16f, 92f, W - 32f, H - 108f);
        Draw();
    }

    private void Draw()
    {
        Ltk.Clear(body);
        if (page == Page.Codex) DrawCodex();
        else DrawSettings();
    }

    // ───────── 백과사전 ─────────
    private List<Entry> Entries(UnitRace race)
    {
        var list = new List<Entry>();
        var build = ConstructionManager.I;
        var spawn = SpawnManager.I;
        Angelic.Install();
        if (spawn != null)
        {
            var units = spawn.UnitsOf(race);
            if (units != null)
                foreach (var u in units)
                    if (u != null && list.Find(e => e.data == u) == null) list.Add(new Entry { data = u, kind = u.type == UnitType.Skeleton ? "소환물" : "유닛" });
        }
        if (build != null)
        {
            Add(list, race == UnitRace.Angelic ? build.angelicMainBaseData : race == UnitRace.Demonic ? build.demonicMainBaseData : build.humanicMainBaseData, "본진");
            Add(list, build.GetOutpostData(race), "확장 거점");
        }
        if (spawn != null && spawn.baseDefenseUnits != null)
            foreach (var u in spawn.baseDefenseUnits)
                if (u != null && u.race == race && list.Find(e => e.data == u) == null) Add(list, u, "거점 방어");
        RoadWorks.EnsureData();
        Add(list, RoadWorks.DataOf(race), "길목 건물");
        if (race == UnitRace.Angelic) Add(list, Angelic.Wing, "소환물");
        if (race == UnitRace.Demonic) Add(list, BoneArcher(spawn), "소환물");
        Add(list, Lord(race), "군주");
        // 유닛을 앞에, 건물을 뒤에 모은다. 방향키도 이 순서로 넘어간다.
        var sorted = list.FindAll(e => !IsBuilding(e));
        sorted.AddRange(list.FindAll(IsBuilding));
        return sorted;
    }

    private static bool IsBuilding(Entry e) => e.kind == "본진" || e.kind == "확장 거점" || e.kind == "길목 건물";

    private static void Add(List<Entry> list, UnitData data, string kind)
    {
        if (data != null) list.Add(new Entry { data = data, kind = kind });
    }

    private void DrawCodex()
    {
        if (!tabLoaded) { tabLoaded = true; tab = PlayerPrefs.GetInt("lt.codex.tab", tab); detailed = PlayerPrefs.GetInt("lt.codex.detail", 0) == 1; }
        string[] tabs = { "휴머닉", "데모닉", "엔젤릭", "업그레이드", "전략 도감", "상태 이상" };
        if (tab >= tabs.Length) tab = 0;
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            Ltk.Button(body, i * 186f, 0f, 178f, 48f, tabs[i], tab == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { tab = index; chosen = null; showTrait = false; PlayerPrefs.SetInt("lt.codex.tab", index); Draw(); });
        }
        if (tab == 3) { DrawUpgrades(); return; }
        if (tab == 4) { DrawDex(); return; }
        if (tab == 5) { DrawAilments(); return; }

        var entries = Entries((UnitRace)tab);
        if (entries.Count == 0) { Ltk.Text(body, 0f, 70f, 600f, 40f, "자료가 없습니다", 22f, Ltk.Ink); return; }
        var current = entries.Find(e => e.data == chosen) ?? entries[0];
        chosen = current.data;

        // 유닛과 건물을 제목으로 나눠 보여 준다.
        // 아이콘은 업그레이드 목록과 같은 크기(148)다. 다 안 들어가므로 아래로 끌어서 본다.
        const float VIEW_W = 652f, VIEW_H = 694f, ICON = 148f, CELL_W = 160f, CELL_H = 188f, STEP_X = 164f, STEP_Y = 192f;
        var view = Ltk.Box(body, 0f, 58f, VIEW_W, VIEW_H, new Color(0f, 0f, 0f, 0f), false);
        view.raycastTarget = true;
        view.gameObject.AddComponent<RectMask2D>();
        var content = Ltk.Area(view.transform, 0f, 0f, VIEW_W, VIEW_H);
        float top = 0f, seenTop = 0f, seenBottom = 0f; // 고른 항목이 놓인 높이
        foreach (bool buildings in new[] { false, true })
        {
            var group = entries.FindAll(e => IsBuilding(e) == buildings);
            if (group.Count == 0) continue;
            var title = Ltk.Box(content, 0f, top, VIEW_W, 30f, buildings ? Ltk.Orange : Ltk.Purple);
            Ltk.Text(title.transform, 12f, 0f, 300f, 30f, buildings ? "건물" : "유닛", 20f, Ltk.Cream);
            if (!buildings)
                Ltk.Button(title.transform, 500f, 1f, 148f, 28f, "종족 특성", showTrait ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                           () => { showTrait = true; Draw(); }, 17f);
            top += 36f;
            for (int i = 0; i < group.Count; i++)
            {
                var entry = group[i];
                float x = (i % 4) * STEP_X, y = top + (i / 4) * STEP_Y;
                var button = Ltk.Button(content, x, y, CELL_W, CELL_H, "", entry.data == chosen ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                                        () => { chosen = entry.data; showTrait = false; Draw(); });
                Icon(button.transform, (CELL_W - ICON) * 0.5f, 6f, ICON, entry.data.icon);
                Ltk.Text(button.transform, 6f, ICON + 8f, CELL_W - 12f, 30f, entry.data.unitName, 18f, Ltk.Ink, TextAlignmentOptions.Center);
                if (entry.data == chosen) { seenTop = i < 4 ? y - 36f : y; seenBottom = y + CELL_H; } // 첫 줄은 제목까지 보인다
            }
            top += (group.Count + 3) / 4 * STEP_Y + 6f;
        }
        content.sizeDelta = new Vector2(VIEW_W, Mathf.Max(VIEW_H, top));
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        // 다시 그려도 보던 자리를 지키고, 방향키로 고른 것이 화면 밖이면 따라간다.
        codexScroll = Mathf.Clamp(codexScroll, Mathf.Max(0f, seenBottom - VIEW_H), Mathf.Max(0f, seenTop));
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, codexScroll);
        scroll.onValueChanged.AddListener(_ => codexScroll = content.anchoredPosition.y);
        if (showTrait) Trait((UnitRace)tab);
        else Detail(current, entries);
    }

    // ───────── 상태 이상 ─────────
    // 수치는 UnitController(Apply*, Handle*)와 각 유닛 능력의 값이다. 바꾸면 여기도 고친다.
    private static readonly (string name, string effect, string lasts, string from, string cure, string immune)[] Ailments =
    {
        ("화상", "1초마다 피해 5. 방어력을 무시합니다. 기계는 3배(15)를 받습니다. 본진, 거점, 길목 건물도 기계라 불이 붙습니다.",
         "3초. 다시 붙으면 시간만 새로 채우고 겹치지 않습니다.", "장궁병(불화살), 마법병(용암지옥: 장판에서 벗어나거나 장판이 사라질 때), 자폭병(폭발)",
         "치유병(상태 치유), 거점에서 3초 버티기. 본진과 거점의 불은 끌 수 없고 3초 뒤 꺼집니다.", "수비병"),
        ("중독", "1초마다 피해 1(방어력 무시). 받는 모든 피해가 5% 늘어납니다.",
         "풀 때까지 계속됩니다.", "오물(기본 공격), 암살자(암살), 메두사(독사의 맹독)",
         "치유병(상태 치유), 거점에서 3초 버티기", "기계, 본진과 거점, 길목 건물, 수비병"),
        ("감전", "움직이지도 공격하지도 못하고 0.5초마다 피해 1을 받습니다.",
         "1초", "쇠뇌(감전화살)", "치유병(상태 치유), 거점에서 3초 버티기", "기계, 본진과 거점, 길목 건물, 수비병"),
        ("기절", "아무것도 하지 못합니다.",
         "거는 쪽에 따라 0.5~1.5초", "거인병(내려찍기 1초), 자폭병(신풍 1초), 장창병(창 세우기 1.5초), 작살병(그랩당하는 동안)",
         "치유병(상태 치유), 거점에서 3초 버티기", "기계, 본진과 거점, 길목 건물, 수비병"),
        ("수면", "아무것도 하지 못합니다. 피해를 받으면 바로 깹니다.",
         "3초", "몽마병. 수확 연구: 깨는 순간 추가 피해. 악몽 전염 연구: 깨면 곁의 아군이 잠듭니다.",
         "맞기, 치유병(상태 치유), 거점에서 3초 버티기", "기계, 본진과 거점, 길목 건물, 수비병"),
        ("석화", "돌이 되어 아무것도 하지 못하고, 잠시 뒤 부서져 쓰러집니다.",
         "1.5초 뒤 부서짐", "메두사(기본 공격). 돌의 후유증 연구: 부서진 자리 주변이 둔화됩니다.",
         "부서지기 전에 거점에 들어가면 삽니다. 치유병은 풀지 못합니다.", "기계, 본진과 거점, 수비병, 군주"),
        ("둔화", "이동 속도가 느린 상태가 됩니다. 센 둔화가 약한 둔화를 덮습니다.",
         "3초", "오물(20%), 척후병(발목 물기 20%), 메두사(돌의 후유증 30%)",
         "치유병(상태 치유), 거점에서 3초 버티기", "수비병, 길목 건물"),
        ("봉인", "회복·치료·수리를 받지 못합니다.",
         "5초", "메두사(독사의 맹독): 유닛. 광휘포(성벽 균열): 본진과 거점.",
         "유닛은 거점에서 3초 버티기. 치유병은 풀지 못합니다.", "수비병, 길목 건물"),
        ("넉백", "밀려납니다. 피해는 따로 없습니다.",
         "순간", "장창병(찌르기, 충격파), 기마병(돌진), 거인병(내려찍기), 자폭병(신풍)",
         "풀 것이 없습니다.", "수비병, 길목 건물"),
        ("그랩", "작살에 걸려 끌려옵니다. 끌려오는 동안 기절합니다.",
         "0.5초", "작살병. 그랩 연구: 12초마다 뒤쪽의 적을 끌어옵니다.",
         "풀 것이 없습니다.", "기계, 본진과 거점, 길목 건물, 수비병"),
        ("그 밖의 약화", "연기: 사거리 -1\n산성: 지상 적 방어력 -10",
         "연기는 장판을 벗어나면 곧, 산성 자리는 4초", "마법병(자욱한 연기), 자폭병(산성 잔해)",
         "자리를 벗어나면 풀립니다.", "산성은 공중, 수비병, 길목 건물에 닿지 않습니다."),
    };
    private int ailment;

    private void DrawAilments()
    {
        ailment = Mathf.Clamp(ailment, 0, Ailments.Length - 1);
        for (int i = 0; i < Ailments.Length; i++)
        {
            int index = i;
            Ltk.Button(body, 0f, 60f + i * 62f, 300f, 56f, Ailments[i].name, i == ailment ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { ailment = index; Draw(); });
        }
        var a = Ailments[ailment];
        var card = Ltk.Box(body, 320f, 60f, 1048f, 680f, Ltk.Card).transform;
        Ltk.Text(card, 30f, 20f, 980f, 48f, a.name, 34f, Ltk.Ink);
        var words = Ltk.Text(card, 30f, 84f, 988f, 576f,
                             $"<b>효과</b>\n{a.effect}\n\n<b>지속</b>\n{a.lasts}\n\n<b>거는 쪽</b>\n{a.from}\n\n<b>푸는 법</b>\n{a.cure}\n\n<b>걸리지 않는 대상</b>\n{a.immune}",
                             22f, Ltk.Ink, TextAlignmentOptions.TopLeft);
        words.textWrappingMode = TextWrappingModes.Normal;
        words.enableAutoSizing = true;
        words.fontSizeMin = 18f;
        words.fontSizeMax = 22f;
    }

    private bool showTrait; // 항목 대신 종족 특성을 보여 준다
    private float codexScroll; // 유닛 목록을 끌어 내린 만큼

    // 수치는 UnitController(HandleRaceTraits, RegenShield)와 BaseController(HandleRaceTraits, TickShield)의 값이다. 바꾸면 여기도 고친다.
    private void Trait(UnitRace race)
    {
        var card = Ltk.Box(body, 676f, 60f, 692f, 690f, Ltk.Card).transform;
        Ltk.Text(card, 22f, 22f, 648f, 48f, race == UnitRace.Demonic ? "종족 특성: 자연 회복" : race == UnitRace.Angelic ? "종족 특성: 보호막" : "종족 특성", 34f, Ltk.Ink);
        string text = race == UnitRace.Demonic
            ? "데모닉의 유닛과 건물은 다친 체력이 저절로 차오릅니다.\n\n" +
              "회복량\n유닛과 건물 모두 5초마다 체력 5.\n\n" +
              "조건\n기다릴 필요 없이 싸우는 중에도 회복합니다. 봉인(회복·치료·수리를 받지 못함)에 걸린 유닛과 거점은 그동안 회복하지 못합니다.\n\n" +
              "장점\n수리하거나 치료할 일꾼, 치유병이 없어도 시간을 두면 낫습니다.\n\n" +
              "단점\n회복이 느려(초당 1) 싸움 한 번 안에서는 차이가 작습니다. 보호막은 없습니다."
            : race == UnitRace.Angelic
            ? "엔젤릭의 유닛과 건물은 체력 앞에 보호막이 있습니다. 보호막이 먼저 깎이고, 한동안 맞지 않으면 다시 찹니다.\n\n" +
              "유닛\n5초 동안 맞지 않으면 초당 2.5씩 찹니다.\n\n" +
              "건물\n유닛과 같습니다. 5초 동안 맞지 않으면 초당 2.5씩 찹니다. 20분이 지나도 계속 찹니다. 다만 20분부터 받는 피해가 1분마다 본진 25%, 거점 10%씩 늘어납니다.\n\n" +
              "연구\n성광 순환: 대기 시간 3초. 짙은 성막: 최대 보호막 +20/40/60%.\n성역: 아군 거점에서 사거리 6 안의 유닛과 건물은 2배로 참. 교리와 귀환의 빛은 유닛에게만 적용됩니다.\n\n" +
              "장점\n물러났다 다시 싸우면 보호막이 온전히 돌아옵니다.\n\n" +
              "단점\n보호막만 저절로 차고, 깎인 체력은 이 특성으로 돌아오지 않습니다. 계속 맞으면 차지 않습니다."
            : "휴머닉은 저절로 회복하는 특성이나 보호막이 없습니다.\n\n건물은 일꾼에게 수리를 직접 명령해야 고쳐지고, 유닛은 치유병이 치료합니다.";
        var words = Ltk.Text(card, 22f, 86f, 648f, 590f, text, 20f, Ltk.Ink, TextAlignmentOptions.TopLeft);
        words.textWrappingMode = TextWrappingModes.Normal;
        words.enableAutoSizing = true;
        words.fontSizeMin = 17f;
        words.fontSizeMax = 20f;
    }

    // 방향키로 항목 넘기기
    private void Turn(int step)
    {
        showTrait = false;
        var entries = Entries((UnitRace)tab);
        if (entries.Count == 0) return;
        int at = Mathf.Max(0, entries.FindIndex(e => e.data == chosen));
        chosen = entries[(at + step + entries.Count) % entries.Count].data;
        Draw();
    }

    // 군주는 종족 탭의 유닛 가운데 하나로 보여 준다. 화면에서 고른 것을 알아보도록 한 번만 만든다.
    private readonly UnitData[] lords = new UnitData[3];

    private UnitData Lord(UnitRace race)
    {
        if (lords[(int)race] != null) return lords[(int)race];
        var data = SpawnManager.I != null ? Protect.MonarchData(race) : null;
        if (data == null) return null;
        var face = LineTacticsArt.Skins.MonarchPortrait(race, "");
        if (face != null) data.icon = face;
        data.description = $"\"나를 지켜라!\" 모드의 {Protect.MonarchName(race)}입니다({Protect.Trait(race)}). 조종할 수 없고, 쓰러지면 끝입니다. 석화에는 걸리지 않습니다.\n" +
                           $"{Protect.SkillName(race)}(대기 {Protect.SkillCooldown(race):0}초): {Protect.SkillText(race)}";
        return lords[(int)race] = data;
    }

    private int dexRace = -1, dexPlan;
    private bool tabLoaded;

    // ───────── 전략 도감 ─────────
    private void DrawDex()
    {
        string[] races = { "휴머닉", "데모닉", "엔젤릭" };
        if (dexRace < 0) { dexRace = StrategyDex.LastRace; dexPlan = StrategyDex.LastPlan; }
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var each = (UnitRace)i;
            Ltk.Button(body, i * 222f, 60f, 214f, 48f, $"{races[i]} {StrategyDex.Count(each, StrategyDex.BEATEN)}/{StrategyBook.Of(each).Length}",
                       dexRace == i ? Ltk.Gold : Ltk.Card, Ltk.Ink, () => { dexRace = index; dexPlan = 0; Draw(); });
        }
        Ltk.Text(body, 686f, 68f, 680f, 34f, "숫자는 이겨 본 전략 수입니다. 직접 싸운 판만 남습니다.", 19f, Ltk.Ink);

        var race = (UnitRace)dexRace;
        var plans = StrategyBook.Of(race);
        dexPlan = Mathf.Clamp(dexPlan, 0, plans.Length - 1);
        for (int i = 0; i < plans.Length; i++)
        {
            int index = i;
            int state = StrategyDex.State(race, plans[i].name);
            string label = state == StrategyDex.UNKNOWN ? "? ? ?" : plans[i].name + (state == StrategyDex.BEATEN ? "  (승)" : "");
            Ltk.Button(body, 0f, 120f + i * 62f, 420f, 54f, label, i == dexPlan ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { dexPlan = index; Draw(); });
        }

        var plan = plans[dexPlan];
        int known = StrategyDex.State(race, plan.name);
        var card = Ltk.Box(body, 440f, 120f, 928f, 620f, Ltk.Card).transform;
        if (known == StrategyDex.UNKNOWN)
        {
            Ltk.Text(card, 30f, 30f, 860f, 40f, "아직 만나지 못한 전략입니다", 28f, Ltk.Ink);
            Ltk.Text(card, 30f, 90f, 860f, 40f, "이 종족의 적과 싸우면 하나씩 열립니다.", 22f, Ltk.Ink);
            return;
        }
        Ltk.Text(card, 30f, 24f, 560f, 46f, plan.name, 34f, Ltk.Ink);
        Ltk.Text(card, 600f, 32f, 298f, 34f, $"상대 전적 {StrategyDex.Wins(race, plan.name)}승 {StrategyDex.Losses(race, plan.name)}패", 22f, Ltk.Ink, TextAlignmentOptions.Right);
        Ltk.Text(card, 30f, 80f, 860f, 34f, $"승부 방식: {plan.finisher}" + (known == StrategyDex.BEATEN ? $"   특징: {StrategyDex.Counter(plan.counter)}" : ""), 22f, Ltk.Ink);
        string[] stages = { "초반 (0~5분)", "중반 (5~12분)", "후반 (12분~)" };
        for (int i = 0; i < 3; i++)
        {
            float y = 132f + i * 160f;
            Ltk.Text(card, 30f, y, 860f, 34f, stages[i], 24f, Ltk.Ink);
            bool open = i == 0 || known == StrategyDex.BEATEN;
            var words = Ltk.Text(card, 30f, y + 38f, 868f, 110f,
                                 open ? "병력: " + StrategyDex.Mix(plan.phases[i].mix, UnitName) + "\n연구: " + Studies(plan.phases[i].upgrades)
                                      : "이 전략을 이기면 열립니다.", 20f, Ltk.Ink, TextAlignmentOptions.TopLeft);
            words.textWrappingMode = TextWrappingModes.Normal;
        }
    }

    private static string UnitName(UnitType type)
    {
        Angelic.Install();
        var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(type) : null;
        return data != null ? data.unitName : type.ToString();
    }

    private static string Studies(string upgrades)
    {
        var names = new List<string>();
        foreach (var key in upgrades.Split(','))
        {
            var upgrade = StrategyBook.Upgrade(key.Trim());
            if (upgrade != null) names.Add(upgrade.upgradeName);
        }
        return names.Count > 0 ? string.Join(", ", names) : "없음";
    }

    private static UnitData boneArcher;

    // 해골 궁수는 해골병이 활을 든 것이라 따로 자료가 없다. 백과사전용으로 바뀌는 값만 덮어 만든다.
    private static UnitData BoneArcher(SpawnManager spawn)
    {
        if (boneArcher != null) return boneArcher;
        var skeleton = spawn != null ? spawn.GetUnitDataByType(UnitType.Skeleton) : null;
        if (skeleton == null) return null;
        boneArcher = Instantiate(skeleton);
        boneArcher.unitName = "해골 궁수";
        boneArcher.isRangedUnit = true;
        boneArcher.attackDamage = 10f;
        boneArcher.attackRange = 2.5f;
        boneArcher.icon = Resources.Load<Sprite>("LTArt/Icons/Unit_SkeletonArcher") ?? skeleton.icon;
        boneArcher.description = "해골 궁수 연구를 마치면 해골병의 절반이 활을 들고 일어납니다. 공중 유닛도 쏩니다.";
        return boneArcher;
    }

    // 소환물은 어디서 나오는지 적는다.
    private static string Source(UnitType type) =>
        type == UnitType.Skeleton ? "\n나오는 곳: 주술병, 뼈의 성벽, 교리: 불사. 해골 궁수 연구를 하면 절반이 활을 듭니다." :
        type == UnitType.ArkWing ? "\n나오는 곳: 방주. 잃으면 8초마다 다시 만듭니다." : "";

    private static void Icon(Transform parent, float x, float y, float size, Sprite sprite)
    {
        var image = Ltk.Box(parent, x, y, size, size, sprite != null ? Color.white : (Color)Ltk.Shade, false);
        image.name = "LtkIcon";
        if (sprite != null) image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    private bool detailed; // 능력치 대신 자세한 설명

    private void Detail(Entry entry, List<Entry> all)
    {
        var d = entry.data;
        var card = Ltk.Box(body, 676f, 60f, 692f, 690f, Ltk.Card).transform;
        Icon(card, 22f, 22f, 150f, d.icon);
        Ltk.Text(card, 190f, 22f, 300f, 48f, d.unitName, 34f, Ltk.Ink);
        string guide = entry.kind == "군주" ?
                $"{d.description.Split('\n')[0]}\n\n기술\n{Protect.SkillName(d.race)} (대기 {Protect.SkillCooldown(d.race):0}초). {Protect.SkillText(d.race)} 화면 위 단추로 씁니다.\n\n버릇\n5분마다 거점 자리를 옮깁니다. 적이 호위보다 많으면 담력이 줄고, 바닥나면 잠깐 달아납니다. 오래 조용하면 심심해서 밖을 돌아다닙니다.\n\n보스\n20분의 마지막 공세에는 내 종족이 아닌 군주 가운데 하나가 적으로 옵니다." : entry.kind == "본진" || entry.kind == "확장 거점" ? UnitGuide.Base(entry.kind == "확장 거점", d.race) : UnitGuide.Of(d.type);
        if (guide != null)
            Ltk.Button(card, 500f, 22f, 170f, 46f, detailed ? "능력치 보기" : "자세한 설명", Ltk.Gold, Ltk.Ink, () => { detailed = !detailed; PlayerPrefs.SetInt("lt.codex.detail", detailed ? 1 : 0); Draw(); }, 20f);

        var tags = new List<(string, Color)> { (entry.kind, Ltk.Purple) };
        bool idle = UnitKinds.CannotAttack(d.type) || entry.kind == "본진" || entry.kind == "확장 거점";
        if (entry.kind == "길목 건물") tags.Add(idle ? ("공격 불가", Ltk.Red) : ("대공 가능", Ltk.Green));
        else if (entry.kind == "본진" || entry.kind == "확장 거점") tags.Add(("공격 불가", Ltk.Red));
        else if (idle)
        {
            if (d.isFlyingUnit) tags.Add(("비행", Ltk.Blue));
            tags.Add(("공격 불가", Ltk.Red));
        }
        else if (d.type == UnitType.Ark) // 본체는 쏘지 않고 빛날개가 공격한다
        {
            tags.Add(("비행", Ltk.Blue));
            tags.Add(("날개 공격", Ltk.Green));
            tags.Add(("대공 가능", Ltk.Green));
        }
        else if (entry.kind == "유닛" || entry.kind == "거점 방어" || entry.kind == "소환물" || entry.kind == "군주")
        {
            tags.Add(d.isRangedUnit ? ("원거리", Ltk.Green) : ("근접", Ltk.Orange));
            if (d.isFlyingUnit) tags.Add(("비행", Ltk.Blue));
            tags.Add(d.type == UnitType.SkyBlade ? ("대공 전용", Ltk.Blue) : d.isRangedUnit && d.type != UnitType.Luminar ? ("대공 가능", Ltk.Green) : ("대공 불가", Ltk.Red));
        }
        if (d.isMechanical || IsBuilding(entry)) tags.Add(("기계", Ltk.Blue));
        if (!IsBuilding(entry))
        {
            bool huge = UnitKinds.IsHuge(d.type, entry.kind == "군주");
            tags.Add((UnitKinds.SizeText(d.type, entry.kind == "군주"), huge ? Ltk.Orange : Ltk.Purple));
        }
        // 태그가 많으면 칸을 좁혀 카드 안에 모두 담는다.
        float step = Mathf.Min(118f, 496f / tags.Count);
        for (int i = 0; i < tags.Count; i++)
        {
            var chip = Ltk.Box(card, 190f + i * step, 78f, step - 6f, 34f, tags[i].Item2);
            var word = Ltk.Text(chip.transform, 2f, 2f, step - 10f, 30f, tags[i].Item1, 17f, Ltk.Cream, TextAlignmentOptions.Center);
            word.enableAutoSizing = true;
            word.fontSizeMin = 13f;
            word.fontSizeMax = 17f;
        }

        bool building = IsBuilding(entry);
        string cost = entry.kind == "군주" ? "\"나를 지켜라!\" 전용" : entry.kind == "본진" ? "처음부터 있음" : entry.kind == "소환물" ? "비용과 인구 없음" : $"철 {d.ironCost}   기름 {d.oilCost}";
        string time = entry.kind == "유닛" ? $"   생산 {GameRules.BuildSeconds(d.type):0}초   인구 {GameRules.Population(d.type)}" : "";
        Ltk.Text(card, 190f, 126f, 480f, 40f, cost + time, 20f, Ltk.Ink);

        if (detailed && guide != null)
        {
            var guideText = Ltk.Text(card, 22f, 176f, 648f, 500f, guide, 20f, Ltk.Ink, TextAlignmentOptions.TopLeft);
            guideText.textWrappingMode = TextWrappingModes.Normal;
            guideText.enableAutoSizing = true;
            guideText.fontSizeMin = 17f;
            guideText.fontSizeMax = 20f;
            return;
        }

        var about = Ltk.Text(card, 22f, 188f, 648f, 110f,
                             (string.IsNullOrEmpty(d.description) ? "설명이 아직 없습니다." : d.description.Replace("\\n", "\n")) + (entry.kind == "군주" ? "" : Source(d.type)), 20f, Ltk.Ink, TextAlignmentOptions.TopLeft);
        about.textWrappingMode = TextWrappingModes.Normal;

        // 막대는 같은 종족의 유닛끼리, 건물끼리 견줘 가장 큰 값을 가득 찬 것으로 본다.
        float y = 314f;
        if (UnitKinds.IsCastle(d.type)) { Ltk.Text(card, 22f, y, 648f, 32f, "무적이라 체력과 보호막이 없습니다", 20f, Ltk.Ink); y += 36f; }
        else Bar(card, ref y, "체력", d.hp, Max(all, building, u => u.hp), Ltk.Green, $"{d.hp:0}");
        if (d.shield > 0f && !UnitKinds.IsCastle(d.type)) Bar(card, ref y, "보호막", d.shield, Max(all, building, u => u.shield), Ltk.Blue, $"{d.shield:0}");
        Bar(card, ref y, "방어력", d.defense, Max(all, building, u => u.defense), Ltk.Blue, $"{d.defense:0}");
        if (building) return;
        if (idle)
        {
            if (d.type == UnitType.Healer) Bar(card, ref y, "치유량", d.attackDamage, d.attackDamage, Ltk.Green, $"{d.attackDamage:0}");
            Bar(card, ref y, "이동 속도", d.moveSpeed, Max(all, false, u => u.moveSpeed), Ltk.Gold, $"{d.moveSpeed:0.00}");
            return;
        }
        Bar(card, ref y, "공격력", d.attackDamage, Max(all, false, u => u.attackDamage), Ltk.Red, $"{d.attackDamage:0}");
        Bar(card, ref y, "공격 간격", d.attackCooldown, Max(all, false, u => u.attackCooldown), Ltk.Orange, $"{d.attackCooldown:0.0}초");
        Bar(card, ref y, "초당 피해", Dps(d), Max(all, false, Dps), Ltk.Red, $"{Dps(d):0.0}");
        Bar(card, ref y, "사거리", d.attackRange, Max(all, false, u => u.attackRange), Ltk.Purple, $"{d.attackRange:0.0}");
        Bar(card, ref y, "이동 속도", d.moveSpeed, Max(all, false, u => u.moveSpeed), Ltk.Gold, $"{d.moveSpeed:0.00}");
    }

    private static float Dps(UnitData d) => d.attackCooldown > 0f ? d.attackDamage / d.attackCooldown : 0f;

    private static float Max(List<Entry> all, bool buildings, System.Func<UnitData, float> value)
    {
        float max = 0.001f;
        // 무적인 수비병은 체력이 수만으로 적혀 있어 기준에서 뺀다(넣으면 다른 유닛의 막대가 보이지 않는다).
        foreach (var e in all)
            if (IsBuilding(e) == buildings && e.kind != "군주" && !UnitKinds.IsCastle(e.data.type)) max = Mathf.Max(max, value(e.data));
        return max;
    }

    private static void Bar(Transform card, ref float y, string label, float value, float max, Color color, string shown)
    {
        Ltk.Text(card, 22f, y, 130f, 34f, label, 20f, Ltk.Ink);
        Ltk.Box(card, 160f, y + 6f, 400f, 22f, Ltk.Shade);
        float width = 400f * Mathf.Clamp01(value / max);
        if (width > 4f) Ltk.Box(card, 160f, y + 6f, Mathf.Max(30f, width), 22f, color);
        Ltk.Text(card, 574f, y, 100f, 34f, shown, 20f, Ltk.Ink, TextAlignmentOptions.Right);
        y += 48f;
    }

    private void DrawUpgrades()
    {
        Angelic.Install();
        if (UpgradeManager.I == null || UpgradeManager.I.allUpgrades == null) return;
        string[] heads = { "휴머닉", "데모닉", "엔젤릭" };
        for (int i = 0; i < 3; i++)
        {
            int race = i;
            Ltk.Button(body, i * 162f, 58f, 154f, 40f, heads[i], upgradeRace == i ? (i == 0 ? Ltk.Blue : i == 1 ? Ltk.Red : Ltk.Orange) : Ltk.Card,
                       upgradeRace == i ? Ltk.Cream : Ltk.Ink, () => { upgradeRace = race; Draw(); });
        }
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            Ltk.Button(body, 530f + i * 200f, 58f, 192f, 40f, RaceUpgrades.TabNames[i], upgradeTab == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { upgradeTab = index; Draw(); });
        }
        var list = new List<UpgradeData>();
        foreach (var u in UpgradeManager.I.allUpgrades)
            if (u != null && (u.isCommonUpgrade || u.raceRequirement == (UnitRace)upgradeRace) && RaceUpgrades.Tab(u) == upgradeTab)
                list.Add(u);

        // 아이콘은 경기 중 업그레이드 창과 같은 크기(148)로 보여 준다. 다 안 들어가므로 아래로 끌어서 본다.
        const float VIEW_W = 1368f, VIEW_H = 642f, CARD_W = 448f, CARD_H = 184f, ICON = 148f, TEXT_X = ICON + 22f, TEXT_W = CARD_W - TEXT_X - 10f;
        var view = Ltk.Box(body, 0f, 110f, VIEW_W, VIEW_H, new Color(0f, 0f, 0f, 0f), false);
        view.raycastTarget = true;
        view.gameObject.AddComponent<RectMask2D>();
        var content = Ltk.Area(view.transform, 0f, 0f, VIEW_W, Mathf.Max(VIEW_H, (list.Count + 2) / 3 * (CARD_H + 10f)));
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        for (int i = 0; i < list.Count; i++)
        {
            var u = list[i];
            var card = Ltk.Box(content, (i % 3) * (CARD_W + 12f), (i / 3) * (CARD_H + 10f), CARD_W, CARD_H, Ltk.Card).transform;
            Icon(card, 12f, (CARD_H - ICON) * 0.5f, ICON, u.icon);
            Ltk.Text(card, TEXT_X, 10f, TEXT_W, 32f, u.upgradeName, 24f, Ltk.Ink);
            Ltk.Text(card, TEXT_X, 42f, TEXT_W, 26f, $"철 {u.ironCost} 기름 {u.oilCost} · {GameRules.ResearchSeconds(u):0}초", 18f, Ltk.Purple);
            var text = Ltk.Text(card, TEXT_X, 72f, TEXT_W, CARD_H - 78f, (u.description ?? "").Replace("\\n", "\n"), 20f, Ltk.Ink, TextAlignmentOptions.TopLeft);
            text.textWrappingMode = TextWrappingModes.Normal;
        }
    }

    // ───────── 환경설정 ─────────
    private void DrawSettings()
    {
        var left = Ltk.Box(body, 0f, 0f, 678f, 750f, Ltk.Card).transform;
        Section(left, 18f, "소리", Ltk.Orange);
        Toggle(left, 72f, "효과음", GameSettings.Sound, v => GameSettings.Sound = v);
        // 켬·끔 단추 왼쪽의 빈 자리에 전투음 크기와 자연 소리를 둔다.
        Ltk.Button(left, 140f, 72f, 170f, 56f, "전투음 " + (GameSettings.Combat <= 0f ? "끔" : $"{Mathf.RoundToInt(GameSettings.Combat * 100f)}%"), Ltk.Paper, Ltk.Ink,
                   () => { GameSettings.Combat = GameSettings.Combat > 0.8f ? 0.7f : GameSettings.Combat > 0.5f ? 0.4f : GameSettings.Combat > 0.2f ? 0f : 1f; Apply(); Save(); Draw(); }, 20f);
        bool breeze = GameSettings.Ambience;
        Ltk.Button(left, 320f, 72f, 170f, 56f, breeze ? "자연 소리 켬" : "자연 소리 끔", Ltk.Paper, Ltk.Ink,
                   () => { GameSettings.Ambience = !breeze; Save(); Draw(); }, 20f);
        Stepper(left, 132f, "효과음 크기", $"{Mathf.RoundToInt(GameSettings.Volume * 100f)}%", GameSettings.Volume,
                d => { GameSettings.Volume = Mathf.Clamp01(Mathf.Round((GameSettings.Volume + d * 0.1f) * 10f) / 10f);
                       Signals.Raise(Signals.Kind.Preview, new Vector3(0f, -200f, 0f)); }); // 바꾼 크기를 바로 들려준다
        Stepper(left, 192f, "배경음악", GameSettings.Music > 0f ? $"{Mathf.RoundToInt(GameSettings.Music * 100f)}%" : "끔", GameSettings.Music,
                d => GameSettings.Music = Mathf.Clamp01(Mathf.Round((GameSettings.Music + d * 0.1f) * 10f) / 10f));
        Section(left, 256f, "카메라", Ltk.Blue);
        Stepper(left, 310f, "이동 속도", $"{GameSettings.CameraSpeed:0.00}배", (GameSettings.CameraSpeed - 0.5f) / 1.5f,
                d => GameSettings.CameraSpeed = Mathf.Clamp(GameSettings.CameraSpeed + d * 0.25f, 0.5f, 2f));
        Toggle(left, 370f, "화면 가장자리 이동", GameSettings.EdgeScroll, v => GameSettings.EdgeScroll = v);
        Toggle(left, 430f, "마우스를 창에 가두기", GameSettings.ConfineCursor, v => GameSettings.ConfineCursor = v);
        Toggle(left, 490f, "거점 파괴 때 흔들림", GameSettings.ScreenShake, v => GameSettings.ScreenShake = v);
        Section(left, 554f, "화면", Ltk.Green);
        Ltk.Text(left, 32f, 618f, 150f, 36f, "전체 화면", 22f, Ltk.Ink);
        Ltk.Button(left, 184f, 608f, 110f, 56f, Screen.fullScreen ? "켬" : "끔", Screen.fullScreen ? Ltk.Green : Ltk.Shade, Screen.fullScreen ? Ltk.Cream : Ltk.Ink,
                   () => { Screen.fullScreen = !Screen.fullScreen; Draw(); }, 22f);
        Ltk.Text(left, 338f, 618f, 160f, 36f, "색약 표시", 22f, Ltk.Ink);
        bool blind = TeamColors.ColorBlind;
        Ltk.Button(left, 500f, 608f, 150f, 56f, blind ? "켬" : "끔", blind ? Ltk.Green : Ltk.Shade, blind ? Ltk.Cream : Ltk.Ink,
                   () => { TeamColors.ColorBlind = !blind; Draw(); }, 22f);

        Toggle(left, 674f, "다친 유닛만 체력 막대" + Hotkeys.Key("F4"), GameSettings.HurtBarsOnly, v => GameSettings.SetHurtBars(v));

        var right = Ltk.Box(body, 690f, 0f, 678f, 750f, Ltk.Card).transform;
        Section(right, 18f, "적 난이도", Ltk.Red);
        for (int i = 0; i < 3; i++)
        {
            var level = (Difficulty.Level)i;
            Ltk.Button(right, 24f + i * 212f, 80f, 204f, 54f, Difficulty.Name(level),
                       Difficulty.Current == level ? Ltk.Gold : Ltk.Paper, Ltk.Ink, () => { Difficulty.Current = level; Draw(); }, 22f);
        }
        Section(right, 160f, TouchInput.Active ? "터치 조작" : "단축키", Ltk.Purple);
        string[,] keys =
        {
            { $"{Hotkeys.Name(Hotkeys.Act.Hold)} / Shift+{Hotkeys.Name(Hotkeys.Act.Hold)}", "맨 앞, 모든 거점 버티기 (안에서 회복)" },
            { $"{Hotkeys.Name(Hotkeys.Act.Advance)} / {Hotkeys.Name(Hotkeys.Act.Retreat)}", "전진, 후퇴" }, { Hotkeys.Name(Hotkeys.Act.Lane), "갈래 바꾸기" },
            { $"{Hotkeys.Name(Hotkeys.Act.HoldTop)} / {Hotkeys.Name(Hotkeys.Act.HoldBottom)}", "위쪽, 아래쪽 버티기" },
            { $"{Hotkeys.Name(Hotkeys.Act.Work)} / {Hotkeys.Name(Hotkeys.Act.Castle)}", "길목 건물, 수비병" }, { $"{Hotkeys.Name(Hotkeys.Act.Tower)} / {Hotkeys.Name(Hotkeys.Act.Stance)}", "감시탑으로, 교전 방식" }, { "Space / Tab", "일시정지, 배속" },
            { "WASD / 휠 / X", "이동, 확대·축소, 중앙" }, { "B / H / N", "본진, 적 본진, 마지막 경보" },
            { $"{Hotkeys.Name(Hotkeys.Act.Produce)}+숫자 / Z", "생산(Backspace 취소), 일꾼 창" }, { "I / Esc / M", "백과사전, 설정, 음소거" },
        };
        if (TouchInput.Active)
        {
            rebinding = false;
            keys = new string[,]
            {
                { "끌기", "지도 옮기기" }, { "두 손가락", "확대, 축소" }, { "길게 누르기", "집결지, 생산 취소, 배치 취소" },
                { "분대 길게", "분대 해산" }, { "분대 두 번", "대기 병력 모두 편성" }, { "거점 위 단추", "그 거점만 버티기" },
                { "감시탑 누르기", "병력 보내기" }, { "작은 지도", "누른 곳 보기" }, { "뒤로 가기", "창 닫기, 설정" },
            };
        }
        else Ltk.Button(right, 446f, 164f, 206f, 38f, rebinding ? "목록으로" : "단축키 바꾸기", Ltk.Paper, Ltk.Ink,
                   () => { rebinding = !rebinding; waiting = -1; keyNote = ""; Draw(); }, 20f);
        if (rebinding) DrawRebind(right);
        else for (int i = 0; i < keys.GetLength(0); i++)
        {
            // 줄이 늘어도 아래 단추(600)에 닿지 않는 간격
            var cap = Ltk.Box(right, 24f, 214f + i * 34f, 170f, 31f, Ltk.Shade);
            Ltk.Text(cap.transform, 6f, 0f, 158f, 31f, keys[i, 0], 19f, Ltk.Ink, TextAlignmentOptions.Center);
            Ltk.Text(right, 212f, 215f + i * 34f, 440f, 30f, keys[i, 1], 19f, Ltk.Ink);
        }
        Ltk.Button(right, 24f, 600f, 204f, 58f, "설정 기본값", Ltk.Paper, Ltk.Ink, () => { GameSettings.Defaults(); MiniMap.Mode = MiniMap.ZOOMED; Todo.Enabled = true; TeamColors.ColorBlind = false; GameSettings.SetHurtBars(false); Hotkeys.Defaults(); Apply(); Draw(); });
        Ltk.Button(right, 24f, 674f, 306f, 56f, $"작은 지도: {MiniMap.ModeName(MiniMap.Mode)} (K)", Ltk.Paper, Ltk.Ink,
                   () => { MiniMap.Mode = (MiniMap.Mode + 1) % 3; Draw(); }, 22f);
        Ltk.Button(right, 346f, 674f, 306f, 56f, $"할 일 표시: {(Todo.Enabled ? "켬" : "끔")}", Ltk.Paper, Ltk.Ink,
                   () => { Todo.Enabled = !Todo.Enabled; Draw(); }, 22f);
        if (GameManager.I != null && GameManager.I.isGameStarted && !Versus.Active) // 멀티 대전은 혼자 다시 시작할 수 없다
            Ltk.Button(right, 236f, 600f, 204f, 58f, armed == 1 ? "한 번 더: 다시" : "다시 하기", Ltk.Orange, Ltk.Cream,
                   () => { if (armed != 1) { armed = 1; Draw(); return; } Arena.Running = false; Close(); GameManager.I.RestartGame(); });
        Ltk.Button(right, 448f, 600f, 204f, 58f, armed == 2 ? "한 번 더: 종료" : "게임 종료", Ltk.Red, Ltk.Cream,
                   () => { if (armed != 2) { armed = 2; Draw(); return; } Save(); Quit(); });
    }

    // 경기 중에 로비로 나간다. 잘못 누르지 않게 한 번 더 묻는다.
    private void LobbyButton(Transform head)
    {
        TextMeshProUGUI words = null;
        bool sure = false;
        var button = Ltk.Button(head, W - 32f - 420f, 10f, 250f, 46f, "로비로", Ltk.Gold, Ltk.Ink, () =>
        {
            if (!sure) { sure = true; if (words != null) words.text = "한 번 더: 로비로"; return; }
            Close();
            GameHUD.BackToLobby();
        });
        words = button.GetComponentInChildren<TextMeshProUGUI>();
    }

    private bool rebinding;
    private int waiting = -1; // 새 키를 기다리는 기능
    private string keyNote = "";

    private void DrawRebind(Transform right)
    {
        for (int i = 0; i < Hotkeys.Names.Length; i++)
        {
            int index = i;
            Ltk.Button(right, 24f, 214f + i * 31f, 170f, 29f, waiting == i ? "키 입력..." : Hotkeys.Name((Hotkeys.Act)i),
                       waiting == i ? Ltk.Gold : Ltk.Paper, Ltk.Ink, () => { waiting = index; keyNote = ""; Draw(); }, 19f);
            Ltk.Text(right, 212f, 214f + i * 31f, 440f, 29f, Hotkeys.Names[i] + (Hotkeys.Changed((Hotkeys.Act)i) ? "  (바꿈)" : ""), 19f,
                     Hotkeys.Changed((Hotkeys.Act)i) ? Ltk.Blue : Ltk.Ink);
        }
        string hint = keyNote.Length > 0 ? keyNote : waiting >= 0 ? "새 글자 키를 누르세요" : "바꿀 키를 누르세요. 겹치면 서로 바뀝니다.";
        Ltk.Text(right, 24f, 558f, 630f, 30f, hint, 18f, Ltk.Purple);
    }

    private void CaptureKey()
    {
        if (waiting < 0 || page == Page.None || !Input.anyKeyDown) return;
        for (var key = KeyCode.A; key <= KeyCode.Z; key++)
        {
            if (!Input.GetKeyDown(key)) continue;
            if (Hotkeys.Set((Hotkeys.Act)waiting, key)) { waiting = -1; keyNote = ""; }
            else keyNote = $"{key} 키는 다른 기능이 씁니다. 다른 키를 누르세요.";
            Draw();
            return;
        }
    }

    private static void Section(Transform parent, float y, string title, Color color)
    {
        var bar = Ltk.Box(parent, 18f, y, 642f, 46f, color);
        Ltk.Text(bar.transform, 16f, 6f, 600f, 34f, title, 24f, Ltk.Cream);
    }

    private void Toggle(Transform parent, float y, string label, bool on, System.Action<bool> set)
    {
        Ltk.Text(parent, 32f, y + 10f, 360f, 36f, label, 22f, Ltk.Ink);
        Ltk.Button(parent, 500f, y, 150f, 56f, on ? "켬" : "끔", on ? Ltk.Green : Ltk.Shade, on ? Ltk.Cream : Ltk.Ink,
                   () => { set(!on); Apply(); Draw(); }, 22f);
    }

    private void Stepper(Transform parent, float y, string label, string shown, float fill, System.Action<int> step)
    {
        Ltk.Text(parent, 32f, y + 10f, 180f, 36f, label, 22f, Ltk.Ink);
        Ltk.Button(parent, 220f, y, 62f, 56f, "-", Ltk.Paper, Ltk.Ink, () => { step(-1); Apply(); Draw(); }, 30f);
        Ltk.Box(parent, 292f, y + 17f, 190f, 22f, Ltk.Shade);
        if (fill > 0.02f) Ltk.Box(parent, 292f, y + 17f, Mathf.Max(30f, 190f * fill), 22f, Ltk.Gold);
        Ltk.Button(parent, 492f, y, 62f, 56f, "+", Ltk.Paper, Ltk.Ink, () => { step(1); Apply(); Draw(); }, 30f);
        Ltk.Text(parent, 562f, y + 10f, 92f, 36f, shown, 20f, Ltk.Ink, TextAlignmentOptions.Right);
    }

    // ───────── 저장 ─────────
    private static void Load()
    {
        GameSettings.Volume = PlayerPrefs.GetFloat("lt.volume", 0.8f);
        GameSettings.Music = PlayerPrefs.GetFloat("lt.music", 0.6f);
        GameSettings.Combat = PlayerPrefs.GetFloat("lt.combat", 1f);
        GameSettings.Ambience = PlayerPrefs.GetInt("lt.ambience", 1) == 1;
        GameSettings.CameraSpeed = PlayerPrefs.GetFloat("lt.camera", 1f);
        GameSettings.Sound = PlayerPrefs.GetInt("lt.sound", 1) == 1;
        GameSettings.EdgeScroll = PlayerPrefs.GetInt("lt.edge", 1) == 1;
        GameSettings.ScreenShake = PlayerPrefs.GetInt("lt.shake", 1) == 1;
        GameSettings.ConfineCursor = PlayerPrefs.GetInt("lt.confine", 1) == 1;
        Difficulty.Current = (Difficulty.Level)Mathf.Clamp(PlayerPrefs.GetInt("lt.difficulty", 1), 0, 2);
        Apply();
    }

    private static void Save()
    {
        PlayerPrefs.SetFloat("lt.volume", GameSettings.Volume);
        PlayerPrefs.SetFloat("lt.music", GameSettings.Music);
        PlayerPrefs.SetFloat("lt.combat", GameSettings.Combat);
        PlayerPrefs.SetInt("lt.ambience", GameSettings.Ambience ? 1 : 0);
        PlayerPrefs.SetFloat("lt.camera", GameSettings.CameraSpeed);
        PlayerPrefs.SetInt("lt.sound", GameSettings.Sound ? 1 : 0);
        PlayerPrefs.SetInt("lt.edge", GameSettings.EdgeScroll ? 1 : 0);
        PlayerPrefs.SetInt("lt.shake", GameSettings.ScreenShake ? 1 : 0);
        PlayerPrefs.SetInt("lt.confine", GameSettings.ConfineCursor ? 1 : 0);
        PlayerPrefs.SetInt("lt.difficulty", (int)Difficulty.Current);
        PlayerPrefs.Save();
    }

    private static void Apply()
    {
        Cursor.lockState = GameSettings.ConfineCursor ? CursorLockMode.Confined : CursorLockMode.None;
    }
}
