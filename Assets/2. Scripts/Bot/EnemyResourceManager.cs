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

    // 멀티 대전에서 사람이 지휘하는 상대: 자원 규칙을 내 편과 똑같이 맞춘다.
    public void PlayAsHuman()
    {
        var mine = ResourceManager.I;
        if (mine == null) return;
        maxIron = mine.maxIron;
        maxOil = mine.maxOil;
        currentIron = mine.currentIron;
        currentOil = mine.currentOil;
        useAutoRegen = true;
        regenInterval = mine.ironRegenInterval;
        ironRegenAmount = mine.ironRegenAmount;
        timer = 0f;
    }

    public void Mirror(int iron, int oil) { currentIron = iron; currentOil = oil; }

    // 버티기로 자원이 다섯 배가 되는 때
    private static bool Holding => Versus.Human("Enemy")
        ? LaneHold.Both("Enemy") || TacticalCommandManager.Of("Enemy").currentState == TacticalState.Siege
        : EnemyBot.enemyState == TacticalState.Siege;

    private int baseIron, baseOil;

    // 보관량을 처음 크기의 bonus 비율만큼 늘린다.
    public void Expand(float bonus)
    {
        if (baseIron == 0) { baseIron = maxIron; baseOil = maxOil; }
        maxIron += Mathf.RoundToInt(baseIron * bonus);
        maxOil += Mathf.RoundToInt(baseOil * bonus);
    }

    void Update()
    {
        if (Versus.Puppet) return;
        if (useAutoRegen && currentIron < maxIron)
        {
            timer += Time.deltaTime;
            if (timer >= regenInterval)
            {
                timer = 0f;
                
                // 🏰 [신규] 적군도 농성 모드면 자원 수급 5배
                int amountToAdd = ironRegenAmount;

                if (Holding)
                {
                    amountToAdd *= 5;
                }

                MatchStats.Gather("Enemy", amountToAdd, 0);
                AddResource(amountToAdd, 0);
            }
        }
    }

    public bool CheckCost(int iron, int oil)
    {
        return currentIron >= iron && currentOil >= oil;
    }

    public void SpendResource(int iron, int oil)
    {
        currentIron -= iron;
        currentOil -= oil;
    }

    public void AddResource(int iron, int oil)
    {
        currentIron += iron;
        currentOil += oil;

        if (currentIron > maxIron) currentIron = maxIron;
        if (currentOil > maxOil) currentOil = maxOil;
    }
}