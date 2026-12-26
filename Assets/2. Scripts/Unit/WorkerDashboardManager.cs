using UnityEngine;
using System.Collections.Generic;
using TMPro;

public class WorkerDashboardManager : SingletonBehaviour<WorkerDashboardManager>
{
    protected override bool IsDontDestroy() => false;

    [Header("UI 설정")]
    public GameObject dashboardPanel; // 전체 패널
    public Transform slotContainer;   // Vertical Layout Group이 있는 부모
    public GameObject slotPrefab;     // WorkerSlotUI 프리팹

    [Header("현황판")]
    public TextMeshProUGUI totalIdleText;

    private List<WorkerSlotUI> activeSlots = new List<WorkerSlotUI>();
    private float updateTimer = 0f;

    private void Start()
    {
        // 1. 시작 시 패널 무조건 활성화 (Toggle 제거)
        if (dashboardPanel != null) dashboardPanel.SetActive(true);

        // 2. 초기 리스트 작성
        RebuildSlotList();
    }

    void Update()
    {
        // Toggle 키 입력(Tab) 로직 제거됨 - 상시 활성화

        // 3. 0.25초마다 상태 갱신
        updateTimer += Time.deltaTime;
        if (updateTimer >= 0.25f)
        {
            CheckAndRefreshDashboard();
            updateTimer = 0f;
        }
    }

    // 🌟 [핵심 로직] 값 갱신 및 새 건물 감지
    public void CheckAndRefreshDashboard()
    {
        // 현재 완성된 아군 기지 목록을 가져옴
        List<BaseController> currentBases = GetConstructedPlayerBases();

        // 4. 기지 개수와 슬롯 개수가 다르면 -> 건물이 새로 지어졌거나 파괴됨 -> 리스트 재작성
        if (currentBases.Count != activeSlots.Count || activeSlots.Exists(s => s == null || !currentBases.Contains(s.Target)))
        {
            RebuildSlotList(currentBases); // 최적화를 위해 리스트를 넘겨줌
        }
        else
        {
            // 개수가 같으면 -> 값(인원 수, 버튼 상태)만 갱신 (성능 부하 최소화)
            RefreshAllSlots();
        }

        // 백수 카운트는 항상 갱신
        UpdateIdleCount();
    }

    // 현재 완성된 플레이어 기지를 찾는 헬퍼 함수
    List<BaseController> GetConstructedPlayerBases()
    {
        List<BaseController> list = new List<BaseController>();
        BaseController[] bases = FindObjectsByType<BaseController>(FindObjectsSortMode.None);
        foreach (var b in bases)
        {
            if (b.CompareTag("Player") && b.isConstructed && !WorkerOrders.Closed(b))
            {
                list.Add(b);
            }
        }
        list.Sort((a, b) => TeamMate.Owns(a).CompareTo(TeamMate.Owns(b))); // 내 거점이 먼저, 아군 거점이 뒤
        return list;
    }

    // 슬롯 목록을 맞춘다. 전부 지우고 다시 만들면 꾸미기 전 모습이 잠깐 보여 창이 깜빡이므로,
    // 남아 있는 거점의 줄은 그대로 두고 사라진 것만 지우고 새 것만 만든다.
    public void RebuildSlotList(List<BaseController> preFoundBases = null)
    {
        List<BaseController> targets = preFoundBases ?? GetConstructedPlayerBases();

        for (int i = activeSlots.Count - 1; i >= 0; i--)
        {
            var slot = activeSlots[i];
            if (slot != null && targets.Contains(slot.Target)) continue;
            if (slot != null) Discard(slot.gameObject);
            activeSlots.RemoveAt(i);
        }
        // 편집기에서 넣어 둔 보기용 줄
        foreach (Transform child in slotContainer)
        {
            var slot = child.GetComponent<WorkerSlotUI>();
            if (slot == null || !activeSlots.Contains(slot)) Discard(child.gameObject);
        }

        foreach (var b in targets)
        {
            if (activeSlots.Exists(s => s != null && s.Target == b)) continue;
            GameObject obj = Instantiate(slotPrefab, slotContainer);
            WorkerSlotUI ui = obj.GetComponent<WorkerSlotUI>();
            ui.Setup(b);
            ui.Refresh();
            ui.HideUntilStyled();
            activeSlots.Add(ui);
        }
        RefreshAllSlots();
    }

    // Destroy는 프레임 끝에야 지우므로, 먼저 꺼서 줄 수를 셀 때 빠지게 한다.
    private static void Discard(GameObject row)
    {
        row.SetActive(false);
        Destroy(row);
    }

    // 기존 슬롯들의 UI 텍스트/버튼 상태만 갱신
    void RefreshAllSlots()
    {
        // 혹시 모를 null 체크 (파괴된 슬롯 방지)
        for (int i = activeSlots.Count - 1; i >= 0; i--)
        {
            if (activeSlots[i] == null)
            {
                activeSlots.RemoveAt(i);
                continue;
            }
            activeSlots[i].Refresh();
        }
    }

    void UpdateIdleCount()
    {
        if (totalIdleText == null) return;

        int idleCount = 0;
        WorkerAbility[] allWorkers = FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None);
        
        foreach (var w in allWorkers)
        {
            if (!w.CompareTag("Player") || w.IsMate) continue;
            
            // 소속이 없으면(assignedBase == null) 백수로 간주
            if (WorkerPost.Waiting(w))
            {
                idleCount++;
            }
        }

        totalIdleText.text = $"쉬는 일꾼: {idleCount}";
    }

    // --- 🎮 버튼 기능 구현 ---

    // 고르고 보내는 규칙은 Game/WorkerOrders.cs에 있다(멀티 대전의 상대 편도 같은 규칙을 쓴다).
    public void OnPlusClick(BaseController targetBase)
    {
        if (Versus.Relay(NetCommand.Kind.WorkerPlus, NetPlace.Of(targetBase.transform.position))) return;
        if (WorkerOrders.Add(targetBase)) CheckAndRefreshDashboard();
    }

    public void OnMinusClick(BaseController targetBase)
    {
        if (Versus.Relay(NetCommand.Kind.WorkerMinus, NetPlace.Of(targetBase.transform.position))) return;
        if (WorkerOrders.Remove(targetBase)) CheckAndRefreshDashboard();
    }

    public void OnTaskChange(BaseController targetBase, BaseTask newTask)
    {
        if (Versus.Relay(NetCommand.Kind.WorkerTask, NetPlace.Of(targetBase.transform.position), (int)newTask)) return;
        WorkerOrders.SetTask(targetBase, newTask);
        RefreshAllSlots();
    }

    // 🛠️ 수리 버튼: 수리 중에 다시 누르면 일꾼을 불러들인다.
    public void OnRepairClick(BaseController targetBase)
    {
        if (Versus.Relay(NetCommand.Kind.Repair, NetPlace.Of(targetBase.transform.position))) return;
        WorkerOrders.Repair(targetBase);
        RefreshAllSlots(); // 버튼 비활성화 갱신
    }
}
