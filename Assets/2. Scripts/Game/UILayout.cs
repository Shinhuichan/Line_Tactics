using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 씬을 고치지 않고 실행할 때 화면 배치를 다시 잡는다. 기준 해상도는 1920x1080이고,
// 화면이 더 작으면 전체를 줄이고 더 넓으면 남는 폭을 가운데에 둔다. Enabled를 끄면 원래 배치로 돌아간다.
public class UILayout : MonoBehaviour
{
    public static bool Enabled = true;
    public static readonly Vector2 Reference = new Vector2(1920f, 1080f);

    // 글자 크기는 세 가지만 쓴다.
    private const float FONT_SMALL = 15f, FONT_NORMAL = 20f, FONT_LARGE = 26f;
    private const float QUEUE_Y = BAR_HEIGHT + 8f;
    // 휴대폰은 화면이 작아 대기열 칸과 글씨를 키운다.
    private static float QUEUE_SLOT => ScreenFit.Phone ? 72f : 60f;
    // 만들고 있는 첫 칸은 훨씬 크게 두고, 남은 시간은 그림 아래 띠에 적는다.
    private static float QUEUE_HEAD => ScreenFit.Phone ? 120f : 100f;
    private static float QUEUE_STRIP => ScreenFit.Phone ? 32f : 26f;
    private static float QueueX(int index) => index == 0 ? 0f : QUEUE_HEAD + 8f + (index - 1) * (QUEUE_SLOT + 4f);
    private static float TIME_FONT => ScreenFit.Phone ? 26f : 19f;
    private static float SIDE_Y => QUEUE_Y + QUEUE_HEAD + 10f;
    private const float MARGIN = 10f;
    private const float BAR_HEIGHT = 220f;
    private const float CELL = 100f, GAP = 5f;
    private const int COLUMNS = 7;              // 유닛 12종 + 성채 방어 유닛이 두 줄에 들어간다
    private const float TACTICAL_X = 750f, TACTICAL_WIDTH = 400f;
    private const float DASHBOARD_MIN_HEIGHT = 186f;
    private const float DASHBOARD_WIDTH = 290f;             // 맵을 덜 가리게 오른쪽 끝의 좁고 긴 창
    private const float ROW_MIN = 86f, ROW_MAX = 146f;      // 거점 하나: 이름과 그 아래 칸. 거점이 많으면 낮은 줄이 된다
    public const float TACTICAL_END = TACTICAL_X + TACTICAL_WIDTH;
    private const float DASHBOARD_EDGE = 58f, DASHBOARD_TOP = 140f; // 제목과 테두리, 화면 위에 남길 자리

    private readonly Dictionary<string, RectTransform> ui = new Dictionary<string, RectTransform>();
    private readonly List<SpawnSlot> slots = new List<SpawnSlot>();
    private readonly List<CanvasGroup> inGameOnly = new List<CanvasGroup>();
    private RectTransform workerRows, dashboard;
    private TMP_FontAsset font;
    public static Font HudFont { get; private set; } // IMGUI 화면도 같은 글꼴을 쓴다
    public static TMP_FontAsset TmpFont { get; private set; }
    private readonly HashSet<TMP_Text> styled = new HashSet<TMP_Text>();
    private Canvas[] canvases;
    private float canvasesAt;
    private readonly List<TextMeshProUGUI> found = new List<TextMeshProUGUI>(), texts = new List<TextMeshProUGUI>();
    private readonly List<QueueSlot> queue = new List<QueueSlot>();
    private Image timeBack; // 첫 칸의 남은 시간 바탕
    private TextMeshProUGUI population;
    private VerticalScrollCamera scroller;
    private bool lookedAtHome;
    private float timer;

    private class SpawnSlot
    {
        public UnitSpawnButton unit;    // null이면 성채 방어 유닛 버튼
        public TextMeshProUGUI label;
        public Image icon;
        public TextMeshProUGUI count;
        public TextMeshProUGUI time;
        public RectTransform saving; // 자원이 얼마나 모였는지 보여 주는 막대
    }

    private class QueueSlot
    {
        public Image background, icon;
        public GameObject cancel; // 누르면 취소된다는 ×
        public TextMeshProUGUI text;
        public RectTransform fill;
    }

    // 생산 버튼: 오른쪽 클릭은 그 유닛 예약 하나 취소, Shift+클릭은 5개 예약.
    private class CardInput : MonoBehaviour, IPointerClickHandler
    {
        public UnitSpawnButton unit;

