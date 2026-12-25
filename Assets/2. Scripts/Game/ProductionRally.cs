// 새로 생산된 병력과 대기 병력이 가서 기다릴 아군 거점. 새 일꾼도 그곳에 배치된다. 없으면 아래 전술 창의 전체 명령을 따른다.
// 멀티 대전에서는 상대 편도 자기 집결지를 따로 가진다.
public static class ProductionRally
{
    public class Point
    {
        public string team;
        private BaseController target;
        public BaseController Target => target != null ? target : null;
        public bool AtTower { get; private set; } // 감시탑을 집결지로 삼음(병력만)
        public float IssuedAt { get; private set; } = -100f; // 집결지를 마지막으로 정한 시각

        public bool ToggleTower()
        {
            if (team == "Player" && RoadPath.CrossOpen("Player") && Versus.Relay(NetCommand.Kind.RallyTower)) return !AtTower;
            AtTower = !AtTower && RoadPath.CrossOpen(team);
            if (AtTower) target = null;
            IssuedAt = UnityEngine.Time.time;
            return AtTower;
        }

        // 같은 거점을 다시 고르면 해제한다. 켜졌으면 true.
        public bool Toggle(BaseController b)
        {
            if (b == null || !b.isConstructed || !b.CompareTag(team)) return false;
            if (team == "Player" && Versus.Relay(NetCommand.Kind.RallyBase, NetPlace.Of(b.transform.position))) return target != b;
            target = target == b ? null : b;
            AtTower = false;
            IssuedAt = UnityEngine.Time.time;
            return target != null;
        }

        // 명령 통로에서: 고르고, 그 사람에게 소리로 알린다.
        public bool Choose(BaseController b)
        {
            if (b == null || !b.isConstructed) return false;
            Toggle(b);
            Versus.Cue(team, Signals.Kind.Command, b.transform.position);
            return true;
        }

        public bool ChooseTower()
        {
            if (!RoadPath.CrossOpen(team)) return false;
            ToggleTower();
            Versus.Cue(team, Signals.Kind.Command, Watchtower.At(0));
            return true;
        }

        // 상대 PC와 관전 화면: 호스트가 보낸 것을 그대로 보여 준다.
        public void Mirror(BaseController b, bool tower) { target = b; AtTower = tower; }
    }

    private static Point mine = new Point { team = "Player" }, rival = new Point { team = "Enemy" };
    public static Point Of(string team) => team == "Enemy" ? rival : mine;
    public static Point New(string team) => new Point { team = team };
    // 사람 팀원의 명령을 처리하는 동안 집결지를 바꿔 끼운다(Seats).
    public static void Swap(string team, ref Point other)
    {
        if (team == "Enemy") (rival, other) = (other, rival);
        else (mine, other) = (other, mine);
    }

    public static BaseController Target => mine.Target;
    public static bool AtTower => mine.AtTower;
    public static void Reset() { mine = new Point { team = "Player" }; rival = new Point { team = "Enemy" }; }
    public static bool ToggleTower() => mine.ToggleTower();
    public static bool Toggle(BaseController b) => mine.Toggle(b);
}
