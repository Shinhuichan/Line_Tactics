using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 우측 하단 분대 창. 위의 "대기" 줄에서 아이콘을 분대 칸으로 끌어 놓으면 그 종류가 전부 들어간다.
// 아이콘을 눌러 고른 뒤 분대 칸을 눌러도 된다. 분대 안의 아이콘을 누르면 한 명씩 빠진다.
// 분대 칸을 누르면 그곳을 비추고, 오른쪽 클릭하면 분대를 푼다.
public class SquadPanel : MonoBehaviour
{
    public const float MIN_WIDTH = 746f, MAX_WIDTH = 1100f, HEIGHT = 214f;
    // 하단 바의 전술 창 오른쪽에 남는 폭을 다 쓴다. 일꾼 관리 창도 같은 폭이다.
    public static float Width { get; private set; } = MIN_WIDTH;
    private const float GAP = 6f, MODE = 112f;
    private float card => (Width - GAP * (ArmySquads.COUNT - 1)) / ArmySquads.COUNT;
    private const int CHIPS = 8, RESERVE = 12;
    // 대기 줄: 누가 기다리는지 알아볼 수 있게 크게 둔다. 종류가 많으면 칸을 줄여 모두 보인다.
    private const float STRIP = 72f, RESERVE_STEP = 69f, RESERVE_LEFT = 78f;
    private static readonly Color Ink = new Color32(36, 34, 44, 255);
    private static readonly Color Alert = new Color32(190, 30, 20, 255);

    private class Chip
    {
        public GameObject root;
        public Image icon, back;
        public TextMeshProUGUI count;
        public UnitType type;
    }

    private class Card
    {
        public TextMeshProUGUI title, status, lane;
        public GameObject tower;
        public Image back;
        public RectTransform health; // 분대의 남은 체력
        public RectTransform root, turn, watch;
        public readonly RectTransform[] orders = new RectTransform[3];
        public int size;
        public readonly Chip[] chips = new Chip[CHIPS];
    }

    private readonly Card[] cards = new Card[ArmySquads.COUNT];
    private readonly Chip[] reserve = new Chip[RESERVE];
    private readonly SortedDictionary<UnitType, int> counts = new SortedDictionary<UnitType, int>();
    private TMP_FontAsset font;
    private TextMeshProUGUI reserveTitle, stance;
    private RectTransform strip, mode;
    private UnitType? picked;   // 눌러서 고른 대기 병력
    private static SquadPanel current;
    private bool pickedAll;     // 고른 일꾼을 전부 옮기는가
    private BaseController from; // 거점 칸에서 끌어낸 일꾼이면 그 거점
    private int fromJob;
    private int fromSquad = NONE; // 끌고 있는 유닛이 나온 곳: -1 대기 병력, 0부터 분대
    private const int NONE = -2;

    public static bool HoldingWorker => current != null && current.picked.HasValue && UnitKinds.IsWorker(current.picked.Value);
    // 분대의 이동 목적지를 고르는 클릭은 버티기로 받지 않는다.
    private Image ghost;
    private float timer;

