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
        Who = null;
        since[0] = since[1] = -1f;
    }

    public static void Give(string team)
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || game.IsGameOver || LaneMap.Team) return; // 팀전은 팀원이 남아 있어 항복하지 않는다
        Who = team;
        MatchStats.Note(team == "Player" ? 0 : 1, "항복");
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
            (Teams & (side + 1)) == 0 || !Enabled || Challenge.Active || Practice.Active) { since[side] = -1f; return; }

        float home = 0f;
        int outposts = 0, guards = 0;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag(team)) continue;
            guards += SpawnManager.CastleCount(b);
            if (!b.isOutpost) home = b.maxHP > 0f ? b.currentHP / b.maxHP : 0f;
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
