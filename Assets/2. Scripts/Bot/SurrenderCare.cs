// 항복. 사람은 직접 누르고, 봇은 되돌릴 수 없을 만큼 밀렸을 때만 한다.
public static class SurrenderCare
{
    public const float EARLIEST = 480f;  // 이보다 이른 판은 끝까지 한다(초)
    public const float HOLD = 30f;       // 이 시간 동안 내내 절망적이어야 한다
    public const float FOE_POWER = 1500f, RATIO = 8f;
    public const int FEW_WORKERS = 3;
    public const float LOW_HOME = 0.35f;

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

    public static bool Hopeless(float time, float mine, float theirs, int workers, float home, int outposts, int guards) =>
        time >= EARLIEST && theirs >= FOE_POWER && theirs >= mine * RATIO && guards < 2 &&
        (workers <= FEW_WORKERS || home < LOW_HOME && outposts == 0);

    // 봇의 생산 담당이 0.5초마다 부른다.
    public static void Run(string team, int workers)
    {
        var game = GameManager.I;
        int side = team == "Player" ? 0 : 1;
        // 사람이 지휘하는 편은 대신 항복하지 않는다. 도전·연습은 정해진 끝이 있다.
        if (game == null || !game.isGameStarted || game.IsGameOver || team == "Player" && !Arena.Enabled ||
            (Teams & (side + 1)) == 0 || !Enabled || Challenge.Active || Practice.Active ||
            LaneMap.Team && Versus.Active) { since[side] = -1f; return; } // 온라인 팀전은 사람 자리가 섞일 수 있어 BOT이 정하지 않는다

        // 팀전은 두 자리를 합쳐 본다: 일꾼은 모두, 왕성은 더 온전한 쪽.
        if (LaneMap.Team)
        {
            workers = 0;
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.CompareTag(team) && UnitKinds.IsWorker(u.unitType)) workers++;
        }

        float home = 0f;
        int outposts = 0, guards = 0;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team)) continue;
            guards += SpawnManager.CastleCount(b);
            if (!b.isOutpost) home = UnityEngine.Mathf.Max(home, b.maxHP > 0f ? b.currentHP / b.maxHP : 0f);
            else if (b.isConstructed) outposts++;
        }
        float time = SpawnManager.I != null ? SpawnManager.I.MatchSeconds : 0f;
        if (!Hopeless(time, ArmyPower.Team(team), ArmyPower.Team(side == 0 ? "Enemy" : "Player"), workers, home, outposts, guards))
        {
            since[side] = -1f;
            return;
        }
        if (since[side] < 0f) since[side] = time;
        else if (time - since[side] >= HOLD) Give(team);
    }
}
