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
        new Entry("hard", "강적을 넘어", $"{Difficulty.Name(Difficulty.Level.Hard)} 난이도에서 승리"),
        new Entry("long", "긴 전쟁", "20분을 넘긴 경기에서 승리"),
        new Entry("practice", "기본기", "튜토리얼 6장을 모두 완료"),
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
        new Entry("team_hard", "어깨를 나란히", $"적 BOT 둘 다 {Difficulty.Name(Difficulty.Level.Hard)}인 2대2에서 승리"),
        // ── 여기부터 도전 업적(설계: 도전 과제 강화). 별도 말이 없으면 어려움 BOT과의 1대1 ──
        new Entry("crowns", "세 왕관", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 세 종족으로 각각 승리"),
        new Entry("unbeaten", "불패의 지휘관", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 10연승"),
        new Entry("barehand", "맨주먹 왕국", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 연구를 하나도 하지 않고 승리"),
        new Entry("onecamp", "외알진", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 거점을 하나도 짓지 않고 승리"),
        new Entry("tenhands", "열 손의 일꾼", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 일꾼을 10명 넘기지 않고 승리"),
        new Entry("onekind", "한 깃발 한 병종", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 전투 유닛 한 종류만 뽑아 승리"),
        new Entry("flawless", "완벽한 수비", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 거점을 잃지 않고 본진 피해 없이 승리"),
        new Entry("frugal", "손실 없는 전쟁", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 전투 유닛을 10기 넘게 잃지 않고 승리"),
        new Entry("flash", "전광석화", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 8분 안에 승리"),
        new Entry("endless", "끝없는 밤", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 40분을 넘긴 경기에서 승리"),
        new Entry("whiteflag", "백기를 올려라", $"{Difficulty.Name(Difficulty.Level.Hard)} BOT의 항복을 10번 받아 내기"),
        new Entry("dex", "전략 사전", "세 종족 BOT의 전략을 모두 이기기"),
        new Entry("shield", "군주의 방패", "\"나를 지켜라!\"를 군주 체력 절반 이상으로 끝내기"),
        new Entry("monarchs", "세 군주의 생존", "\"나를 지켜라!\"를 세 종족으로 모두 끝내기"),
        new Entry("lastone", "혈혈단신", $"{Difficulty.Name(Difficulty.Level.Hard)} 2대2에서 동료가 탈락한 뒤 승리"),
        new Entry("slayer", "만인적", "누적 처치 10,000 (직접 지휘한 1대1)"),
        new Entry("hundred", "천 전의 장수", "누적 승리 100회 (직접 지휘한 판)"),
        new Entry("dice", "주사위의 왕", $"{Difficulty.Name(Difficulty.Level.Hard)}에서 종족 무작위를 골라 5연승"),
    };

    // 이 번호부터가 도전 업적이다(업적 화면의 둘째 쪽).
    public const int BASIC = 25;
    public const int STREAK = 10, DICE_STREAK = 5, SURRENDERS = 10, KILLS = 10000, WINS = 100, WORKERS = 10, LOSSES = 10;
    private static readonly string[] COUNTERS = { "streak", "dice", "surrenders", "kills", "wins", "playing", "crown.0", "crown.1", "crown.2" };

    // 바캉스 스킨: 업적을 모두 달성하면 열린다. 한 번 열리면 업적을 초기화해도 남는다.
    public static bool SummerEarned => PlayerPrefs.GetInt("lt.skin.summer", 0) == 1;

    private static int Add(string counter, int amount)
    {
        int value = PlayerPrefs.GetInt("lt.ach.n." + counter, 0) + amount;
        PlayerPrefs.SetInt("lt.ach.n." + counter, value);
        return value;
    }

    private static void Clear(string counter) => PlayerPrefs.DeleteKey("lt.ach.n." + counter);

    // 연승을 세는 판(어려움 1대1)을 시작할 때 부른다. 지난 판을 끝내지 않고 나갔으면 연승은 끊긴다.
    public static void Begin()
    {
        if (Replay.Playing) return;
        if (PlayerPrefs.GetInt("lt.ach.n.playing", 0) == 1) { Clear("streak"); Clear("dice"); }
        PlayerPrefs.SetInt("lt.ach.n.playing", 1);
        PlayerPrefs.Save();
    }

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
        if (Replay.Playing) return; // 다시 보기는 세지 않는다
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
        Hard(won, race, seconds, me);
        if (Add("kills", me.kills) >= KILLS) Grant("slayer");
        if (won && Add("wins", 1) >= WINS) Grant("hundred");
        Strategist();
        PlayerPrefs.Save();
    }

    private static void Hard(bool won, UnitRace race, int seconds, MatchStats.Side me)
    {
        if (Difficulty.Current != Difficulty.Level.Hard) return;
        Clear("playing");
        if (!won) { Clear("streak"); Clear("dice"); return; }
        PlayerPrefs.SetInt("lt.ach.n.crown." + (int)race, 1);
        if (PlayerPrefs.GetInt("lt.ach.n.crown.0", 0) + PlayerPrefs.GetInt("lt.ach.n.crown.1", 0) + PlayerPrefs.GetInt("lt.ach.n.crown.2", 0) >= 3) Grant("crowns");
        if (Add("streak", 1) >= STREAK) Grant("unbeaten");
        if (Arena.Picked == "Random") { if (Add("dice", 1) >= DICE_STREAK) Grant("dice"); }
        else Clear("dice");
        if (UpgradeManager.I != null && !UpgradeManager.I.allUpgrades.Exists(u => u != null && UpgradeManager.I.IsUnlocked(u, "Player"))) Grant("barehand");
        if (me.outpostsBuilt == 0) Grant("onecamp");
        if (me.peakWorkers <= WORKERS) Grant("tenhands");
        if (me.kinds.Count == 1) Grant("onekind");
        if (me.outpostsLost == 0 && !me.homeHit) Grant("flawless");
        if (me.lostTroops <= LOSSES) Grant("frugal");
        if (seconds <= 480) Grant("flash");
        if (seconds >= 2400) Grant("endless");
        if (SurrenderCare.Who == "Enemy" && Add("surrenders", 1) >= SURRENDERS) Grant("whiteflag");
    }

    // "나를 지켜라!"를 끝까지 막아 낸 뒤에 부른다.
    public static void Protected(float monarchHealth)
    {
        if (monarchHealth >= 0.5f) Grant("shield");
        Sync();
        PlayerPrefs.Save();
    }

    // 다른 기록(전략 도감, 설날 스킨)에 이미 남아 있는 것은 그대로 인정한다.
    public static void Sync()
    {
        if (StrategyDex.Complete(UnitRace.Humanic) && StrategyDex.Complete(UnitRace.Demonic) && StrategyDex.Complete(UnitRace.Angelic)) Grant("dex");
        if (Protect.SkinEarned(0) && Protect.SkinEarned(1) && Protect.SkinEarned(2)) Grant("monarchs");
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
        if (!won || Replay.Playing) return;
        if (Add("wins", 1) >= WINS) Grant("hundred");
        bool lostSeat = TeamOut.Main("Player") || TeamOut.Mate("Player");
        Grant("team_win");
        Grant(lostSeat ? "team_alone" : "team_intact");
        if (seconds <= 600) Grant("team_fast");
        var mate = TeamMate.Of("Player");
        if (mate != null && mate.Race != GameManager.I.playerRace) Grant("team_mixed");
        if (Difficulty.Of(1) == Difficulty.Level.Hard && Arena.MateLevels[1] == Difficulty.Level.Hard)
        {
            Grant("team_hard");
            if (TeamOut.Mate("Player")) Grant("lastone");
        }
        PlayerPrefs.Save();
    }

    // 전략 도감에 기록한 다음에 부른다.
    public static void Strategist()
    {
        for (int i = 0; i < 3; i++)
            if (StrategyDex.Complete((UnitRace)i)) Grant("strategist");
        Sync();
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

    private static void Grant(string id)
    {
        if (Has(id)) return;
        PlayerPrefs.SetInt("lt.ach." + id, 1);
        foreach (var e in All) if (e.id == id) Fresh.Add(e.name);
        if (Count >= All.Length) PlayerPrefs.SetInt("lt.skin.summer", 1);
    }
}