    // 끌어 놓기와 누르기를 받는다.
    private class Source : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public SquadPanel panel;
        public Chip chip;
        public int squad = -1; // 조각이 있는 곳: -1 대기 병력
        public void OnBeginDrag(PointerEventData e) => panel.BeginDrag(chip, squad);
        public void OnDrag(PointerEventData e) => panel.Drag(e.position);
        public void OnEndDrag(PointerEventData e) => panel.DropOnMap(e);
    }

    private class Target : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        public SquadPanel panel;
        public int index;
        public void OnDrop(PointerEventData e) => panel.Put(index);
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right || TouchInput.LongPressed) panel.Disband(index); // 길게 누르기도 해산
            else if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TouchInput.Active && e.clickCount >= 2) panel.PutAll(index); // 두 번 누르면 전부
            else if (panel.picked.HasValue) panel.Put(index);
            else panel.Watch(index);
        }
    }

    // 남는 폭. canvas는 화면 전체의 폭이라 휴대폰의 가장자리(안전 영역 밖)를 뺀다.
    public static void Measure(float canvas)
    {
        float safe = Screen.width > 0 ? canvas * ScreenFit.Safe.width / Screen.width : canvas;
        Width = Mathf.Clamp(Mathf.Floor(safe - UILayout.TACTICAL_END - 20f), MIN_WIDTH, MAX_WIDTH);
    }

    public void Build(TMP_FontAsset useFont)
    {
        font = useFont;

        // 대기 병력 줄은 분대 창 바로 위에 놓는다.
        strip = Box("Reserve", transform, 0f, HEIGHT + 9f, Width, STRIP, true);
        reserveTitle = Text(strip, 2f, 0f, RESERVE_LEFT - 4f, STRIP, 23f);
        strip.gameObject.AddComponent<ReserveDrop>().panel = this; // 거점의 일꾼을 여기에 놓으면 대기로 돌아온다
        for (int i = 0; i < RESERVE; i++)
        {
            reserve[i] = MakeChip(strip, RESERVE_LEFT + i * RESERVE_STEP, 3f, RESERVE_STEP - 3f);
            var source = reserve[i].root.AddComponent<Source>();
            source.panel = this;
            source.chip = reserve[i];
            var chip = reserve[i];
            reserve[i].root.GetComponent<Button>().onClick.AddListener(() => Pick(chip.type));
        }

        // 대기 줄 오른쪽: 교전 방식(자동 → 집중 → 분산)
        mode = Box("SquadCommand", strip, 0f, 3f, MODE, STRIP - 6f, true);
        mode.gameObject.AddComponent<Button>().onClick.AddListener(() => { NextStance(); Refresh(); });
        stance = Text(mode, 3f, 2f, MODE - 6f, STRIP - 10f, 24f);

        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            int index = i;
            var view = cards[i] = new Card();
            var root = view.root = Box("Squad" + i, transform, 0f, 0f, 182f, HEIGHT, true);
            var target = root.gameObject.AddComponent<Target>();
            target.panel = this;
            target.index = i;

            view.back = root.GetComponent<Image>();
            var bar = Box("SquadHealthFill", root, 8f, HEIGHT - 39f, 0f, 6f, true);
            bar.GetComponent<Image>().color = new Color32(70, 170, 80, 255);
            view.health = bar;

            view.title = Text(root, 6f, HEIGHT - 32f, 100f, 30f, 24f);
            view.title.alignment = TextAlignmentOptions.Left;
            var turn = view.turn = Box("SquadCommand", root, 0f, HEIGHT - 32f, 66f, 30f, true);
            turn.gameObject.AddComponent<Button>().onClick.AddListener(() => { ArmySquads.SwitchLane(index); Refresh(); });
            Finger(turn, 6f, 8f);
            view.lane = Text(turn, 1f, 0f, 64f, 30f, 21f);
            for (int c = 0; c < CHIPS; c++)
            {
                var chip = view.chips[c] = MakeChip(root, 0f, 0f, 41f);
                var held = chip.root.AddComponent<Source>();
                held.panel = this;
                held.chip = chip;
                held.squad = index;
                chip.root.GetComponent<Button>().onClick.AddListener(() =>
                {
                    if (picked.HasValue) Put(index); // 고른 것이 있으면 넣는 것이 먼저다
                    else ArmySquads.RemoveOne(index, chip.type);
                });
            }
            view.status = Text(root, 4f, 46f, 170f, 28f, 21f);
            // 감시탑 단추는 연결 길이 열렸을 때만 상태 줄 오른쪽에 나온다.
            var watch = view.watch = Box("SquadCommand", root, 0f, 45f, 68f, 30f, true);
            watch.gameObject.AddComponent<Button>().onClick.AddListener(() => { ArmySquads.SetOrder(index, ArmySquads.Order.Watch); Refresh(); });
            Text(watch, 1f, 0f, 66f, 30f, 20f).text = "감시탑";
            view.tower = watch.gameObject;
            view.orders[0] = Command(root, "전진", () => ArmySquads.SetOrder(index, ArmySquads.Order.Advance));
            view.orders[1] = Command(root, "후퇴", () => ArmySquads.SetOrder(index, ArmySquads.Order.Retreat));
            view.orders[2] = Command(root, "버티기", () => ArmySquads.SetOrder(index, ArmySquads.Order.Hold));
        }
        Arrange();
        Refresh();
    }

    // 폭이 정해지면 카드, 조각, 단추를 그 폭에 맞춰 다시 놓는다.
    public void Arrange()
    {
        ((RectTransform)transform).sizeDelta = new Vector2(Width, HEIGHT);
        strip.sizeDelta = new Vector2(Width, STRIP);
        mode.anchoredPosition = new Vector2(Width - MODE - 4f, 3f);
        float w = card;
        float chip = Mathf.Floor(Mathf.Min(48f, (w - 12f - 6f) / 4f));
        float inset = (w - chip * 4f - 6f) * 0.5f;
        float order = (w - 8f - 6f) / 3f;
        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            var view = cards[i];
            Set(view.root, i * (w + GAP), 0f, w, HEIGHT);
            Set((RectTransform)view.title.transform, 7f, HEIGHT - 32f, w - 80f, 30f);
            view.turn.anchoredPosition = new Vector2(w - 70f, HEIGHT - 32f);
            for (int c = 0; c < CHIPS; c++)
                Resize(view.chips[c], inset + (c % 4) * (chip + 2f), 76f + (1 - c / 4) * (chip + 2f), chip);
            view.watch.anchoredPosition = new Vector2(w - 72f, 45f);
            for (int k = 0; k < 3; k++)
            {
                var button = view.orders[k];
                float high = button.sizeDelta.y;
                Set(button, 4f + k * (order + 3f), 4f, order, high);
                Set((RectTransform)button.GetChild(0), 0f, 0f, order, high);
            }
        }
        Refresh();
    }

    private static void Set(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Resize(Chip chip, float x, float y, float size)
    {
        Set((RectTransform)chip.root.transform, x, y, size, size);
        ((RectTransform)chip.icon.transform).sizeDelta = new Vector2(size - 4f, size - 4f);
        ((RectTransform)chip.count.transform).sizeDelta = new Vector2(size - 2f, 22f);
        chip.count.fontSizeMax = 20f;
    }

    public static void NextStance()
    {
        var next = (Stance)(((int)UnitController.PlayerStance + 1) % 3);
        Versus.Relay(NetCommand.Kind.Stance, (int)next); // 상대 PC에서는 호스트에 알리고, 단추 글자는 바로 바꾼다
        UnitController.PlayerStance = next;
    }

    public void CancelPick()
    {
        picked = null;
    }

    // 일꾼은 한 번 누르면 한 명, 한 번 더 누르면 전부, 또 누르면 고르기를 푼다.
    private void Pick(UnitType type)
    {
        fromSquad = NONE;
        if (picked != type) { picked = type; pickedAll = false; }
        else if (UnitKinds.IsWorker(type) && !pickedAll) pickedAll = true;
        else picked = null;
        Refresh();
    }

    private bool All => pickedAll || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

    // 고른 일꾼을 거점에 배정한다(일꾼 창의 거점 줄, 전장의 거점).
    public static bool PostPicked(BaseController home, int job = 0)
    {
        var panel = current;
        if (panel == null || !panel.picked.HasValue || !UnitKinds.IsWorker(panel.picked.Value)) return false;
        if (panel.from == home && (job == 0 || job == panel.fromJob)) { panel.EndDrag(); return true; }
        // 고칠 것이 없는 수리 칸에 놓으면 하던 일을 그대로 한다.
        if (job == 3 && (home.buildingRace != UnitRace.Humanic || !RepairCare.Needs(home, "Player")))
        {
            Versus.Toast("Player", "고칠 것이 없습니다");
            panel.EndDrag();
            return true;
        }
        panel.TakeOut();
        WorkerPost.Assign(home, panel.picked.Value, panel.All, "Player", job);
        panel.EndDrag();
        panel.Refresh();
        if (WorkerDashboardManager.I != null) WorkerDashboardManager.I.CheckAndRefreshDashboard();
        return true;
    }

    // 거점 칸에서 끌어낸 일꾼은 먼저 그 거점에서 뺀다.
    private void TakeOut()
    {
        if (from != null) WorkerPost.Take(from, fromJob);
        from = null;
        if (fromSquad >= 0 && picked.HasValue) ArmySquads.Move(fromSquad, -1, picked.Value, All);
        fromSquad = NONE;
    }

    public static void DragOut(BaseController home, int job)
    {
        var panel = current;
        if (panel == null || home == null || home.assignedWorkers.Count == 0) return;
        var worker = home.assignedWorkers.Find(w => w != null && w.owner != null && w.Doing == job);
        if (worker == null) return;
        var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(worker.owner.unitType) : null;
        panel.from = home;
        panel.fromSquad = NONE;
        panel.fromJob = job;
        panel.picked = worker.owner.unitType;
        panel.pickedAll = false;
        panel.Ghost(data != null ? data.icon : null);
    }

    public static void DragTo(Vector2 position) { if (current != null) current.Drag(position); }
    public static void DragDone(PointerEventData e) { if (current != null) current.DropOnMap(e); }
    public void BackToReserve()
    {
        if (from == null && fromSquad < 0) return;
        TakeOut();
        EndDrag();
        Refresh();
        if (WorkerDashboardManager.I != null) WorkerDashboardManager.I.CheckAndRefreshDashboard();
    }

    // 화면의 그 자리에 있는 내 거점
    private static BaseController BaseAt(Vector2 screen)
    {
        if (Camera.main == null) return null;
        Vector2 at = Camera.main.ScreenToWorldPoint(screen);
        BaseController best = null;
        float near = 16f;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            float d = ((Vector2)b.transform.position - at).sqrMagnitude;
            if (d < near) { near = d; best = b; }
        }
        return best;
    }

    // 창 밖, 전장의 거점 위에 놓았을 때
    private void DropOnMap(PointerEventData e)
    {
        if (ghost != null && e.pointerCurrentRaycast.gameObject == null)
        {
            var home = BaseAt(e.position);
            if (home != null && PostPicked(home)) return;
        }
        EndDrag();
    }

    private void Put(int index)
    {
        if (!picked.HasValue) return;
        // 끌어 놓으면 한 명(Shift면 전부), 눌러 고른 뒤 누르면 병사는 전부.
        if (fromSquad >= 0) ArmySquads.Move(fromSquad, index, picked.Value, All);
        else if (UnitKinds.IsWorker(picked.Value)) { TakeOut(); WorkerPost.Enlist(index, picked.Value, All); }
        else if (fromSquad == -1) ArmySquads.Move(-1, index, picked.Value, All);
        else ArmySquads.Assign(index, picked.Value);
        // 놓는 순간 끌던 조각이 사라지면 끝 신호(OnEndDrag)가 오지 않으므로 여기서 잔상을 지운다.
        EndDrag();
        Refresh();
    }

    // Shift+클릭: 대기 병력을 모두 이 분대에 넣는다.
    private void PutAll(int index)
    {
        if (picked.HasValue && UnitKinds.IsWorker(picked.Value)) WorkerPost.Enlist(index, picked.Value, true);
        else ArmySquads.AssignAll(index);
        EndDrag();
        Refresh();
    }

    // 오른쪽 클릭: 분대를 풀어 모두 대기 병력으로 돌린다.
    private void Disband(int index)
    {
        ArmySquads.Disband(index);
        Refresh();
    }

    // 분대 칸을 누르면 그 분대가 있는 곳을 비춘다.
    private void Watch(int index)
    {
        float sum = 0f, across = 0f;
        int n = 0;
        foreach (var u in UnitController.activeUnits)
            if (ArmySquads.IsMember(u) && u.squadSlot == index) { sum += u.transform.position.y; across += u.transform.position.x; n++; }
        var view = FindFirstObjectByType<VerticalScrollCamera>();
        if (n > 0 && view != null) view.JumpTo(across / n, sum / n);
    }

    private void BeginDrag(Chip chip, int squad)
    {
        if (squad >= 0 || picked != chip.type) pickedAll = false;
        picked = chip.type;
        from = null;
        fromSquad = squad;
        Ghost(chip.icon.sprite);
    }

    private void Ghost(Sprite sprite)
    {
        if (ghost != null) Destroy(ghost.gameObject);
        var canvas = GetComponentInParent<Canvas>().rootCanvas.transform;
        ghost = new GameObject("DragIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        ghost.transform.SetParent(canvas, false);
        ((RectTransform)ghost.transform).sizeDelta = new Vector2(56f, 56f);
        ghost.sprite = sprite;
        ghost.preserveAspect = true;
        ghost.raycastTarget = false; // 아래의 분대 칸이 놓기를 받아야 한다
    }

    private void Drag(Vector2 position)
    {
        if (ghost != null) ghost.transform.position = position;
    }

    private void EndDrag()
    {
        if (ghost != null) Destroy(ghost.gameObject);
        picked = null;
        from = null;
        fromSquad = NONE;
    }

    private void Update()
    {
        current = this;
        if (ghost != null && !Input.GetMouseButton(0)) EndDrag(); // 칸 밖에 놓는 등 어떤 경우에도 남지 않게
        ArmySquads.Tick();
        // 일꾼을 눌러 고른 뒤 전장의 거점을 눌러도 배정한다.
        if (ghost == null && picked.HasValue && UnitKinds.IsWorker(picked.Value) && Input.GetMouseButtonDown(0) &&
            EventSystem.current != null && !EventSystem.current.IsPointerOverGameObject() && BaseAt(Input.mousePosition) is { } home) PostPicked(home);
        timer += Time.unscaledDeltaTime;
        if (timer < 0.2f) return;
        timer = 0f;
        Refresh();
    }

    private void Refresh()
    {
        bool open = RoadPath.CrossOpen("Player");
        stance.text = $"교전: {UnitController.StanceName(UnitController.PlayerStance)}";
        ArmySquads.CountByType(-1, counts);
        int waiting = 0;
        foreach (var n in counts.Values) waiting += n;
        reserveTitle.text = waiting == 0 ? "대기\n없음" : $"대기\n{waiting}명";
        Fill(reserve, true);

        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            var view = cards[i];
            ArmySquads.CountByType(i, counts);
            int total = 0;
            foreach (var n in counts.Values) total += n;
            Fill(view.chips, false);

            // 전멸하면 명령도 지운다. 그러지 않으면 새로 넣은 유닛이 옛 명령을 따라 나간다.
            if (total == 0 && !Versus.Puppet && ArmySquads.Get(i).order != ArmySquads.Order.None) ArmySquads.SetOrder(i, ArmySquads.Order.None);
            if (total == 0 && view.size > 1) { if (UIManager.I != null) UIManager.I.ShowToast($"분대 {i + 1}이 전멸했습니다"); }
            view.size = total;

            float hp = 0f, max = 0f;
            int held = 0, antiAir = 0;
            bool fighting = false;
            foreach (var u in ArmySquads.All())
                if (ArmySquads.IsMember(u) && u.squadSlot == i) { hp += u.currentHP; max += u.maxHP; if (u.holding) held++; if (u.RecentlyHit) fighting = true; if (u.HitsAir) antiAir++; }
            view.health.sizeDelta = new Vector2(max > 0f ? (card - 16f) * Mathf.Clamp01(hp / max) : 0f, 6f);
            float ratio = max > 0f ? hp / max : 1f; // 체력이 줄수록 초록 → 노랑 → 빨강
            view.health.GetComponent<Image>().color = ratio > 0.6f ? new Color32(70, 170, 80, 255) : ratio > 0.35f ? new Color32(225, 165, 30, 255) : new Color32(200, 45, 35, 255);
            // 끌거나 고른 것이 있으면 놓을 수 있는 칸을 밝힌다.
            view.back.color = picked.HasValue ? new Color(1f, 0.93f, 0.62f) : new Color(0.95f, 0.92f, 0.85f, 0.96f);
            view.title.text = total > 0 ? $"분대 {i + 1} · {total}명" : $"분대 {i + 1}";

            var slot = ArmySquads.Get(i);
            view.lane.text = ArmySquads.Lane(i) == LaneMap.LEFT ? "▲ 위" : "▼ 아래";
            // 갈래는 위의 단추에 있으므로 상태 줄에는 자리만 적는다.
            string point = ArmySquads.PointName(slot.lane, slot.step).Replace(LaneMap.Name(slot.lane) + " ", "");
            string status = slot.viaHome ? "본진 거쳐 이동"
                          : slot.order == ArmySquads.Order.Advance ? "전진 → " + point
                          : slot.order == ArmySquads.Order.Retreat ? "후퇴 → " + point
                          : slot.order == ArmySquads.Order.Hold ? "버티는 중"
                          : slot.order == ArmySquads.Order.Watch ? (AtTower(i) ? "감시탑 지킴" : "감시탑 가는 중")
                          : total > 0 ? "전군 명령" : "여기에 끌기";
            if (held > 0 && slot.order != ArmySquads.Order.Hold) status = held == total ? "버티는 중" : $"버티는 중 {held}명";
            int joining = UnitController.Joining(i);
            if (joining > 0) status += $" (합류 {joining})";
            if (fighting) view.title.text += " · 교전";
            // 공중을 칠 수 있는 인원. 상태 줄이 비어 있을 때만 적는다.
            if (total > 0 && slot.order == ArmySquads.Order.None && held == 0 && joining == 0) status = antiAir > 0 ? $"대공 {antiAir} · 전군 명령" : "대공 0 · 전군 명령";
            view.status.text = status;
            view.tower.SetActive(open);
            view.status.rectTransform.sizeDelta = new Vector2(open ? card - 80f : card - 8f, 28f);
            view.status.color = slot.order == ArmySquads.Order.Hold || slot.order == ArmySquads.Order.Retreat ? Alert : Ink;
        }
    }

    // 그 분대의 절반 넘게 감시탑 둘레에 와 있는가
    private static bool AtTower(int index)
    {
        int total = 0, there = 0;
        foreach (var u in ArmySquads.All())
            if (ArmySquads.IsMember(u) && u.squadSlot == index)
            {
                total++;
                if (((Vector2)(u.transform.position - Watchtower.At(0))).sqrMagnitude < 25f) there++;
            }
        return there * 2 > total;
    }

    private void Fill(Chip[] chips, bool isReserve)
    {
        int i = 0;
        foreach (var pair in counts)
        {
            if (i >= chips.Length) break;
            var chip = chips[i++];
            chip.type = pair.Key;
            chip.root.SetActive(true);
            var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(pair.Key) : null;
            chip.icon.sprite = data != null ? data.icon : null;
            chip.icon.enabled = chip.icon.sprite != null;
            chip.count.text = chip.icon.enabled || data == null ? $"{pair.Value}" : $"{data.unitName} {pair.Value}";
            chip.back.color = isReserve && picked == pair.Key ? new Color(1f, 0.85f, 0.3f) : Color.white;
        }
        for (; i < chips.Length; i++) chips[i].root.SetActive(false);
        if (isReserve) FitReserve(Mathf.Min(counts.Count, chips.Length));
    }

    private void FitReserve(int shown)
    {
        float room = Width - RESERVE_LEFT - MODE - 10f;
        float step = Mathf.Min(RESERVE_STEP, room / Mathf.Max(1, shown)), size = step - 3f;
        for (int i = 0; i < shown; i++) Resize(reserve[i], RESERVE_LEFT + i * step, (STRIP - size) * 0.5f, size);
    }

    private RectTransform Box(string name, Transform parent, float x, float y, float width, float height, bool visible)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        if (visible) go.AddComponent<Image>().color = new Color(0.95f, 0.92f, 0.85f, 0.96f);
        return rect;
    }

    private Chip MakeChip(Transform parent, float x, float y, float size)
    {
        var rect = Box("Chip", parent, x, y, size, size, true);
        var chip = new Chip { root = rect.gameObject, back = rect.GetComponent<Image>() };
        rect.gameObject.AddComponent<Button>();
        var icon = Box("ChipIcon", rect, 2f, 2f, size - 4f, size - 4f, true);
        chip.icon = icon.GetComponent<Image>();
        chip.icon.color = Color.white;
        chip.icon.preserveAspect = true;
        chip.icon.raycastTarget = false;
        chip.count = Text(rect, 0f, 0f, size - 2f, 18f, 15f);
        chip.count.alignment = TextAlignmentOptions.Right;
        return chip;
    }

    private TextMeshProUGUI Text(Transform parent, float x, float y, float width, float height, float size)
    {
        var rect = Box("SquadText", parent, x, y, width, height, false);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.color = Ink;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14f;
        text.fontSizeMax = size;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    private RectTransform Command(Transform parent, string label, UnityEngine.Events.UnityAction action)
    {
        float high = ScreenFit.Phone ? 40f : 37f;
        var rect = Box("SquadCommand", parent, 0f, 4f, 56f, high, true);
        rect.gameObject.AddComponent<Button>().onClick.AddListener(action);
        Finger(rect, 1f, 3f);
        Text(rect, 0f, 0f, 56f, high, 24f).text = label;
        return rect;
    }

    // 휴대폰: 보이는 크기보다 넓게 눌리게 한다(이웃 단추와는 겹치지 않을 만큼).
    private static void Finger(RectTransform rect, float x, float y)
    {
        if (ScreenFit.Phone) rect.GetComponent<Image>().raycastPadding = new Vector4(-x, -y, -x, -y);
    }
}

