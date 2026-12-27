using UnityEngine;

// 양 팀 봇 공통 성채 유닛 배치. 성채 유닛은 상대의 공격 한 번을 싸게 막는 수단이다.
// 적이 몰려오는 거점에 그 수에 맞춰 세우고, 중반부터는 맨 앞 거점에 하나를 미리 둔다. 가격이 살 때마다 올라 많이 쌓지는 않는다.
public static class CastleCare
{
    public const int MOST = 6, PER_BASE = 3;
    private const int ATTACK = 4;             // 보이는 적 병력이 이만큼이면 막을 일이 생긴 것
    private const float SIGHT = 16f, EARLY = 90f, OPENING = 100f, PREPARE = 300f, GAP = 6f;
    private const int SPARE_IRON = 200;       // 급하지 않을 때는 이만큼 남기고 산다
    public static int Teams = 3;              // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적
    public static readonly int[] Placed = new int[2];
    private static readonly float[] next = new float[2];

    public static void Reset() { next[0] = next[1] = 0f; Placed[0] = Placed[1] = 0; }

    public static int Wanted(int attackers) => attackers < ATTACK ? 0 : Mathf.Min(PER_BASE, 1 + attackers / 8);

    public static void Run(string team)
    {
        int index = team == "Enemy" ? 1 : 0;
        var spawn = SpawnManager.I;
        if (spawn == null || (Teams & (1 << index)) == 0 || Difficulty.Of(index) == Difficulty.Level.Easy) return;
        float now = spawn.MatchSeconds;
        if (next[index] > now + GAP) next[index] = 0f; // 새 판
        bool guarding = BotHelpers.Threatened(team); // 초반 러시는 일찍, 적은 수에도 성채 유닛으로 막는다
        if (now < (guarding ? 20f : EARLY) || now < next[index]) return;

        BaseController main = null, attacked = null, front = null;
        int total = 0, worst = 0;
        float far = 0f;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag(team) && !b.isOutpost) main = b;
        if (main == null) return;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.isConstructed || TeamMate.Owns(b) || !b.CompareTag(team)) continue;
            int have = SpawnManager.CastleCount(b);
            total += have;
            int attackers = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && !u.isDecoy && !u.CompareTag(team) && !u.IsStaticUnit && !UnitKinds.IsWorker(u.unitType) && !UnitKinds.IsDrone(u.unitType) &&
                    (u.transform.position - b.transform.position).sqrMagnitude < SIGHT * SIGHT && FogOfWar.Sees(team, u.transform.position)) attackers++;
            int want = guarding && attackers >= 2 && now < 360f ? Mathf.Min(PER_BASE, 1 + attackers / 4) : Wanted(attackers);
            if (have < want && attackers > worst) { worst = attackers; attacked = b; }
            float d = Vector2.Distance(main.transform.position, b.transform.position);
            if (b.isOutpost && have == 0 && d > far) { far = d; front = b; }
        }
        if (total >= MOST) return;

        var target = attacked;
        if (target == null && now >= PREPARE && total < 2) target = front;
        // 초반 러시 대비: 성채 유닛이 하나도 없으면 본진에 하나를 먼저 세운다.
        bool opening = total == 0 && now >= OPENING && (BotHelpers.GuardTeams & (1 << index)) != 0;
        if (target == null && opening) target = main;
        // 부품 전략이 정한 수비병 수를 미리 채운다.
        bool planned = target == null && PartBot.On(index) && total < (PartBot.Cautious(index) ? Mathf.Min(1, PartBot.Guard(index)) : PartBot.Guard(index)) && now >= OPENING;
        if (planned) target = front != null ? front : main;
        if (target == null) return;

        int iron = team == "Enemy" ? spawn.enemyDefIronCost : spawn.playerDefIronCost;
        int oil = team == "Enemy" ? spawn.enemyDefOilCost : spawn.playerDefOilCost;
        int keep = attacked != null || opening || planned ? 0 : SPARE_IRON;
        bool can = team == "Enemy"
            ? EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(iron + keep, oil)
            : ResourceManager.I != null && ResourceManager.I.CheckCost(iron + keep, oil);
        if (!can) return;
        int before = SpawnManager.CastleCount(target);
        spawn.TrySpawnBaseDefense(team, target);
        if (SpawnManager.CastleCount(target) > before) Placed[index]++;
        next[index] = now + GAP;
    }
}
