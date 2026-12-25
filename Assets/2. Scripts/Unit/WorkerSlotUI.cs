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
        SetupButton(minusBtn, () => WorkerDashboardManager.I.OnMinusClick(targetBase), "(-)");
        SetupButton(plusBtn, () => WorkerDashboardManager.I.OnPlusClick(targetBase), "(+)");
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

        // 1. 인원 수 표시
        int arrived = 0;
        int total = targetBase.assignedWorkers.Count;
        foreach(var w in targetBase.assignedWorkers)
        {
            if (w != null && Vector3.Distance(w.transform.position, targetBase.transform.position) <= 5.0f) 
                arrived++; 
        }
        int incoming = total - arrived;
        workerCountText.text = incoming > 0 ? $"{arrived} (+{incoming})" : $"{arrived}";
        baseNameText.text = $"{BaseNames.Of(targetBase)}\n<size=85%>{Mining()}</size>";

        // 2. 버튼 상태 갱신
        // 🌟 [수정] 대문자 Property 사용! (HasIronNear)
        // 이제 리스트에 자원이 1개라도 있으면 무조건 버튼이 활성화됩니다.
        SetButtonState(ironBtn, BaseTask.Iron, targetBase.HasIronNear);
        SetButtonState(oilBtn, BaseTask.Oil, targetBase.HasOilNear);
        SetButtonState(idleBtn, BaseTask.Idle, true);
        // 수리 단추: 거점이나 인접한 길목 건물이 상했고, 철 5가 있고, 농성 중이 아니면 누를 수 있다.
        // 수리는 휴머닉 전용: 다른 종족에게는 단추를 보이지 않는다.
        if (repairBtn != null) repairBtn.gameObject.SetActive(targetBase.buildingRace == UnitRace.Humanic);
        if (repairBtn != null && targetBase.buildingRace == UnitRace.Humanic)
        {
            bool resourceCondition = false;
            if (ResourceManager.I != null) resourceCondition = ResourceManager.I.CheckCost(5, 0);

            bool notSiege = true;
            if (TacticalCommandManager.I != null && TacticalCommandManager.I.currentState == TacticalState.Siege)
                notSiege = false;

            // 최종 활성화 여부
            bool working = RepairCare.Active(targetBase, "Player"); // 고치는 중에는 눌러서 중지
            bool canRepair = working || (resourceCondition && notSiege && RepairCare.Needs(targetBase, "Player"));
            
            repairBtn.interactable = canRepair;
            Tint(repairBtn, working ? activeColor : canRepair ? inactiveColor : disabledColor);
        }
    }

    // 이 거점의 일꾼들이 지금 실제로 캐는 자원. 한쪽이 바닥나면 명령과 달리 다른 쪽을 캘 수 있다.
    private string Mining()
    {
        int iron = 0, oil = 0;
        foreach (var w in targetBase.assignedWorkers)
        {
            if (w == null || w.currentState != WorkerState.MovingToResource && w.currentState != WorkerState.Mining &&
                w.currentState != WorkerState.ReturningToBase) continue;
            if (w.targetResourceType == ResourceType.Oil) oil++; else iron++;
        }
        if (iron == 0 && oil == 0) return "<color=#8A6A50>캐는 일꾼 없음</color>";
        string text = iron > 0 ? $"<color=#2F5F9E>철 캐는 중 {iron}</color>" : "";
        if (oil > 0) text += (iron > 0 ? "  " : "") + $"<color=#7A3FB0>{(iron > 0 ? "기름" : "기름 캐는 중")} {oil}</color>";
        return text;
    }

    // 단추 위를 그림(Img_...)이 덮고 있어, 단추 색만 바꾸면 보이지 않는다. 그림에도 같은 색을 입힌다.
    private static void Tint(Button btn, Color color)
    {
        btn.image.color = color;
        foreach (Transform child in btn.transform)
        {
            var face = child.GetComponent<Image>();
            if (face != null) face.color = color;
        }
    }

    void SetButtonState(Button btn, BaseTask taskType, bool isAvailable)
    {
        // 1. 클릭 가능 여부 설정
        btn.interactable = isAvailable;

        // 2. 색상 설정 (현재 선택된 태스크면 초록색)
        if (!isAvailable)
        {
            Tint(btn, disabledColor);
        }
        else
        {
            Tint(btn, (targetBase.currentTask == taskType) ? activeColor : inactiveColor);
        }
    }

    
}