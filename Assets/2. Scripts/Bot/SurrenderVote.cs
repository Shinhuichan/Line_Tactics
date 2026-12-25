// 2대2 항복 투표: 편의 두 자리가 모두 찬성해야 항복한다. BOT 팀원은 언제나 찬성한다.
// 온라인에서 두 자리가 모두 사람이면 한 사람이 올린 표는 WINDOW초 동안 남아 동료를 기다린다.
public static class SurrenderVote
{
    public const float WINDOW = 30f;

    private static readonly bool[] yes = new bool[4]; // 편마다 본진 자리, 팀원 자리
    private static readonly float[] until = { 0f, 0f };

    public static void Reset()
    {
        for (int i = 0; i < yes.Length; i++) yes[i] = false;
        until[0] = until[1] = 0f;
    }

    // 그 자리가 찬성한다. otherHuman: 동료 자리를 사람이 맡고 있는가. now: 실제 시간(초).
    // 가결되면 true. 아니면 동료의 표를 기다린다.
    public static bool Cast(string team, bool mateSeat, bool otherHuman, float now)
    {
        int side = team == "Enemy" ? 1 : 0, mine = side * 2 + (mateSeat ? 1 : 0), other = side * 2 + (mateSeat ? 0 : 1);
        if (now > until[side]) yes[side * 2] = yes[side * 2 + 1] = false; // 지난 투표는 버린다
        if (!yes[0 + side * 2] && !yes[1 + side * 2]) until[side] = now + WINDOW;
        yes[mine] = true;
        if (otherHuman && !yes[other]) return false;
        yes[side * 2] = yes[side * 2 + 1] = false;
        return true;
    }
}
