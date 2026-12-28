// 편을 부르는 말. "내 편·적" 대신 팀 색 + 종족("파랑 휴머닉")으로 부른다.
// 2대2에서 같은 편 두 자리의 종족이 같으면 1(본진 갈래), 2(팀원) 번호를 붙인다.
public static class Sides
{
    public static string Color(int team) => team == 0 ? "파랑" : TeamColors.ColorBlind ? "주황" : "빨강";

    private static string RaceOf(int team, bool mate)
    {
        var game = GameManager.I;
        var other = mate ? TeamMate.Of(team == 0 ? "Player" : "Enemy") : null;
        return Modes.RaceName((int)(other != null ? other.Race : team == 0 ? game.playerRace : game.enemyRace));
    }

    // 한 자리(플레이어 하나)의 이름
    public static string Name(int team, bool mate = false)
    {
        if (GameManager.I == null) return Color(team);
        string race = RaceOf(team, mate);
        bool twins = LaneMap.Team && TeamMate.Of(team == 0 ? "Player" : "Enemy") != null && RaceOf(team, false) == RaceOf(team, true);
        return Color(team) + " " + race + (twins ? LaneMap.Top(team == 0 ? "Player" : "Enemy", mate) ? " 위" : " 아래" : "");
    }

    // 편 전체의 이름. 2대2는 두 자리를 묶어 "파랑 팀"으로 부른다.
    public static string Team(int team) => LaneMap.Team ? Color(team) + " 팀" : Name(team);

    // 주격 조사를 붙인다. 번호 "2"만 받침이 없다.
    public static string Subject(string name) => name + (name.EndsWith(" 2") ? "가" : "이");
}