        public void OnPointerClick(PointerEventData e)
        {
            if (SpawnManager.I == null || unit == null) return;
            bool cancel = e.button == PointerEventData.InputButton.Right || TouchInput.LongPressed; // 길게 누르면 예약 취소
            if (!cancel && e.button == PointerEventData.InputButton.Left)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (!shift) return; // 한 번 누른 것은 버튼이 처리한다
                for (int i = 0; i < 4; i++) SpawnManager.I.SpawnUnit(unit.unitIndex);
            }
            else if (cancel)
            {
                var data = SpawnManager.I.GetUnitData(unit.unitIndex);
                var orders = SpawnManager.I.Orders("Player");
                for (int i = orders.Count - 1; i >= 0; i--)
                    if (orders[i].data == data) { SpawnManager.I.CancelOrder("Player", i); return; }
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Create();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Create();

    private static void Create()
    {
        if (Enabled && FindFirstObjectByType<UILayout>() == null) new GameObject("UILayout").AddComponent<UILayout>();
    }

    private void Start() => Apply();

    private static readonly List<RectTransform> windows = new List<RectTransform>();
    private static readonly Vector3[] corner = new Vector3[4];

    // 화면 좌표의 사각형이 열려 있는 정보창·일꾼 창·지휘 창·분대 창과 겹치는가
    public static bool OverWindow(Rect area)
    {
        foreach (var window in windows)
        {
            if (window == null || !window.gameObject.activeInHierarchy) continue;
            bool seen = true;
            for (var t = window.transform; seen && t != null; t = t.parent)
            {
                var group = t.GetComponent<CanvasGroup>();
                if (group != null && group.alpha < 0.05f) seen = false;
            }
            if (!seen) continue;
            window.GetWorldCorners(corner);
            if (area.xMin < corner[2].x && area.xMax > corner[0].x && area.yMin < corner[2].y && area.yMax > corner[0].y) return true;
        }
        return false;
    }

    public void Apply()
    {
        ScaleCanvases();

        ui.Clear();
        foreach (var rect in FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!ui.ContainsKey(rect.name)) ui.Add(rect.name, rect);

        var anyText = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        if (ui.TryGetValue("Btn_Advance", out var advance))
        {
            var buttonText = advance.GetComponentInChildren<TextMeshProUGUI>(true);
            if (buttonText != null) anyText = buttonText;
        }
        font = anyText != null ? anyText.font : null;
        TmpFont = font;
        // 한글은 글자가 많아 글꼴 그림 한 장이 차면 뒤의 글자가 빈 네모로 나온다. 장을 더 만들게 한다.
        foreach (var each in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) each.isMultiAtlasTexturesEnabled = true;
        if (font != null && font.sourceFontFile != null) HudFont = font.sourceFontFile;

        LayoutBottomBar();
        LayoutTactical();
        LayoutSideButtons();
        LayoutUnitInfo();
        LayoutResource();
        BuildQueueBar();
        BuildSquadPanel();
        windows.Clear();
        foreach (var name in new[] { "UnitInfoUI", "DashBoardUI", "TacticalUI" })
            if (ui.TryGetValue(name, out var window)) windows.Add(window);
        var squad = FindFirstObjectByType<SquadPanel>();
        if (squad != null) windows.Add((RectTransform)squad.transform);
        OpenCamera();
        RefreshDynamic();
    }

    private void ScaleCanvases()
    {
        foreach (var scaler in FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var canvas = scaler.GetComponent<Canvas>();
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) continue;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
    }

    // 왼쪽 아래를 기준으로 놓는다. rightSide면 오른쪽 아래가 기준이다.
    private static void Place(RectTransform rect, float x, float y, float width, float height, bool rightSide = false)
    {
        Vector2 corner = new Vector2(rightSide ? 1f : 0f, 0f);
        rect.anchorMin = rect.anchorMax = rect.pivot = corner;
        rect.anchoredPosition = new Vector2(rightSide ? -x : x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private void LayoutBottomBar()
    {
        if (!ui.TryGetValue("MasterUI", out var bar)) return;
        var row = bar.GetComponent<HorizontalLayoutGroup>();
        if (row != null) row.enabled = false; // 가운데 정렬은 좁은 화면에서 양쪽이 잘린다
        Track(bar);

        if (ui.TryGetValue("Btn_SpawnList", out var list))
        {
            Place(list, MARGIN, 7f, COLUMNS * CELL + (COLUMNS - 1) * GAP, 2 * CELL + GAP);
            var grid = list.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = COLUMNS;
                grid.cellSize = new Vector2(CELL, CELL);
                grid.spacing = new Vector2(GAP, GAP);
                grid.childAlignment = TextAnchor.UpperLeft;
            }

            var buttons = new List<UnitSpawnButton>(list.GetComponentsInChildren<UnitSpawnButton>(true));
            buttons.Sort((a, b) => a.unitIndex.CompareTo(b.unitIndex));
            slots.Clear();
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].transform.SetSiblingIndex(i);
                slots.Add(MakeSlot(buttons[i], (RectTransform)buttons[i].transform));
            }

            // 따로 떠 있던 성채 방어 유닛 버튼을 유닛 목록의 마지막 칸으로 넣는다.
            if (ui.TryGetValue("Btn_BaseUnit", out var defense))
            {
                defense.SetParent(list, false);
                defense.SetAsLastSibling();
                slots.Add(MakeSlot(null, defense));
            }
        }

        if (ui.TryGetValue("DashBoardUI", out dashboard))
        {
            Place(dashboard, MARGIN, SIDE_Y, DASHBOARD_WIDTH, DASHBOARD_MIN_HEIGHT, true); // 아래 자리는 분대 창이 쓴다
            ui.TryGetValue("SimpleUI_IG", out workerRows);
            BuildScroll();
            BuildFold();
        }
        // Command_Btn은 일꾼 현황 위에 뜨게 한다.
        if (ui.TryGetValue("Command_Btn", out var command)) Place(command, MARGIN + DASHBOARD_WIDTH + 10f, SIDE_Y, 200f, 200f, true);
    }

    // 일꾼 창은 맵을 가리므로 평소에는 제목 줄만 두고, 단추나 Z 키로 펼친다.
    private static bool workersOpen;
    private TextMeshProUGUI foldLabel;

    private void BuildFold()
    {
        workersOpen = PlayerPrefs.GetInt("lt.workers", 0) == 1;
        if (dashboard.Find("LtkFold") != null) return;
        var holder = new GameObject("LtkFold", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(dashboard, false);
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1f, 1f);
        holder.anchoredPosition = new Vector2(-10f, -7f);
        holder.sizeDelta = new Vector2(116f, 36f);
        var button = Ltk.Button(holder, 0f, 0f, 116f, 36f, "", Ltk.Gold, Ltk.Ink, ToggleWorkers).transform;
        foldLabel = Ltk.Text(button, 4f, 2f, 108f, 32f, "", 20f, Ltk.Ink, TextAlignmentOptions.Center);
        // 좁은 창의 제목 줄에는 쉬는 일꾼 수와 접기 단추만 둔다.
        var title = dashboard.Find("TitleUI/Title_Text");
        if (title != null) title.gameObject.SetActive(false);
    }

    // 거점이 많아 창에 다 들어가지 않으면 이름 쪽을 끌거나 휠을 굴려 넘긴다. (칸을 끌면 일꾼이 옮겨진다.)
    private void BuildScroll()
    {
        if (workerRows == null || workerRows.parent != dashboard) return;
        var view = new GameObject("WorkerScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)).GetComponent<RectTransform>();
        view.SetParent(dashboard, false);
        view.anchorMin = Vector2.zero;
        view.anchorMax = Vector2.one;
        view.offsetMin = new Vector2(5f, 6f);
        view.offsetMax = new Vector2(-5f, -50f);
        view.GetComponent<Image>().color = Color.clear; // 끌기와 휠을 받는 투명한 판
        workerRows.SetParent(view, false);
        workerRows.anchorMin = new Vector2(0f, 1f);
        workerRows.anchorMax = Vector2.one;
        workerRows.pivot = new Vector2(0.5f, 1f);
        workerRows.anchoredPosition = Vector2.zero;
        var scroll = view.GetComponent<ScrollRect>();
        scroll.content = workerRows;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
    }

    private void ToggleWorkers()
    {
        workersOpen = !workersOpen;
        PlayerPrefs.SetInt("lt.workers", workersOpen ? 1 : 0);
        timer = 1f; // 바로 다시 맞춘다
    }

    private SpawnSlot MakeSlot(UnitSpawnButton unit, RectTransform button)
    {
        var slot = new SpawnSlot { unit = unit };
        var portrait = button.Find("Img_Potrait");
        if (portrait != null)
        {
            slot.icon = portrait.GetComponent<Image>();
            var rect = (RectTransform)portrait;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(8f, ScreenFit.Phone ? 44f : 34f); // 아래는 이름과 가격 자리
            rect.offsetMax = new Vector2(-8f, -4f);
            if (slot.icon != null) slot.icon.preserveAspect = true;
        }

        var existing = button.Find("CostLabel");
        var go = existing != null ? existing.gameObject : new GameObject("CostLabel", typeof(RectTransform));
        go.transform.SetParent(button, false);
        var area = (RectTransform)go.transform;
        area.anchorMin = new Vector2(0f, 0f);
        area.anchorMax = new Vector2(1f, 0f);
        area.pivot = new Vector2(0.5f, 0f);
        area.anchoredPosition = new Vector2(0f, ScreenFit.Phone ? 2f : 3f);
        area.sizeDelta = ScreenFit.Phone ? new Vector2(-2f, 42f) : new Vector2(-6f, 32f);

        slot.label = go.GetComponent<TextMeshProUGUI>();
        if (slot.label == null) slot.label = go.AddComponent<TextMeshProUGUI>();
        if (font != null) slot.label.font = font;
        slot.label.alignment = TextAlignmentOptions.Center;
        slot.label.enableAutoSizing = true;
        slot.label.fontSizeMin = 9f;
        slot.label.fontSizeMax = ScreenFit.Phone ? 20f : FONT_SMALL;
        slot.label.lineSpacing = ScreenFit.Phone ? -12f : 0f;
        slot.label.color = new Color32(36, 34, 44, 255);
        slot.label.raycastTarget = false;

        slot.count = ChildText(button, "CountLabel");
        var badge = (RectTransform)slot.count.transform;
        badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 1f);
        badge.anchoredPosition = new Vector2(-5f, -3f);
        badge.sizeDelta = new Vector2(46f, 22f);
        slot.count.alignment = TextAlignmentOptions.Right;
        slot.count.fontSize = FONT_SMALL;

        slot.time = ChildText(button, "TimeLabel");
        var corner = (RectTransform)slot.time.transform;
        corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(0f, 1f);
        corner.anchoredPosition = new Vector2(5f, -3f);
        corner.sizeDelta = ScreenFit.Phone ? new Vector2(58f, 28f) : new Vector2(46f, 22f);
        slot.time.alignment = TextAlignmentOptions.Left;
        slot.time.fontSize = ScreenFit.Phone ? 21f : FONT_SMALL;
        slot.time.textWrappingMode = TextWrappingModes.NoWrap;

        if (unit != null)
        {
            var input = button.GetComponent<CardInput>();
            if (input == null) input = button.gameObject.AddComponent<CardInput>();
            input.unit = unit;
        }

        var bar = button.Find("SavingFill");
        if (bar == null)
        {
            var made = new GameObject("SavingFill", typeof(RectTransform), typeof(Image));
            made.transform.SetParent(button, false);
            bar = made.transform;
            var image = made.GetComponent<Image>();
            image.color = new Color32(70, 170, 80, 255);
            image.raycastTarget = false;
        }
        slot.saving = (RectTransform)bar;
        slot.saving.anchorMin = slot.saving.anchorMax = Vector2.zero;
        slot.saving.pivot = Vector2.zero;
        slot.saving.offsetMin = slot.saving.offsetMax = Vector2.zero;

        if (button.GetComponent<UniversalHover>() == null) button.gameObject.AddComponent<UniversalHover>();
        return slot;
    }