// 일꾼 창의 거점 줄(이름 쪽): 놓으면 그 거점의 명령대로 일한다.
public class WorkerDrop : MonoBehaviour, IDropHandler, IPointerClickHandler
{
    public WorkerSlotUI row;
    public void OnDrop(PointerEventData e) => SquadPanel.PostPicked(row.Target);
    public void OnPointerClick(PointerEventData e) => SquadPanel.PostPicked(row.Target);
}

// 거점 줄의 칸 [철] [기름] [수리]: 놓으면 그 일을 맡고, 끌면 한 명을 다른 거점, 분대, 대기 칸으로 옮긴다.
public class WorkerSlotDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public WorkerSlotUI row;
    public int job;
    public void OnBeginDrag(PointerEventData e) => SquadPanel.DragOut(row.Target, job);
    public void OnDrag(PointerEventData e) => SquadPanel.DragTo(e.position);
    public void OnEndDrag(PointerEventData e) => SquadPanel.DragDone(e);
    public void OnDrop(PointerEventData e) => SquadPanel.PostPicked(row.Target, job);
    public void OnPointerClick(PointerEventData e) => SquadPanel.PostPicked(row.Target, job);
    public void OnPointerEnter(PointerEventData e) => row.Hover(job, true);
    public void OnPointerExit(PointerEventData e) => row.Hover(job, false);
}

public class ReserveDrop : MonoBehaviour, IDropHandler
{
    public SquadPanel panel;
    public void OnDrop(PointerEventData e) => panel.BackToReserve();
}
