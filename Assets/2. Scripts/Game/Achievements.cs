using System.Collections.Generic;
using UnityEngine;

// 업적. 표시만 하고 게임 수치는 바꾸지 않는다. 직접 지휘한 판만 센다.
public static class Achievements
{
    public struct Entry
    {
        public readonly string id, name, how;
        public Entry(string id, string name, string how) { this.id = id; this.name = name; this.how = how; }
    }

    public static readonly Entry[] All =
    {
        new Entry("win_humanic", "왕국의 깃발", "휴머닉으로 첫 승리"),
        new Entry("win_demonic", "어둠의 군세", "데모닉으로 첫 승리"),
        new Entry("win_angelic", "빛의 심판", "엔젤릭으로 첫 승리"),
        new Entry("outposts", "넓은 영토", "거점 4개를 동시에 보유"),
        new Entry("population", "대군", "인구 120 도달"),
        new Entry("doctrine", "두 갈래 가르침", "한 종족의 교리 두 가지를 모두 연구해 보기 (두 판에 걸쳐)"),
        new Entry("workers", "빈틈없는 살림", "일꾼을 한 명도 잃지 않고 승리"),
        new Entry("nocastle", "맨몸의 성", "수비병 없이 승리"),
        new Entry("hard", "강적을 넘어", "어려움 난이도에서 승리"),
        new Entry("long", "긴 전쟁", "20분을 넘긴 경기에서 승리"),
        new Entry("practice", "기본기", "연습 과정 3개를 모두 완료"),
        new Entry("challenges", "도전자", "도전 과제를 모두 성공"),
        new Entry("strategist", "전략가", "한 종족 봇의 전략을 모두 이겨 보기"),
        new Entry("tower", "망루의 주인", "한 판에서 감시탑을 5분 넘게 지키기"),
        new Entry("center", "한가운데", "한 판에서 중앙 거점을 5분 넘게 지키기"),
        new Entry("blitz", "번개 같은 승리", "8분 안에 승리"),
        new Entry("razer", "길 열기", "한 판에서 적 길목 건물 3개 부수기"),
        new Entry("veteran", "백전노장", "한 판에서 적 200기 처치"),
        new Entry("builder", "길 위의 건축가", "한 판에서 길목 건물 4개 짓기"),
        new Entry("team_win", "첫 전우", "2대2에서 첫 승리"),
        new Entry("team_intact", "낙오자 없이", "2대2에서 두 자리 모두 살아남아 승리"),
        new Entry("team_alone", "홀로 남아", "2대2에서 한 자리가 탈락하고도 승리"),
        new Entry("team_fast", "번개 협공", "2대2에서 10분 안에 승리"),
        new Entry("team_mixed", "서로 다른 깃발", "2대2에서 팀원과 다른 종족으로 승리"),
        new Entry("team_hard", "어깨를 나란히", "적 BOT 둘 다 어려움인 2대2에서 승리"),
    };

    private static readonly string[][] DOCTRINES =
    {
        new[] { "DOCTRINE_PHALANX", "DOCTRINE_MARCH" },
        new[] { "DOCTRINE_RAMPAGE", "DOCTRINE_UNDYING" },
        new[] { "DOCTRINE_BOND", "DOCTRINE_SOLITUDE" },
    };

    // 방금 끝난 판에서 새로 딴 업적 이름. 결과 화면이 보여 준다.
    public static readonly List<string> Fresh = new List<string>();

    public static bool Has(string id) => PlayerPrefs.GetInt("lt.ach." + id, 0) == 1;

    public static int Count
    {
        get
        {
            int done = 0;
            foreach (var e in All) if (Has(e.id)) done++;
            return done;
        }
    }