    private TextMeshProUGUI ChildText(Transform parent, string name)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing.GetComponent<TextMeshProUGUI>();
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        if (font != null) text.font = font;
        text.color = new Color32(36, 34, 44, 255);
        text.raycastTarget = false;
        return text;
    }

    private void LayoutTactical()
    {
        if (!ui.TryGetValue("TacticalUI", out var panel)) return;
        Place(panel, TACTICAL_X, 5f, TACTICAL_WIDTH, BAR_HEIGHT - 10f);

        if (ui.TryGetValue("Txt_Status", out var status))
        {
            status.sizeDelta = new Vector2(status.sizeDelta.x, 28f);
            var text = status.GetComponent<TextMeshProUGUI>();
            if (text != null) { text.enableAutoSizing = true; text.fontSizeMin = 10f; text.fontSizeMax = 24f; }
        }

        if (ui.TryGetValue("Btn_Horizontal", out var row))
        {
            var group = row.GetComponent<HorizontalLayoutGroup>();
            if (group != null)
            {
                group.padding = new RectOffset(8, 8, 0, 0);
                group.spacing = 6f;
                group.childControlWidth = true; // 단추 폭(140×3)이 창(400)보다 넓어 양옆으로 넘쳤다
                group.childForceExpandWidth = true;
            }

            Label("Btn_Retreat", Cmd("전군 후퇴", Hotkeys.Act.Retreat));
            Label("Btn_Advance", Cmd("전군 전진", Hotkeys.Act.Advance));
            // 전체 버티기 단추는 쓰지 않는다. 갈래는 위의 큰 두 칸에서 고르고, 버티기는 거점을 눌러서 한다.
            if (ui.TryGetValue("Btn_Siege", out var siege)) siege.gameObject.SetActive(false);
            if (panel.Find("LaneRow") == null) BuildLanes(panel, row);

            // 둘째 줄은 [후퇴] [버티기] [전진], 셋째 줄은 감시탑 한 줄.
            if (row.Find("Btn_Hold") == null)
            {
                var go = new GameObject("Btn_Hold", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(row, false);
                ui["Btn_Hold"] = (RectTransform)go.transform;
                if (ui.TryGetValue("Btn_Advance", out var advance))
                {
                    go.transform.SetSiblingIndex(advance.GetSiblingIndex()); // 후퇴와 전진 사이
                    ((RectTransform)go.transform).sizeDelta = advance.sizeDelta;
                }
                go.GetComponent<Button>().onClick.AddListener(() =>
                {
                    var hud = FindFirstObjectByType<GameHUD>();
                    if (hud != null) hud.OrderHold();
                });

                var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                label.transform.SetParent(go.transform, false);
                var area = (RectTransform)label.transform;
                area.anchorMin = Vector2.zero;
                area.anchorMax = Vector2.one;
                area.offsetMin = area.offsetMax = Vector2.zero;
                if (font != null) label.font = font;
                label.text = Cmd("전군 버티기", Hotkeys.Act.Hold);
                label.enableAutoSizing = true;
                label.fontSizeMin = 14f;
                label.fontSizeMax = 24f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color32(36, 34, 44, 255);
                label.raycastTarget = false;
                BuildTower(panel, row);
            }
            foreach (Transform child in row)
            {
                var size = child.GetComponent<LayoutElement>();
                if (size == null) size = child.gameObject.AddComponent<LayoutElement>();
                size.minWidth = 0f;
                size.preferredWidth = 1f; // 남는 폭을 똑같이 나눈다
                size.flexibleWidth = 1f;
            }
        }
    }

    // 갈래 고르기: 큰 두 칸 [▲ 위쪽 길] [▼ 아래쪽 길]. 고른 쪽이 진하다.
    private readonly Image[] laneBacks = new Image[2];
    private readonly TextMeshProUGUI[] laneTexts = new TextMeshProUGUI[2];

    private void BuildLanes(RectTransform panel, RectTransform before)
    {
        var holder = (RectTransform)new GameObject("LaneRow", typeof(RectTransform)).transform;
        holder.SetParent(panel, false);
        holder.SetSiblingIndex(before.GetSiblingIndex());
        holder.sizeDelta = new Vector2(390f, 46f);
        for (int i = 0; i < 2; i++)
        {
            int lane = i == 0 ? LaneMap.LEFT : LaneMap.RIGHT; // 왼쪽 갈래가 화면의 위쪽 길
            var go = new GameObject("Btn_Lane" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(holder, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(i * 0.5f, 0f);
            rect.anchorMax = new Vector2(i * 0.5f + 0.5f, 1f);
            rect.offsetMin = new Vector2(i * 3f, 0f);
            rect.offsetMax = new Vector2((i - 1) * 3f, 0f);
            laneBacks[i] = go.GetComponent<Image>();
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                var command = TacticalCommandManager.I;
                if (command != null && command.currentLane != lane) command.ToggleLane();
            });
            var text = new GameObject("LtkLane", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(go.transform, false);
            var area = (RectTransform)text.transform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            if (font != null) text.font = font;
            text.text = i == 0 ? "▲ 위쪽 길" : "▼ 아래쪽 길";
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 26f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            laneTexts[i] = text;
        }
    }

    private void RefreshLanes()
    {
        for (int i = 0; i < 2; i++)
        {
            if (laneBacks[i] == null) continue;
            bool chosen = TacticalCommandManager.I.currentLane == (i == 0 ? LaneMap.LEFT : LaneMap.RIGHT);
            laneBacks[i].color = chosen ? new Color(1f, 0.74f, 0.16f) : new Color(0.72f, 0.69f, 0.64f);
            laneTexts[i].color = chosen ? new Color32(36, 34, 44, 255) : new Color32(95, 90, 90, 255);
        }
    }

    private Button towerButton;
    private TextMeshProUGUI towerLabel;

    // 감시탑 단추는 지휘 창의 한 줄을 다 쓴다. 중앙 거점을 지으면 눌린다.
    private void BuildTower(RectTransform panel, RectTransform after)
    {
        var go = new GameObject("Btn_Tower", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(panel, false);
        go.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
        ((RectTransform)go.transform).sizeDelta = new Vector2(390f, 40f);
        towerButton = go.GetComponent<Button>();
        towerButton.onClick.AddListener(() => { if (TacticalCommandManager.I != null) TacticalCommandManager.I.ToggleTower(); });
        towerLabel = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        towerLabel.transform.SetParent(go.transform, false);
        var area = (RectTransform)towerLabel.transform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(6f, 2f);
        area.offsetMax = new Vector2(-6f, -2f);
        if (font != null) towerLabel.font = font;
        towerLabel.enableAutoSizing = true;
        towerLabel.fontSizeMin = 14f;
        towerLabel.fontSizeMax = 24f;
        towerLabel.alignment = TextAlignmentOptions.Center;
        towerLabel.raycastTarget = false;
    }

    private TextMeshProUGUI upgradeLabel;
    private string upgradeText;

    // 연구 중이면 업그레이드 단추에 가장 먼저 끝나는 연구의 남은 시간을 적는다.
    private void RefreshResearch()
    {
        if (upgradeLabel == null)
        {
            if (!ui.TryGetValue("MasterUI", out var bar) || bar.parent == null) return;
            var button = bar.parent.Find("Btn_Upgrade");
            upgradeLabel = button != null ? button.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (upgradeLabel == null) return;
            upgradeText = upgradeLabel.text;
        }
        var upgrades = UpgradeManager.I;
        float left = float.MaxValue;
        if (upgrades != null)
            foreach (var u in upgrades.allUpgrades)
                if (u != null && upgrades.IsResearching(u, "Player")) left = Mathf.Min(left, upgrades.ResearchRemaining(u, "Player"));
        upgradeLabel.text = left < float.MaxValue ? $"{upgradeText}\n연구 {Mathf.CeilToInt(left)}초" : upgradeText;
    }

    private readonly Image[] dots = new Image[4];
    private static Sprite dot;

    // 할 일 표시 점: 생산 줄, 거점 단추, 업그레이드 단추, 분대 창의 대기 줄
    private void RefreshTodo()
    {
        bool[] on = { Todo.Production, Todo.Population, Todo.Research, Todo.Squads };
        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null && !on[i]) continue;
            if (dots[i] == null) dots[i] = MakeDot(i);
            if (dots[i] != null) dots[i].enabled = on[i];
        }
    }

    private Image MakeDot(int index)
    {
        if (!ui.TryGetValue("MasterUI", out var bar) || bar.parent == null) return null;
        var host = bar.parent.Find(index == 0 ? "QueueBar" : index == 1 ? "Btn_Outpost" : index == 2 ? "Btn_Upgrade" : "SquadPanel/Reserve");
        if (host == null) return null;
        if (dot == null)
        {
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int x = 0; x < 32; x++)
                for (int y = 0; y < 32; y++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
                    texture.SetPixel(x, y, d <= 12f ? new Color(1f, 0.82f, 0.1f) : d <= 15.5f ? new Color(0.15f, 0.12f, 0.1f) : Color.clear);
                }
            texture.Apply();
            dot = Sprite.Create(texture, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f));
        }
        var made = new GameObject("TodoDot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        made.transform.SetParent(host, false);
        var rect = (RectTransform)made.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(index == 0 ? 0f : 1f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(index == 0 ? 6f : -4f, -4f);
        rect.sizeDelta = new Vector2(18f, 18f);
        made.sprite = dot;
        made.raycastTarget = false;
        return made;
    }

    private void RefreshTower()
    {
        if (towerButton == null) return;
        bool open = RoadPath.CrossOpen("Player"), watching = TacticalCommandManager.I.watching;
        towerButton.interactable = open;
        towerLabel.text = !open ? "중앙 거점을 지으면 감시탑이 열려요" : watching ? $"감시탑 {AtTower()}명{Hotkeys.Key(Hotkeys.Act.Tower)}" : $"감시탑으로{Hotkeys.Key(Hotkeys.Act.Tower)}";
        towerLabel.color = !open ? new Color32(120, 115, 110, 255) : watching ? new Color32(190, 30, 20, 255) : new Color32(36, 34, 44, 255);
    }

    private static int AtTower()
    {
        int count = 0;
        foreach (var u in UnitController.activeUnits)
            if (ArmySquads.IsArmy(u) && ((Vector2)(u.transform.position - Watchtower.At(0))).sqrMagnitude < 25f) count++;
        return count;
    }

    // 좁은 단추에 한 줄로 쓰면 글자가 작아지므로 단축키는 아랫줄에 둔다.
    private static string Cmd(string name, Hotkeys.Act act)
    {
        string key = Hotkeys.Key(act).Trim();
        return key.Length > 0 ? $"{name}\n<size=75%>{key}</size>" : name;
    }

    private void Label(string button, string text)
    {
        if (!ui.TryGetValue(button, out var rect)) return;
        var label = rect.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null) label.text = text;
    }

