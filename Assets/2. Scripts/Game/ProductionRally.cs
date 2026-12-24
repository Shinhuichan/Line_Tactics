// 새로 생산된 병력과 대기 병력이 가서 기다릴 아군 거점. 새 일꾼도 그곳에 배치된다. 없으면 아래 전술 창의 전체 명령을 따른다.
public static class ProductionRally
{
    private static BaseController target;

    public static BaseController Target => target != null ? target : null;

    public static bool AtTower { get; private set; } // 감시탑을 집결지로 삼음(병력만)

    public static void Reset() { target = null; AtTower = false; }

    public static bool ToggleTower()
    {
        AtTower = !AtTower && RoadPath.CrossOpen("Player");
        if (AtTower) target = null;
        return AtTower;
    }

    // 같은 거점을 다시 고르면 해제한다. 켜졌으면 true.
    public static bool Toggle(BaseController b)
    {
        if (b == null || !b.isConstructed || !b.CompareTag("Player")) return false;
        target = target == b ? null : b;
        AtTower = false;
        return target != null;
    }
}
