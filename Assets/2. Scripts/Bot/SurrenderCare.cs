// 항복. 사람은 직접 누르고, 봇은 전장을 살펴 뒤집기 어렵다고 판단할 때 한다.
public static class SurrenderCare
{
    public const float EARLIEST = 480f;  // 이보다 이른 판은 끝까지 한다(초)
    public const float HOLD = 45f;       // 이 시간 동안 내내 절망적이어야 한다
    public const float FOE_POWER = 1200f, RATIO = 3f;
    public const int FEW_WORKERS = 5;
    public const float LOW_HOME = 0.5f, FOE_SHAKY = 0.35f;

    public static string Who { get; private set; } // 항복해서 끝난 판이면 그 편
    public static int Teams = 3;                   // 모의 시험용. 1 = 내 편, 2 = 적

    private static readonly float[] since = { -1f, -1f };

    public static bool Enabled
    {
        get => UnityEngine.PlayerPrefs.GetInt("lt.surrender", 1) == 1;
        set => UnityEngine.PlayerPrefs.SetInt("lt.surrender", value ? 1 : 0);
    }

    public static void Reset()
    {
        SurrenderVote.Reset();
        Voted = false;
        Who = null;
        since[0] = since[1] = -1f;
    }

    // 사람 혼자 BOT 팀원과 하는 2대2는 투표가 그 자리에서 가결된다.
    public static bool Voted { get; private set; }

    public static void Ask(string team)
    {
        if (LaneMap.Team)
        {
            if (!SurrenderVote.Cast(team, false, false, UnityEngine.Time.unscaledTime)) return;
            Voted = true;
        }
        Give(team);
    }

    public static void Give(string team)
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || game.IsGameOver) return; // 팀전에서 항복하면 편 전체가 진다
        Who = team;
        MatchStats.Note(team == "Player" ? 0 : 1, Voted ? "항복 (투표 2:0, BOT 팀원 찬성)" : "항복");
        game.OnGameEnd(team != "Player");
    }

    // 병력이 크게 밀리고(3배), 경제와 본진의 네 가지 불리함 중 둘 이상이면 뒤집기 어렵다. 상대 본진이 위태로우면 아직 모른다.
    public static bool Hopeless(float time, float mine, float theirs, int workers, int foeWorkers, float home, float foeHome, int outposts, int foeOutposts)
    {
        if (time < EARLIEST || theirs < FOE_POWER || theirs < mine * RATIO || foeHome < FOE_SHAKY) return false;
        int behind = 0;
        if (workers <= FEW_WORKERS) behind++;
        if (foeWorkers >= workers * 3) behind++;
        if (home < LOW_HOME) behind++;
        if (outposts == 0 && foeOutposts >= 2) behind++;
        return behind >= 2;
    }

    // 봇의 생산 담당이 0.5초마다 부른다.
    public static void Run(string team, int workers)
    {
        var game = GameManager.I;
        int side = team == "Player" ? 0 : 1;
        // 사람이 지휘하는 편은 대신 항복하지 않는다. 도전·연습은 정해진 끝이 있다.
        if (game == null || !game.isGameStarted || game.IsGameOver || Lab.Active || team == "Player" && !Arena.Enabled && !Versus.BotPlayer ||
            (Teams & (side + 1)) == 0 || !Enabled || Challenge.Active || Practice.Active ||
            LaneMap.Team && Versus.Active) { since[side] = -1f; return; } // 온라인 팀전은 사람 자리가 섞일 수 있어 BOT이 정하지 않는다

        // 팀전은 두 자리를 합쳐 본다: 일꾼은 모두, 왕성은 더 온전한 쪽.
        var worker = new int[2];
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && UnitKinds.IsWorker(u.unitType)) worker[u.CompareTag(team) ? 0 : 1]++;
        // 일꾼은 버티기로 거점 안에 들어가 있을 수 있어 봇이 센 수와 큰 쪽을 쓴다.
        if (!LaneMap.Team) worker[0] = UnityEngine.Mathf.Max(worker[0], workers);

        var home = new float[2];
        var outposts = new int[2];
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            int owner = b.CompareTag(team) ? 0 : 1;
            if (!b.isOutpost) home[owner] = UnityEngine.Mathf.Max(home[owner], b.maxHP > 0f ? b.currentHP / b.maxHP : 0f);
            else if (b.isConstructed) outposts[owner]++;
            foreach (var u in b.garrisonedUnits)
                if (u != null && !u.isDead && UnitKinds.IsWorker(u.unitType) && (owner == 1 || LaneMap.Team)) worker[owner]++;
        }
        float time = SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
        if (!Hopeless(time, ArmyPower.Team(team), ArmyPower.Team(side == 0 ? "Enemy" : "Player"), worker[0], worker[1], home[0], home[1], outposts[0], outposts[1]))
        {
            since[side] = -1f;
            return;
        }
        if (since[side] < 0f) since[side] = time;
        else if (time - since[side] >= HOLD) Give(team);
    }
}