    private void LayoutSideButtons()
    {
        // 업그레이드 창 안에도 Btn_Upgrade라는 이름이 있어서, 하단 바와 같은 부모에서만 찾는다.
        if (!ui.TryGetValue("MasterUI", out var bar) || bar.parent == null) return;
        var outpost = bar.parent.Find("Btn_Outpost") as RectTransform;
        var upgrade = bar.parent.Find("Btn_Upgrade") as RectTransform;
        if (outpost != null) { Place(outpost, MARGIN, SIDE_Y, 180f, 70f); Track(outpost); }
        if (upgrade != null) { Place(upgrade, MARGIN, SIDE_Y + 76f, 180f, 70f); Track(upgrade); }
        // 거점 건설 버튼 위에 길목 건물 버튼을 둔다.
        if (outpost != null && GameManager.I != null && bar.parent.Find("LtkRoadWork") == null)
        {
            var holder = new GameObject("LtkRoadWork", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(bar.parent, false);
            Place(holder, MARGIN, SIDE_Y + 152f, 180f, 70f);
            Ltk.Button(holder, 0f, 0f, 180f, 70f, $"{RoadWorks.NameOf(GameManager.I.playerRace)}\n철 {RoadWorks.Price}", Ltk.Gold, Ltk.Ink,
                       () => { if (!Spectator.Locked) RoadWorks.BeginPlacing(); }, SIDE_FONT);
            Track(holder);
        }
        // 왼쪽 단추 셋은 이름과 값을 모두 같은 크기로 적는다.
        foreach (var side in new[] { outpost, upgrade, bar.parent.Find("LtkRoadWork") as RectTransform })
        {
            var label = side != null ? side.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (label != null) SideText(label);
        }
    }

    public const float SIDE_FONT = 24f;

    // 크기를 정해 두고 자동 맞춤을 끈다. 자동 맞춤이면 글 길이마다 크기가 달라진다.
    public static void SideText(TMP_Text label)
    {
        label.enableAutoSizing = false;
        label.fontSize = SIDE_FONT;
        label.fontStyle = FontStyles.Bold;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.lineSpacing = 0f;
        label.margin = Vector4.zero;
    }

    // 유닛 정보 창은 원래 화면 아래로 벗어나 있었다. 생산 버튼 바로 위에 둔다.
    private void LayoutUnitInfo()
    {
        if (!ui.TryGetValue("UnitInfoPanel", out var holder) || !ui.TryGetValue("UnitInfoUI", out var info)) return;
        Place(holder, 200f, SIDE_Y, 400f, 160f);
        Place(info, 0f, 0f, 400f, 160f);
        info.localScale = Vector3.one;

        // "이름 :" 꼬리표가 좁아 두 줄로 터졌다. 꼬리표는 없애고 이름 칸을 넓힌다.
        var nameRow = info.Find("Area_Data/Area_Name");
        if (nameRow != null)
        {
            var caption = nameRow.Find("Title");
            if (caption != null) caption.gameObject.SetActive(false);
            var nameText = nameRow.Find("Txt_Name") as RectTransform;
            if (nameText != null) nameText.sizeDelta = new Vector2(220f, 28f);
        }
    }

    private void LayoutResource()
    {
        if (!ui.TryGetValue("ResourceUI", out var panel)) return;
        panel.anchoredPosition = new Vector2(MARGIN, -MARGIN);
        resources = panel.GetComponent<CanvasGroup>();
        if (resources == null) resources = panel.gameObject.AddComponent<CanvasGroup>();
        foreach (var name in new[] { "Area_Iron", "Area_Oil" })
        {
            var row = ui.TryGetValue(name, out var area) ? area.GetComponent<HorizontalLayoutGroup>() : null;
            if (row != null) row.padding = new RectOffset(14, 0, 0, 0);
        }
    }

    // 본진이 하단 바에 가려지지 않게 카메라가 바 높이만큼 더 내려갈 수 있게 한다.
    private const float TOP_HUD = 240f;

    private const float DASHBOARD_FOLDED = 52f;

    private void OpenCamera()
    {
        if (scroller != null) return;
        scroller = FindFirstObjectByType<VerticalScrollCamera>();
        if (scroller == null) return;
        var view = scroller.GetComponent<Camera>();
        if (view == null || !view.orthographic || Mathf.Abs(view.transform.eulerAngles.z) > 1f) return; // 가로 화면은 지도 전체가 보인다
        float canvasHeight = Screen.height / Mathf.Min(Screen.width / Reference.x, Screen.height / Reference.y);
        scroller.minY -= view.orthographicSize * 2f * (BAR_HEIGHT + QUEUE_HEAD) / canvasHeight;
        // 위쪽도 정보창 높이만큼 더 올라가서 적 본진이 창 아래로 보이게 한다.
        scroller.maxY += view.orthographicSize * 2f * TOP_HUD / canvasHeight;
    }

    private void BuildQueueBar()
    {
        if (!ui.TryGetValue("MasterUI", out var bar) || bar.parent == null || queue.Count > 0) return;

        var root = (RectTransform)new GameObject("QueueBar", typeof(RectTransform)).transform;
        root.SetParent(bar.parent, false);
        root.SetSiblingIndex(bar.GetSiblingIndex() + 1); // 업그레이드 창보다는 뒤에 있어야 한다
        Place(root, MARGIN, QUEUE_Y, QueueX(GameRules.QUEUE_LIMIT) + 240f, QUEUE_HEAD);
        Track(root);

        for (int i = 0; i < GameRules.QUEUE_LIMIT; i++)
        {
            int index = i;
            var go = new GameObject("QueueSlot" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            float size = i == 0 ? QUEUE_HEAD : QUEUE_SLOT;
            Place((RectTransform)go.transform, QueueX(i), 0f, size, size);
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (SpawnManager.I != null) SpawnManager.I.CancelOrder("Player", index);
            });

            var slot = new QueueSlot { background = go.GetComponent<Image>() };
            var icon = new GameObject("QueueIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(go.transform, false);
            if (i == 0) Place((RectTransform)icon.transform, 6f, QUEUE_STRIP + 8f, size - 12f, size - QUEUE_STRIP - 12f);
            else Place((RectTransform)icon.transform, 4f, 7f, size - 8f, size - 11f);
            slot.icon = icon.GetComponent<Image>();
            slot.icon.preserveAspect = true;
            slot.icon.raycastTarget = false;

            if (i == 0) // 남은 초는 그림을 가리지 않게 아래 띠에 적는다.
            {
                var shade = new GameObject("QueueTimeBack", typeof(RectTransform), typeof(Image));
                shade.transform.SetParent(go.transform, false);
                Place((RectTransform)shade.transform, 3f, 7f, size - 6f, QUEUE_STRIP);
                timeBack = shade.GetComponent<Image>();
                timeBack.color = new Color32(26, 26, 34, 215);
                timeBack.raycastTarget = false;
            }
            slot.text = ChildText(go.transform, "QueueText");
            if (i == 0) Place((RectTransform)slot.text.transform, 0f, 7f, size, QUEUE_STRIP);
            else Place((RectTransform)slot.text.transform, 0f, 0f, size, 22f);
            slot.text.alignment = TextAlignmentOptions.Center;
            slot.text.fontSize = i == 0 ? TIME_FONT : FONT_SMALL;
            slot.text.textWrappingMode = TextWrappingModes.NoWrap;
            if (i == 0) { slot.text.color = Color.white; }

            var fill = new GameObject("QueueFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(go.transform, false);
            slot.fill = (RectTransform)fill.transform;
            Place(slot.fill, 0f, 0f, 0f, 0f);
            var paint = fill.GetComponent<Image>();
            paint.color = new Color32(70, 170, 80, 255);
            paint.raycastTarget = false;
            // 누르면 취소된다는 표시. 누르는 자리는 칸 전체다.
            float badge = i == 0 ? 32f : 24f;
            var cross = new GameObject("QueueCancel", typeof(RectTransform), typeof(Image));
            cross.transform.SetParent(go.transform, false);
            Place((RectTransform)cross.transform, size - badge + 2f, size - badge + 2f, badge, badge);
            var red = cross.GetComponent<Image>();
            red.color = new Color32(200, 55, 45, 255);
            red.raycastTarget = false;
            var mark = ChildText(cross.transform, "QueueText");
            Place((RectTransform)mark.transform, 0f, 0f, badge, badge);
            mark.alignment = TextAlignmentOptions.Center;
            mark.fontSize = badge - 4f;
            mark.color = Color.white;
            mark.text = "×";
            slot.cancel = cross;
            queue.Add(slot);
        }

        var box = new GameObject("PopulationBox", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(root, false);
        Place((RectTransform)box.transform, QueueX(GameRules.QUEUE_LIMIT) + 6f, 6f, 230f, 40f);
        population = ChildText(box.transform, "PopulationText");
        Place((RectTransform)population.transform, 0f, 0f, 230f, 40f);
        population.alignment = TextAlignmentOptions.Center;
        population.fontSize = FONT_NORMAL;
    }

    private void BuildSquadPanel()
    {
        if (!ui.TryGetValue("MasterUI", out var bar) || bar.parent == null || FindFirstObjectByType<SquadPanel>() != null) return;
        var root = (RectTransform)new GameObject("SquadPanel", typeof(RectTransform)).transform;
        root.SetParent(bar.parent, false);
        root.SetSiblingIndex(bar.GetSiblingIndex() + 1);
        Place(root, MARGIN, 7f, SquadPanel.Width, SquadPanel.HEIGHT, true);
        Track(root);
        root.gameObject.AddComponent<SquadPanel>().Build(font);
    }

    private SquadPanel squadPanel;
    private float squadWidth;

    // 화면 폭이 바뀌면 분대 창과 그 위의 일꾼 창을 남는 폭에 다시 맞춘다.
    private void FitSquad()
    {
        if (squadPanel == null) squadPanel = FindFirstObjectByType<SquadPanel>();
        if (squadPanel == null || !(squadPanel.transform.parent is RectTransform screen) || screen.rect.width <= 0f) return;
        SquadPanel.Measure(screen.rect.width);
        if (Mathf.Abs(squadWidth - SquadPanel.Width) < 1f) return;
        squadWidth = SquadPanel.Width;
        squadPanel.Arrange();
        if (ui.TryGetValue("Command_Btn", out var command)) command.anchoredPosition = new Vector2(-(MARGIN + DASHBOARD_WIDTH + 10f), command.anchoredPosition.y);
    }

    private readonly Dictionary<BaseController, (float hp, float until)> seenHp = new Dictionary<BaseController, (float, float)>();

    // 거의 바닥난 자원은 주황색으로 적는다.
    private static string Stock(string label, int amount) =>
        amount < 300 ? $"<color=#ffb23f>{label} {amount}</color>" : $"{label} {amount}";

    // 이 거점 일꾼 가운데 길목 공사에 나간 수
    private static string Building(BaseController b)
    {
        int away = 0;
        foreach (var w in b.assignedWorkers)
            if (w != null && w.currentState == WorkerState.Building && w.targetConstructionSite == null) away++;
        return away > 0 ? $" (공사 {away})" : "";
    }

    // 거점 위에 "초소 1"처럼 이름표를 붙여 일꾼 창의 줄과 맞춰 볼 수 있게 한다.
    private void TagBases()
    {
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            var existing = b.transform.Find("NameTag");
            var tag = existing != null ? existing.GetComponent<TextMeshPro>() : null;
            if (tag == null)
            {
                tag = new GameObject("NameTag").AddComponent<TextMeshPro>();
                tag.transform.SetParent(b.transform, false);
                var scale = b.transform.lossyScale;
                tag.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f);
                tag.transform.position = b.transform.position + Vector3.down * (b.isOutpost ? 2.2f : 3.6f);
                if (font != null) tag.font = font;
                tag.fontSize = 12f;
                tag.transform.rotation = Quaternion.identity;
                tag.alignment = TextAlignmentOptions.Center;
                tag.textWrappingMode = TextWrappingModes.NoWrap;
                tag.GetComponent<MeshRenderer>().sortingOrder = 100;
            }
            if (GameManager.I == null || !GameManager.I.isGameStarted) { tag.text = ""; continue; } // 시작 전에는 건물 이름표도 감춘다
            bool details = b.isConstructed && (b.CompareTag("Player") || Spectator.Active);
            tag.text = BaseNames.Of(b);
            if (!b.isConstructed) tag.text += $" (건설 {Mathf.Clamp(Mathf.FloorToInt(b.currentProgress * 100f), 0, 99)}%)";
            if (details && b.Cracked) tag.text += Challenge.Sealed(b) ? " · 봉인" : " · 균열(봉인)";
            else if (details && Time.time - b.workerRepairAt < 0.5f) tag.text += " · 수리 중";
            int guards = b.CompareTag("Player") || Spectator.Active ? SpawnManager.CastleCount(b) : 0;
            if (guards > 0) tag.text += $" · 수비병 {guards}명";
            bool rich = b.isOutpost && ConstructionManager.IsCenter(b.transform.position);
            if (rich && !details) tag.text += "\n<size=75%>자원 2배</size>";
            // 아군 건물 아래에는 남은 자원과 일꾼 수를 붙인다. 적의 것은 정보가 새므로 관전할 때만 적는다.
            if (details)
                tag.text += $"\n<size=75%>{Stock("철", b.GetSurroundingResourceAmount(ResourceType.Iron))} · {Stock("기름", b.GetSurroundingResourceAmount(ResourceType.Oil))} · 일꾼 {b.assignedWorkers.Count}{Building(b)}{(rich ? " · 자원 2배" : "")}</size>";
            tag.color = b.CompareTag("Player") ? new Color32(120, 190, 255, 255) : TeamColors.ColorBlind ? new Color32(255, 170, 50, 255) : new Color32(255, 130, 120, 255);
            // 맞고 있는 아군 건물은 이름이 노랗게 깜빡인다.
            seenHp.TryGetValue(b, out var last);
            if (b.currentHP < last.hp - 0.5f) last.until = Time.unscaledTime + 2f;
            seenHp[b] = (b.currentHP, last.until);
            if (b.CompareTag("Player") && Time.unscaledTime < last.until && (int)(Time.unscaledTime * 4f) % 2 == 0)
                tag.color = new Color32(255, 225, 60, 255);
        }
    }

    private void RefreshQueue()
    {
        if (SpawnManager.I == null) return;
        var orders = SpawnManager.I.Orders("Player");
        for (int i = 0; i < queue.Count; i++)
        {
            var slot = queue[i];
            bool filled = i < orders.Count;
            var order = filled ? orders[i] : null;
            // 만들고 있는 칸은 금색 바탕이라 기다리는 칸과 바로 구별된다.
            slot.background.color = !filled ? new Color(1f, 1f, 1f, 0.35f) : i == 0 ? (Color)new Color32(255, 214, 92, 255) : Color.white;
            slot.icon.enabled = filled && order.data.icon != null;
            slot.cancel.SetActive(filled);
            if (slot.icon.enabled) slot.icon.sprite = order.data.icon;
            if (i == 0 && timeBack != null) timeBack.enabled = filled;
            slot.text.text = !filled ? "" : i == 0 ? $"<b>{Mathf.CeilToInt(order.remaining)}초</b>" : order.data.icon == null ? order.data.unitName : "";
            slot.fill.sizeDelta = new Vector2(filled && i == 0 ? QUEUE_HEAD * order.Progress : 0f, 6f);
        }

        if (population != null)
        {
            int used = SpawnManager.I.UsedPopulation("Player"), cap = SpawnManager.I.PopulationCap("Player");
            int workers = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.CompareTag("Player") && UnitKinds.IsWorker(u.unitType)) workers++;
            foreach (var b in BaseController.activeBases)
                if (b != null && b.CompareTag("Player"))
                    foreach (var u in b.garrisonedUnits)
                        if (u != null && UnitKinds.IsWorker(u.unitType)) workers++;
            population.text = $"인구 {used}/{cap} · 일꾼 {workers}";
            population.color = used >= cap ? new Color32(190, 30, 20, 255)
                             : used >= cap - 3 ? new Color32(196, 108, 0, 255) // 곧 가득 찬다
                             : new Color32(36, 34, 44, 255);
        }
    }

