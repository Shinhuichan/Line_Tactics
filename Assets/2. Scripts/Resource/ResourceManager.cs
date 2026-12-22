using UnityEngine;
using TMPro; // UI 표시용

public class ResourceManager : SingletonBehaviour<ResourceManager>
{
    protected override bool IsDontDestroy() => false;

    [Header("철제 설정 (자동 회복)")]
    public int maxIron = 1000;
    public int currentIron = 100;
    public float ironRegenInterval = 1.0f; // 1초마다
    public int ironRegenAmount = 5;        // 5씩 회복

    [Header("기름 설정 (회복 안됨)")]
    public int maxOil = 100;
    public int currentOil = 50;

    [Header("UI 연결")]
    public TextMeshProUGUI ironText;
    public TextMeshProUGUI oilText;

    private float timer = 0f;

    protected override void Awake()
    {
        base.Awake();
        UpdateUI();
    }

    void Update()
    {
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return;
        // 철제 자동 회복 로직
        if (currentIron < maxIron)
        {
            timer += Time.deltaTime;
            if (ironRegenInterval > 0f && timer >= ironRegenInterval)
            {
                int ticks = Mathf.FloorToInt(timer / ironRegenInterval);
                timer -= ticks * ironRegenInterval;

                // 🏰 [신규] 농성 모드 시 자원 수급량 5배 증가
                int amountToAdd = ticks * ironRegenAmount;
                
                if (TacticalCommandManager.I != null && 
                    TacticalCommandManager.I.currentState == TacticalState.Siege)
                {
                    amountToAdd *= 5;
                    
                    // (선택사항) 농성 효과가 적용 중임을 알리고 싶다면 여기에 로그나 효과 추가 가능
                    // Debug.Log("농성 보너스: 자원 수급 5배!");
                }

                AddResource(amountToAdd, 0);
            }
        }
    }

    // 💰 구매 가능 여부 확인
    public bool CheckCost(int iron, int oil)
    {
        return iron >= 0 && oil >= 0 && currentIron >= iron && currentOil >= oil;
    }

    // 💸 자원 소비
    public void SpendResource(int iron, int oil)
    {
        if (!CheckCost(iron, oil)) return;
        currentIron -= iron;
        currentOil -= oil;
        UpdateUI();
    }

    // ➕ 자원 획득 (나중에 적 처치 보상 등으로 사용)
    public int Deposit(ResourceType type, int amount)
    {
        if (type != ResourceType.Iron && type != ResourceType.Oil) return 0;
        int room = type == ResourceType.Iron ? maxIron - currentIron : maxOil - currentOil;
        int accepted = Mathf.Clamp(amount, 0, Mathf.Max(0, room));
        if (accepted > 0)
            AddResource(type == ResourceType.Iron ? accepted : 0, type == ResourceType.Oil ? accepted : 0);
        return accepted;
    }

    public void AddResource(int iron, int oil)
    {
        if (iron < 0 || oil < 0) return;
        currentIron += Mathf.Min(iron, Mathf.Max(0, maxIron - currentIron));
        currentOil += Mathf.Min(oil, Mathf.Max(0, maxOil - currentOil));

        if (currentIron > maxIron) currentIron = maxIron;
        if (currentOil > maxOil) currentOil = maxOil;

        UpdateUI();
        
    }

    void UpdateUI()
    {
        if (ironText != null) ironText.text = $"{currentIron} / {maxIron}";
        if (oilText != null) oilText.text = $"{currentOil} / {maxOil}";
    }
}