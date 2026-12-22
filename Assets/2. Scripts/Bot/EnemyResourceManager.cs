using UnityEngine;

public class EnemyResourceManager : SingletonBehaviour<EnemyResourceManager>
{
    protected override bool IsDontDestroy() => false;

    [Header("적 자원 상태")]
    public int maxIron = 3000;
    public int currentIron = 300; // 시작 자원
    public int maxOil = 500;
    public int currentOil = 0;

    [Header("자동 수급 (난이도 보정용)")]
    public bool useAutoRegen = true;
    public float regenInterval = 5.0f;
    public int ironRegenAmount = 5; 

    private float timer = 0f;

    void Update()
    {
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return;
        if (useAutoRegen && currentIron < maxIron)
        {
            timer += Time.deltaTime;
            if (regenInterval > 0f && timer >= regenInterval)
            {
                int ticks = Mathf.FloorToInt(timer / regenInterval);
                timer -= ticks * regenInterval;
                
                // 🏰 [신규] 적군도 농성 모드면 자원 수급 5배
                int amountToAdd = ticks * ironRegenAmount;

                // EnemyBot.enemyState는 static 변수이므로 바로 접근 가능
                if (EnemyBot.enemyState == TacticalState.Siege)
                {
                    amountToAdd *= 5;
                }

                AddResource(amountToAdd, 0);
            }
        }
    }

    public bool CheckCost(int iron, int oil)
    {
        return iron >= 0 && oil >= 0 && currentIron >= iron && currentOil >= oil;
    }

    public void SpendResource(int iron, int oil)
    {
        if (!CheckCost(iron, oil)) return;
        currentIron -= iron;
        currentOil -= oil;
    }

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
    }
}