    public static void Evaluate(bool won, UnitRace race, int seconds)
    {
        var me = MatchStats.Sides[0];
        if (me.peakOutposts >= 4) Grant("outposts");
        if (me.peakPopulation >= GameRules.MAX_POPULATION) Grant("population");
        Deeds(me);
        if (won && seconds <= 480) Grant("blitz");

        if (UpgradeManager.I != null)
            foreach (var u in UpgradeManager.I.allUpgrades)
                if (u != null && u.specialAbilityKey != null && u.specialAbilityKey.StartsWith("DOCTRINE_") && UpgradeManager.I.IsUnlocked(u, "Player"))
                    PlayerPrefs.SetInt("lt.used." + u.specialAbilityKey, 1);
        foreach (var pair in DOCTRINES)
            if (PlayerPrefs.GetInt("lt.used." + pair[0], 0) == 1 && PlayerPrefs.GetInt("lt.used." + pair[1], 0) == 1) Grant("doctrine");

        if (won)
        {
            Grant(race == UnitRace.Humanic ? "win_humanic" : race == UnitRace.Demonic ? "win_demonic" : "win_angelic");
            if (me.lostWorkers == 0) Grant("workers");
            if (me.castles == 0) Grant("nocastle");
            if (Difficulty.Current == Difficulty.Level.Hard) Grant("hard");
            if (seconds >= 1200) Grant("long");
        }
        Strategist();
        PlayerPrefs.Save();
    }

    private static void Deeds(MatchStats.Side me)
    {
        if (me.towerSeconds >= 300f) Grant("tower");
        if (me.centerSeconds >= 300f) Grant("center");
        if (me.razed >= 3) Grant("razer");
        if (me.kills >= 200) Grant("veteran");
        if (me.works >= 4) Grant("builder");
    }

    // 직접 지휘한 2대2 판. 두 자리의 수치가 합쳐지므로 1대1 업적과 따로 둔다.
    public static void EvaluateTeam(bool won, int seconds)
    {
        if (!won) return;
        bool lostSeat = TeamOut.Main("Player") || TeamOut.Mate("Player");
        Grant("team_win");
        Grant(lostSeat ? "team_alone" : "team_intact");
        if (seconds <= 600) Grant("team_fast");
        var mate = TeamMate.Of("Player");
        if (mate != null && mate.Race != GameManager.I.playerRace) Grant("team_mixed");
        if (Difficulty.Of(1) == Difficulty.Level.Hard && Arena.MateLevels[1] == Difficulty.Level.Hard) Grant("team_hard");
        PlayerPrefs.Save();
    }

    // 전략 도감에 기록한 다음에 부른다.
    public static void Strategist()
    {
        for (int i = 0; i < 3; i++)
            if (StrategyDex.Complete((UnitRace)i)) Grant("strategist");
    }

    // 경기 도중에 채운 업적은 바로 알려 준다.
    public static void Progress()
    {
        if (Arena.Enabled || Versus.Active || Challenge.Active || Practice.Active || Modes.Active || LaneMap.Team) return;
        var me = MatchStats.Sides[0];
        int before = Fresh.Count;
        if (me.peakOutposts >= 4) Grant("outposts");
        if (me.peakPopulation >= GameRules.MAX_POPULATION) Grant("population");
        Deeds(me);
        if (Fresh.Count == before) return;
        PlayerPrefs.Save();
        if (UIManager.I != null) UIManager.I.ShowToast("업적 달성: " + Fresh[Fresh.Count - 1]);
    }

    // 연습과 도전 과제를 끝낸 뒤에 확인한다.
    public static void Courses()
    {
        if (Practice.DoneCount >= Practice.All.Length) Grant("practice");
        if (Challenge.Cleared >= Challenge.All.Length) Grant("challenges");
        PlayerPrefs.Save();
    }

    // 업적을 처음으로 되돌린다. 전적과 연습, 도전, 전략 도감 기록은 그대로다.
    public static void Reset()
    {
        foreach (var e in All) PlayerPrefs.DeleteKey("lt.ach." + e.id);
        foreach (var pair in DOCTRINES)
            foreach (var key in pair) PlayerPrefs.DeleteKey("lt.used." + key);
        Fresh.Clear();
        PlayerPrefs.Save();
    }

    private static void Grant(string id)
    {
        if (Has(id)) return;
        PlayerPrefs.SetInt("lt.ach." + id, 1);
        foreach (var e in All) if (e.id == id) Fresh.Add(e.name);
    }
}