    // 화면의 모든 글자를 같은 글꼴, 세 가지 크기로 맞추고 칸을 넘치면 줄인다.
    private void StyleTexts()
    {
        // 글자를 화면 전체에서 찾으면 0.2초마다 목록이 새로 만들어진다. 캔버스는 1초마다 찾고, 그 안만 같은 목록으로 훑는다.
        if (Time.unscaledTime >= canvasesAt)
        {
            canvasesAt = Time.unscaledTime + 1f;
            canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        texts.Clear();
        foreach (var canvas in canvases)
        {
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) continue;
            canvas.GetComponentsInChildren(true, found);
            texts.AddRange(found);
        }
        foreach (var text in texts)
        {
            if (styled.Contains(text)) continue;
            styled.Add(text);
            var canvas = text.GetComponentInParent<Canvas>(true);
            if (canvas == null || canvas.rootCanvas.renderMode == RenderMode.WorldSpace) continue;
            string name = text.name;
            if (name.StartsWith("Ltk")) continue; // 코드로 만든 창은 크기를 직접 정했다
            // 떠오르는 숫자와 안내 문구는 저마다 크기를 정해 쓰므로 그대로 둔다.
            if (name.Contains("Floating") || (text.transform.parent != null && text.transform.parent.name.Contains("Floating"))) continue;
            if (name == "SquadText" || name == "NameTag" || name == "CostLabel" || name == "CountLabel" || name == "TimeLabel" || name == "QueueText" || name == "PopulationText") continue;

            if (font != null && text.font != font) text.font = font;
            var host = text.GetComponentInParent<Button>(true);
            bool inButton = host != null;
            // 왼쪽 단추(거점, 업그레이드)는 고정 크기다. 업그레이드 창 안의 같은 이름 단추는 뺀다.
            if (host != null && (host.name == "Btn_Outpost" || host.name == "Btn_Upgrade") && text.GetComponentInParent<UpgradeSlot>(true) == null)
            {
                SideText(text);
                continue;
            }
            float size = FONT_NORMAL;
            if (text.GetComponentInParent<UpgradeSlot>(true) != null) size = name == "Txt_Name" ? 26f : name == "Txt_Cost" ? 23f : 22f;
            else if (text.GetComponentInParent<WorkerSlotUI>(true) != null) size = inButton ? FONT_SMALL : FONT_NORMAL; // 숨긴 옛 단추의 글자
            else if (name.Contains("Title") || name == "Txt_Timer" || name == "Iron" || name == "Oil" ||
                     name == "Txt_Iron" || name == "Txt_Oil") size = FONT_LARGE;

            text.enableAutoSizing = true;
            text.fontSizeMin = 11f;
            text.fontSizeMax = size;
            if (text.text == null) text.text = ""; // 글을 한 번도 넣지 않은 글자칸은 text가 비어 있지 않고 null이다
            if (text.text.EndsWith("\n")) text.text = text.text.TrimEnd();
            if (inButton) text.margin = new Vector4(3f, 2f, 3f, 2f);

            // 설명문처럼 긴 글만 줄을 바꾸고, 한 줄짜리는 줄바꿈 없이 칸에 맞게 줄인다.
            // 어느 쪽이든 가장 작은 크기로도 안 들어가면 …으로 잘라 칸 밖으로 나가지 않게 한다.
            if (text.GetComponentInParent<ScrollRect>(true) != null) continue;
            bool longText = name.Contains("Description") || name.Contains("Introduce") || name.Contains("Stat") ||
                            name.Contains("Tooltip") || text.text.Contains("\n");
            if (!longText) text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    // 종족을 고르기 전에는 전투용 UI를 숨긴다. 오브젝트를 끄지 않아 기존 스크립트는 그대로 돈다.
    private void Track(RectTransform rect)
    {
        var group = rect.GetComponent<CanvasGroup>();
        if (group == null) group = rect.gameObject.AddComponent<CanvasGroup>();
        inGameOnly.Add(group);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Z) && !Spectator.Active && !GameSettings.MenuOpen && dashboard != null &&
            GameManager.I != null && GameManager.I.isGameStarted) ToggleWorkers();
        timer += Time.unscaledDeltaTime;
        if (timer < 0.2f) return;
        timer = 0f;
        RefreshDynamic();
    }

