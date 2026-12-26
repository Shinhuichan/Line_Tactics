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
        public readonly System.Collections.Generic.List<Image> icons = new System.Collections.Generic.List<Image>(); public Image boards; }
    private static Sprite boards; // 다 캔 자원의 칸을 막는 나무판자
    private readonly bool[] closed = new bool[2];
    private float nextLook;
    private const int ICONS = 12;            // 칸에 그리는 일꾼 그림의 최대 수 (숫자는 그대로 적는다)
    private const float ROW_HEIGHT = 84f;    // 칸에 이름과 그림 두 줄이 들어가는 줄 높이
    private const float NAME_WIDTH = 150f;   // 왼쪽의 거점 이름 자리
    private readonly Box[] boxes = new Box[3];
    private static readonly string[] BoxNames = { "철", "기름", "수리" };

    public void Hover(int job, bool on) { if (boxes[job - 1] != null) boxes[job - 1].over = on; }

    private void LateUpdate()
    {
        if (targetBase == null || minusBtn == null || idleBtn == null) return;
        if (boxes[0] == null) Build();
        if (workerCountText != null) workerCountText.enabled = false;
        // 칸은 거점 이름의 오른쪽부터 줄 끝까지를 나눠 쓴다. 줄이 넓어지면 칸도 따라 넓어진다.
        var parent = (RectTransform)transform;
        Rect area = parent.rect;
        float left = area.xMin + NAME_WIDTH, right = area.xMax - 8f;
        int shown = targetBase.buildingRace == UnitRace.Humanic ? 3 : 2; // 수리는 휴머닉 전용
        float gap = 8f, width = (right - left - gap * (shown - 1)) / shown;
        bool holding = SquadPanel.HoldingWorker;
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
            box.rect.localPosition = new Vector3(left + width * 0.5f + i * (width + gap), area.center.y, 0f);
            float height = area.height - 10f;
            box.rect.sizeDelta = new Vector2(width, height);
            box.back.color = holding ? (box.over ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.93f, 0.62f)) : new Color(1f, 1f, 1f, 0.92f);
            box.line.effectColor = holding ? new Color(0.85f, 0.5f, 0.05f) : new Color(0.35f, 0.32f, 0.4f, 0.9f);
            box.line.effectDistance = holding ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            box.text.text = $"{BoxNames[i]} {Count(i + 1)}";
            ShowIcons(box, i + 1, width, height);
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

    // 칸의 일꾼을 한 명씩 그림으로. 왼쪽부터 나란히 놓고, 넘치면 겹쳐서 칸 안에 담는다.
    private void ShowIcons(Box box, int job, float width, float height)
    {
        int n = 0;
        foreach (var w in targetBase.assignedWorkers)
        {
            if (n >= ICONS) break;
            if (w == null || w.owner == null || w.IsMate || w.Doing != job) continue;
            if (n >= box.icons.Count) box.icons.Add(Icon(box.rect));
            var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(w.owner.unitType) : null;
            box.icons[n].sprite = data != null ? data.icon : null;
            n++;
        }
        float size = Mathf.Min(height * 0.56f, width - 8f);
        float step = n > 1 ? Mathf.Min(size, (width - 8f - size) / (n - 1)) : 0f;
        for (int i = 0; i < box.icons.Count; i++)
        {
            var icon = box.icons[i];
            icon.gameObject.SetActive(i < n);
            var rect = (RectTransform)icon.transform;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(4f + i * step, 2f);
        }
    }

    private static Image Icon(RectTransform box)
    {
        var icon = new GameObject("WorkerIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rect = (RectTransform)icon.transform;
        rect.SetParent(box, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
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
        if (row.rect.height < ROW_HEIGHT) row.sizeDelta = new Vector2(row.sizeDelta.x, row.sizeDelta.y + ROW_HEIGHT - row.rect.height);
        // 이름은 왼쪽에 붙여 둔다. 가로 배치를 켜 두면 줄이 넓어질 때 이름이 밀려 칸과 겹친다.
        var layout = GetComponent<HorizontalLayoutGroup>();
        if (layout != null) layout.enabled = false;
        if (baseNameText != null)
        {
            var caption = baseNameText.rectTransform;
            caption.anchorMin = Vector2.zero;
            caption.anchorMax = new Vector2(0f, 1f);
            caption.pivot = new Vector2(0f, 0.5f);
            caption.anchoredPosition = new Vector2(10f, 0f);
            caption.sizeDelta = new Vector2(NAME_WIDTH - 16f, 0f);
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

            var label = (RectTransform)new GameObject("WorkerSlotText", typeof(RectTransform)).transform;
            label.SetParent(box.rect, false);
            label.anchorMin = new Vector2(0f, 0.56f);
            label.anchorMax = Vector2.one;
            label.sizeDelta = Vector2.zero;
            box.text = label.gameObject.AddComponent<TextMeshProUGUI>();
            if (Ltk.Font != null) box.text.font = Ltk.Font;
            box.text.color = new Color32(36, 34, 44, 255);
            box.text.alignment = TextAlignmentOptions.Center;
            box.text.enableAutoSizing = true;
            box.text.fontSizeMin = 11f;
            box.text.fontSizeMax = 24f;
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

        if (ScreenFit.Phone) { baseNameText.enableAutoSizing = true; baseNameText.fontSizeMin = 14f; baseNameText.fontSizeMax = 26f; }
        string ally = TeamMate.Owns(targetBase) ? "아군 " : ""; // 여기에 보낸 내 일꾼이 캔 자원은 아군의 것이 된다
        baseNameText.text = $"{ally}{BaseNames.Of(targetBase)}\n<size={(ScreenFit.Phone ? 95 : 80)}%><color=#8A6A50>칸에 일꾼을 끌기</color></size>";

    }
}
