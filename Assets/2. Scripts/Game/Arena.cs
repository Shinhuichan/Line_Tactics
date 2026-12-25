// 봇 대 봇 설정과 전적. 로비에서 정하고, 다시 시작해도 유지된다.
public static class Arena
{
    public static int MyRace = -1;      // -1이면 누른 종족 카드대로
    public static int EnemyRace = -1;   // -1 무작위
    public static bool Enabled;
    public static int SoloRace = -1;    // 직접 플레이의 내 종족. -1 무작위
    public static int DirectEnemy = -1; // 직접 플레이의 상대 종족. -1 무작위
    public static readonly int[] Plan = { -1, -1 };   // 0 = 내 편, 1 = 적. -1이면 무작위
    public static readonly Difficulty.Level[] Levels = { Difficulty.Level.Normal, Difficulty.Level.Normal };
    // 2대2의 팀원 BOT 설정. 0 = 내 편, 1 = 적. 종족과 전략은 -1이면 무작위.
    public static readonly int[] MateRace = { -1, -1 };
    public static readonly int[] MatePlan = { -1, -1 };
    public static readonly Difficulty.Level[] MateLevels = { Difficulty.Level.Normal, Difficulty.Level.Normal };
    public static int Games = 1;
    public static float Speed = 4f;

    public static int Played, MyWins, EnemyWins;
    public static bool Running;                        // 연속 대전 중
    public static string Race;                          // 누른 종족 카드("Random"이면 판마다 다시 뽑는다)
    public static string Picked;

    public static void Begin(string race) { Race = race; Played = MyWins = EnemyWins = 0; Running = true; }

    public static void Record(bool mine)
    {
        Played++;
        if (mine) MyWins++; else EnemyWins++;
    }

    public static bool HasNext => Running && Enabled && Played < Games;
}