    private CanvasGroup resources;

    private void RefreshDynamic()
    {
        bool started = GameManager.I != null && GameManager.I.isGameStarted;
        // 관전·다시 보기에는 내 자원 창이 관전 정보판과 겹치므로 감춘다.
        if (resources != null) resources.alpha = Spectator.Active || Lab.Active || !started ? 0f : 1f; // 종족을 고르는 화면에는 남기지 않는다
        foreach (var group in inGameOnly)
        {
            if (group == null) continue;
            bool shown = started && !Spectator.Active && !Lab.Active && !GameHUD.Clean; // 관전 중이거나 U 키로 숨기면 조작 창을 치운다
            group.alpha = shown ? 1f : 0f;
            group.blocksRaycasts = shown;
            group.interactable = shown;
        }

        FitSquad();

        // 확장 기지가 늘면 일꾼 현황 줄이 창 밖으로 나가므로 창을 위로 키운다.
        if (dashboard != null && workerRows != null)
        {
            int rows = 0;
            for (int i = 0; i < workerRows.childCount; i++)
                if (workerRows.GetChild(i).gameObject.activeSelf) rows++;
            // 줄이 창 아래로 흘러 대기 줄을 덮었다. 줄 높이를 정해 주고 창을 그만큼 키운다. 거점이 많으면 줄을 낮춘다.
            float screen = ScreenFit.Safe.height / ScreenFit.HudScale; // 휴대폰에서 키운 배율까지 셈한 화면 높이
            float room = Mathf.Min(screen - SIDE_Y - DASHBOARD_TOP, screen * 0.45f) - DASHBOARD_EDGE; // 화면의 절반을 넘지 않는다
            float tall = Mathf.Clamp(room / Mathf.Max(1, rows), ROW_MIN, ROW_MAX);
            float wide = DASHBOARD_WIDTH - 10f; // 줄은 창의 좌우 폭을 다 쓴다
            for (int i = 0; i < workerRows.childCount; i++)
            {
                var line = (RectTransform)workerRows.GetChild(i);
                if (line.gameObject.activeSelf && (Mathf.Abs(line.sizeDelta.y - tall) > 0.5f || Mathf.Abs(line.sizeDelta.x - wide) > 0.5f))
                    line.sizeDelta = new Vector2(wide, tall);
            }
            workerRows.sizeDelta = new Vector2(0f, rows * tall);
            float height = DASHBOARD_EDGE + Mathf.Min(rows * tall, Mathf.Max(ROW_MIN, room));
            dashboard.sizeDelta = new Vector2(DASHBOARD_WIDTH, workersOpen ? height : DASHBOARD_FOLDED);
            var list = workerRows.GetComponent<CanvasGroup>();
            if (list == null) list = workerRows.gameObject.AddComponent<CanvasGroup>();
            list.alpha = workersOpen ? 1f : 0f;
            list.blocksRaycasts = list.interactable = workersOpen;
            if (foldLabel != null)
            {
                foldLabel.text = (workersOpen ? "▼ 접기" : "▲ 펼치기") + Hotkeys.Key("Z");
                // 접어 둔 동안 쉬는 일꾼이 생기면 단추가 붉어진다.
                var count = dashboard.Find("TitleUI/Txt_IdleWorker");
                var idle = count != null ? count.GetComponent<TMP_Text>() : null;
                if (idle != null)
                {
                    idle.enableAutoSizing = true;
                    idle.fontSizeMin = 16f;
                    idle.fontSizeMax = 26f;
                    idle.textWrappingMode = TextWrappingModes.NoWrap;
                    idle.rectTransform.sizeDelta = new Vector2(150f, 40f);
                }
                var face = foldLabel.transform.parent.GetComponent<Image>();
                if (face != null) face.color = !workersOpen && idle != null && idle.text != null && !idle.text.EndsWith(" 0") ? Ltk.Red : Ltk.Gold;
            }
        }

        StyleTexts();
        TagBases();

        // 관전·다시 보기·실험실은 내 본진이 없어 각자의 카메라를 쓴다.
        if (started && !lookedAtHome && scroller != null && !Spectator.Active && !Lab.Active)
        {
            var home = OwnHome();
            if (home != null) // 멀티의 참가자는 본진이 조금 늦게 생긴다
            {
                lookedAtHome = true;
                scroller.StartAt(home.position);
                if (LaneMap.Team && UIManager.I != null) UIManager.I.ShowToast($"내 왕성은 {LaneMap.Name(LaneMap.PlayerMain)}입니다");
            }
        }

        if (started)
        {
            RefreshQueue();
            RefreshSlots();
            RefreshCommands();
        }
    }

