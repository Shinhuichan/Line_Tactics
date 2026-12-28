using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class WorkerSlotUI : MonoBehaviour
{
    [Header("UI 연결")]
    public TextMeshProUGUI baseNameText;
    public TextMeshProUGUI workerCountText; 
    public Button minusBtn;
    public Button plusBtn;
    public Button ironBtn;
    public Button oilBtn;
    public Button idleBtn;
    public Button repairBtn; // 🛠️ [신규] 수리 버튼 추가 (Inspector에서 연결 필요)

    [Header("색상 설정")]
    public Color activeColor = Color.green; // 프리팹 값이 우선한다
    public Color inactiveColor = Color.white;
    public Color disabledColor = Color.gray;

    private BaseController targetBase;
    public BaseController Target => targetBase;

    // 새 줄은 글꼴과 단추 그림이 입혀지기까지(0.25초마다 한 번) 감춰 두었다가 보인다.
    private const float STYLE_WAIT = 0.3f;
    private CanvasGroup cover;
    private float showAt;

    public void HideUntilStyled()
    {
        cover = GetComponent<CanvasGroup>();
        if (cover == null) cover = gameObject.AddComponent<CanvasGroup>();
        cover.alpha = 0f;
        showAt = Time.unscaledTime + STYLE_WAIT;
    }

    // 단추 자리에는 일꾼을 끌어다 놓는 큰 칸 [철] [기름] [수리]를 둔다. 인원 수도 칸에 적는다.
    private class Box { public RectTransform rect; public Image back; public Outline line; public TextMeshProUGUI text; public bool over;
        public Image icon, boards; }
    private static Sprite boards; // 다 캔 자원의 칸을 막는 나무판자
    private readonly bool[] closed = new bool[2];
    private float nextLook;
    private const float NAME_HEIGHT = 30f;   // 칸 위의 거점 이름 자리
    private const float PAD = 6f, GAP = 6f;
    private readonly Box[] boxes = new Box[3];
    private static readonly string[] BoxNames = { "철", "기름", "수리" };

    public void Hover(int job, bool on) { if (boxes[job - 1] != null) boxes[job - 1].over = on; }

    private void LateUpdate()
    {
        if (targetBase == null || minusBtn == null || idleBtn == null) return;
        if (boxes[0] == null) Build();
        if (workerCountText != null) workerCountText.enabled = false;
        // 이름 아래를 칸들이 똑같이 나눠 쓴다. 칸마다 일꾼 그림 하나와 인원 수.
        var parent = (RectTransform)transform;
        Rect area = parent.rect;
        int shown = targetBase.buildingRace == UnitRace.Humanic ? 3 : 2; // 수리는 휴머닉 전용
        float width = (area.width - PAD * 2f - GAP * (shown - 1)) / shown;
        float height = area.height - NAME_HEIGHT - PAD - 4f;
        bool holding = SquadPanel.HoldingWorker;
        bool compact = area.height < 112f; // 거점이 많아 줄이 낮으면 그림 없이 글만 크게 적는다
        if (Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + 0.5f;
            closed[0] = targetBase.Exhausted(ResourceType.Iron);
            closed[1] = targetBase.Exhausted(ResourceType.Oil);
        }
        for (int i = 0; i < 3; i++)
        {
            var box = boxes[i];
            box.rect.gameObject.SetActive(i < shown);
            box.rect.localPosition = new Vector3(area.xMin + PAD + width * 0.5f + i * (width + GAP), area.yMin + PAD + height * 0.5f, 0f);
            box.rect.sizeDelta = new Vector2(width, height);
            box.back.color = holding ? (box.over ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.93f, 0.62f)) : new Color(1f, 1f, 1f, 0.92f);
            box.line.effectColor = holding ? new Color(0.85f, 0.5f, 0.05f) : new Color(0.35f, 0.32f, 0.4f, 0.9f);
            box.line.effectDistance = holding ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            int count = Count(i + 1);
            box.text.text = $"{BoxNames[i]} {count}";
            ShowIcon(box, count, width, height);
            box.icon.enabled = !compact;
            box.text.rectTransform.anchorMax = new Vector2(1f, compact ? 1f : 0.36f);
            Board(box, i < 2 && closed[i]);
        }
    }

    private static void Board(Box box, bool on)
    {
        if (box.boards == null)
        {
            if (!on) return;
            if (boards == null)
            {
                var art = Resources.Load<Texture2D>("LTArt/UI/slot_boards");
                if (art == null) return;
                boards = Sprite.Create(art, new Rect(0f, 0f, art.width, art.height), new Vector2(0.5f, 0.5f));
            }
            var cover = box.boards = new GameObject("SlotBoards", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = (RectTransform)cover.transform;
            rect.SetParent(box.rect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            cover.sprite = boards;
            cover.raycastTarget = false; // 누르거나 놓는 것은 칸이 받아 "다 캤습니다"를 알린다
        }
        box.boards.gameObject.SetActive(on);
        if (on) box.boards.transform.SetAsLastSibling();
    }

    // 칸마다 큰 일꾼 그림 하나. 아무도 없으면 흐리게 둔다.
    private void ShowIcon(Box box, int count, float width, float height)
    {
        if (box.icon == null) box.icon = Icon(box.rect);
        var type = targetBase.buildingRace == UnitRace.Demonic ? UnitType.Slave : targetBase.buildingRace == UnitRace.Angelic ? UnitType.AngelServant : UnitType.Worker;
        var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(type) : null;
        box.icon.sprite = data != null ? data.icon : null;
        box.icon.color = new Color(1f, 1f, 1f, count > 0 ? 1f : 0.35f);
        float size = Mathf.Min(height * 0.64f, width - 6f);
        var rect = (RectTransform)box.icon.transform;
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(0f, -2f);
    }

    private static Image Icon(RectTransform box)
    {
        var icon = new GameObject("WorkerIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rect = (RectTransform)icon.transform;
        rect.SetParent(box, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        icon.preserveAspect = true;
        icon.raycastTarget = false; // 끌기는 칸이 받는다
        return icon;
    }

    private int Count(int job)
    {
        int n = 0;
        foreach (var w in targetBase.assignedWorkers)
            if (w != null && !w.IsMate && w.Doing == job) n++;
        return n;
    }

    private void Build()
    {
        var row = (RectTransform)transform;
        // 이름은 위쪽에 붙여 둔다. 가로 배치를 켜 두면 이름이 칸과 겹친다.
        var layout = GetComponent<HorizontalLayoutGroup>();
        if (layout != null) layout.enabled = false;
        if (baseNameText != null)
        {
            var caption = baseNameText.rectTransform;
            caption.anchorMin = new Vector2(0f, 1f);
            caption.anchorMax = Vector2.one;
            caption.pivot = new Vector2(0.5f, 1f);
            caption.anchoredPosition = new Vector2(0f, -1f);
            caption.sizeDelta = new Vector2(-2f * PAD, NAME_HEIGHT - 2f);
        }
        foreach (var button in new[] { minusBtn, plusBtn, ironBtn, oilBtn, idleBtn, repairBtn })
        {
            if (button == null) continue;
            var group = button.GetComponent<CanvasGroup>();
            if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
        }
        for (int i = 0; i < 3; i++)
        {
            var box = boxes[i] = new Box();
            box.rect = (RectTransform)new GameObject("WorkerSlot", typeof(RectTransform), typeof(Image), typeof(Outline)).transform;
            box.rect.SetParent(row, false);
            box.rect.anchorMin = box.rect.anchorMax = box.rect.pivot = new Vector2(0.5f, 0.5f);
            box.rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            box.back = box.rect.GetComponent<Image>();
            box.line = box.rect.GetComponent<Outline>();
            var drag = box.rect.gameObject.AddComponent<WorkerSlotDrag>();
            drag.row = this;
            drag.job = i + 1;

            var label = (RectTransform)new GameObject("LtkWorkerText", typeof(RectTransform)).transform;
            label.SetParent(box.rect, false);
            label.anchorMin = Vector2.zero;
            label.anchorMax = new Vector2(1f, 0.36f);
            label.sizeDelta = Vector2.zero;
            box.text = label.gameObject.AddComponent<TextMeshProUGUI>();
            if (Ltk.Font != null) box.text.font = Ltk.Font;
            box.text.color = new Color32(36, 34, 44, 255);
            box.text.alignment = TextAlignmentOptions.Center;
            box.text.enableAutoSizing = true;
            box.text.fontSizeMin = 16f;
            box.text.fontSizeMax = 32f;
            box.text.textWrappingMode = TextWrappingModes.NoWrap;
            box.text.raycastTarget = false;
        }
    }

    private void Update()
    {
        if (cover == null || Time.unscaledTime < showAt) return;
        cover.alpha = 1f;
        cover = null;
    }

    public void Setup(BaseController baseCtrl)
    {
        targetBase = baseCtrl;
        // 대기 칸의 일꾼을 이 줄에 끌어 놓으면 이 거점에 배정한다.
        var drop = GetComponent<WorkerDrop>();
        if (drop == null) drop = gameObject.AddComponent<WorkerDrop>();
        drop.row = this;
        // "Ltk" 로 시작하면 화면 공통 글자 맞춤이 크기를 건드리지 않는다.
        baseNameText.name = "LtkBaseName";
        if (Ltk.Font != null) baseNameText.font = Ltk.Font;
        baseNameText.color = new Color32(36, 34, 44, 255);
        baseNameText.alignment = TextAlignmentOptions.Center;
        baseNameText.textWrappingMode = TextWrappingModes.NoWrap;
        baseNameText.overflowMode = TextOverflowModes.Ellipsis;
        baseNameText.enableAutoSizing = true;
        baseNameText.fontSizeMin = 16f;
        baseNameText.fontSizeMax = 26f;
        baseNameText.text = BaseNames.Of(baseCtrl);
        // 이름을 누르면 그 거점을 비춘다.
        baseNameText.raycastTarget = true;
        var jump = baseNameText.GetComponent<Button>();
        if (jump == null) jump = baseNameText.gameObject.AddComponent<Button>();
        jump.onClick.RemoveAllListeners();
        jump.onClick.AddListener(() =>
        {
            var view = FindFirstObjectByType<VerticalScrollCamera>();
            if (view != null && targetBase != null) view.JumpTo(targetBase.transform.position.y);
        });
        
        // 🛠️ [디버그] 버튼 연결 시 로그 출력
        // Debug.Log($"[UI] 슬롯 생성됨: {baseCtrl.name}");

        // 버튼 리스너 연결 (람다식으로 연결하여 안전하게 처리)
        SetupButton(ironBtn, () => WorkerDashboardManager.I.OnTaskChange(targetBase, BaseTask.Iron), "Iron");
        SetupButton(oilBtn, () => WorkerDashboardManager.I.OnTaskChange(targetBase, BaseTask.Oil), "Oil");
        SetupButton(idleBtn, () => WorkerDashboardManager.I.OnTaskChange(targetBase, BaseTask.Idle), "Idle");
        // 🛠️ [신규] 수리 버튼 연결
        if (repairBtn != null)
        {
            SetupButton(repairBtn, () => WorkerDashboardManager.I.OnRepairClick(targetBase), "Repair");
        }
    }

    void SetupButton(Button btn, UnityEngine.Events.UnityAction action, string btnName)
    {
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => 
        {
            Debug.Log($"🖱️ [클릭] {targetBase.name}의 {btnName} 버튼 눌림!"); // 👈 클릭되면 이 로그가 떠야 함
            action.Invoke();
        });
    }

    public void Refresh()
    {
        if (targetBase == null) return;

        string ally = TeamMate.Owns(targetBase) ? "아군 " : ""; // 여기에 보낸 내 일꾼이 캔 자원은 아군의 것이 된다
        baseNameText.text = ally + BaseNames.Of(targetBase);

    }
}
