using UnityEngine;

// 양 팀 봇 공통 확장 규칙. 생산 대기열의 무작위 선택에만 맡기면 값비싼 종족은 끝까지 확장하지 못한다.
// 정해진 시각이 지나면 거점 값을 먼저 모아 짓는다. 본진이 공격받거나 병력이 거의 없을 때는 병력이 먼저다.
public static class ExpansionCare
{
    private static readonly float[] DUE = { 50f, 420f, 700f }; // 첫째, 둘째(중앙), 셋째 거점 값을 먼저 모으기 시작할 시각(초). 이르면 병력이 비어 진다(모의 252판)
    private const int ESCORT = 2;       // 이만큼 병력이 있어야 값을 모은다
    private const float DANGER = 14f;

    // true면 거점 값을 모으는 중이니 다른 곳에 자원을 쓰지 말라는 뜻
    public static bool Run(string team, ExpansionPolicy policy)
    {
        var build = ConstructionManager.I;
        if (build == null || SpawnManager.I == null || GameManager.I == null) return false;
        int index = team == "Enemy" ? 1 : 0;

        int owned = 0;
        BaseController main = null;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team)) continue;
            if (!b.isOutpost) { main = b; continue; }
            owned++;
            // 짓다 만 거점이 있으면 일꾼을 다시 보내는 것이 먼저다.
            if (!b.isConstructed) { build.ResumeAbandoned(team); return false; }
        }
        if (main == null || owned >= DUE.Length || owned >= Difficulty.MaxOutposts(index) || !build.HasFreeSpot() || !build.HasSafeSpot(team)) return false;
        float due = PartBot.On(index) ? PartBot.Due(index, owned) : DUE[owned] * Difficulty.WaveTiming(index);
        if (SpawnManager.I.MatchSeconds < due) return false;

        int army = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.IsStaticUnit || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWorker(u.unitType)) continue;
            if (u.CompareTag(team)) army++;
            else if (FogOfWar.Sees(team, u.transform.position) && (u.transform.position - main.transform.position).sqrMagnitude < DANGER * DANGER) return false;
        }

        if ((owned >= 1 || Difficulty.Smart(index)) && army < PartBot.ARMY_BEFORE_OUTPOST && PartBot.Cautious(index)) return false; // 병력부터 갖춘다

        var data = build.GetOutpostData(team == "Enemy" ? GameManager.I.enemyRace : GameManager.I.playerRace);
        if (data == null) return false;
        bool affordable = team == "Enemy"
            ? EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost)
            : ResourceManager.I != null && ResourceManager.I.CheckCost(data.ironCost, data.oilCost);
        if (affordable)
        {
            if (team == "Enemy") build.TryBuildEnemyOutpost(policy);
            else build.TryBuildPlayerOutpost(policy);
            return false;
        }
        return owned == 0 || army >= ESCORT; // 첫 거점은 병력이 없어도 값을 먼저 모은다
    }
}