    private static Transform OwnHome()
    {
        if (LaneMap.Team) return LaneMap.CastleOf("Player", LaneMap.PlayerMain);
        var home = Practice.Home("Player");
        return home != null ? home.transform : null;
    }

    // 지금 내려진 명령은 빨간 글씨로 알려 준다.
    private void RefreshCommands()
    {
        if (TacticalCommandManager.I == null) return;
        Command("Btn_Hold", LaneHold.IsHeld(TacticalCommandManager.I.currentLane), Cmd("전군 버티기", Hotkeys.Act.Hold), Cmd("버티는 중", Hotkeys.Act.Hold));
        // 설정에서 단축키를 바꾸면 단추의 글자도 바로 따라간다.
        Label("Btn_Retreat", Cmd("전군 후퇴", Hotkeys.Act.Retreat));
        Label("Btn_Advance", Cmd("전군 전진", Hotkeys.Act.Advance));
        RefreshLanes();
        RefreshTower();
        RefreshTodo();
        RefreshResearch();
        // 관전 중에는 왼쪽 정보판을 가리지 않게 유닛 정보창을 그 오른쪽에 둔다.
        if (ui.TryGetValue("UnitInfoPanel", out var info) && info != null)
            info.anchoredPosition = new Vector2(Spectator.Active ? 350f : 200f, info.anchoredPosition.y);
    }

    private void Command(string button, bool active, string normal, string running)
    {
        if (!ui.TryGetValue(button, out var rect) || rect == null)
        {
            var found = ui.TryGetValue("TacticalUI", out var panel) ? panel.Find(button) : null;
            if (found == null) return;
            rect = ui[button] = (RectTransform)found;
        }
        var label = rect.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null) return;
        label.text = active ? running : normal;
        label.color = active ? new Color32(190, 30, 20, 255) : new Color32(36, 34, 44, 255);
    }

    private void RefreshSlots()
    {
        if (SpawnManager.I == null || ResourceManager.I == null) return;
        foreach (var slot in slots)
        {
            if (slot.label == null) continue;
            UnitData data = slot.unit != null ? SpawnManager.I.GetUnitData(slot.unit.unitIndex)
                                              : SpawnManager.I.GetBaseDefenseData("Player");
            if (data == null) continue;

            // 방어 유닛은 살 때마다 비싸지므로 지금 가격을 보여 준다.
            int iron = data.ironCost, oil = data.oilCost;
            if (slot.unit == null && SpawnManager.I.playerDefIronCost > 0)
            {
                iron = SpawnManager.I.playerDefIronCost;
                oil = SpawnManager.I.playerDefOilCost;
            }

            slot.label.text = oil > 0 ? $"{data.unitName}\n철{iron} <color=#8a3ab9>기름{oil}</color>" : $"{data.unitName}\n철{iron}";
            int alive = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.unitType == data.type && u.CompareTag("Player")) alive++;
            int waiting = SpawnManager.I.QueuedCount("Player", data.type);
            slot.count.text = waiting > 0 ? $"×{alive}<color=#1d7a2f>+{waiting}</color>" : alive > 0 ? $"×{alive}" : "";
            float seconds = GameRules.BuildSeconds(data.type);
            // 자원이 있어도 못 누르는 까닭(인구, 예약 칸)을 카드에 바로 보여 준다.
            string blocked = slot.unit == null ? null
                : SpawnManager.I.Orders("Player").Count >= GameRules.QUEUE_LIMIT ? "예약 가득"
                : SpawnManager.I.IsPopulationFull("Player", data.type) ? "인구 초과" : null;
            string key = slot.unit != null && ProductionKeys.Held ? ProductionKeys.Name(slot.unit.unitIndex) : null;
            if (key != null) slot.label.text = $"<color=#1553c0>[{key}]</color> {slot.label.text}";
            if (blocked != null) slot.label.text = $"{(key != null ? $"<color=#1553c0>[{key}]</color> " : "")}{data.unitName}\n<color=#c0271a>{blocked}</color>";
            slot.time.text = seconds > 0f ? $"{seconds}초" : "";

            float ratio = iron > 0 ? Mathf.Clamp01((float)ResourceManager.I.currentIron / iron) : 1f;
            if (oil > 0) ratio = Mathf.Min(ratio, Mathf.Clamp01((float)ResourceManager.I.currentOil / oil));
            slot.saving.anchorMax = new Vector2(ratio, 0f);
            slot.saving.sizeDelta = new Vector2(0f, ratio < 1f ? 5f : 0f); // 살 수 있으면 막대를 숨긴다

            if (slot.icon != null)
                slot.icon.color = blocked == null && ResourceManager.I.CheckCost(iron, oil) ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.8f);
        }
    }
}
