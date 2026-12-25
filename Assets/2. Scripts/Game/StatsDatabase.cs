using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// 경기 기록 데이터베이스. 종족별 누적 수치, 유닛별 생산·사망, 최근 경기를 JSON 파일 하나에 쌓는다.
// 파일 위치는 Application.persistentDataPath의 line_tactics_db.json.
public static class StatsDatabase
{
    public const int KEPT_MATCHES = 500;
    public const string PLAYED = "직접", BOT = "봇";
    // 2대2는 두 자리를 합친 수치라 1대1과 따로 쌓는다. 종족은 앞 자리(내 자리)의 것.
    public const string TEAM = "2대2", PLAYED_TEAM = PLAYED + " " + TEAM, BOT_TEAM = BOT + " " + TEAM;

    // wanted: null이면 1대1 전부, TEAM이면 2대2 전부, 그 밖에는 그 방식만
    public static bool Fits(string wanted, string control) =>
        wanted == null ? !control.EndsWith(TEAM) : wanted == TEAM ? control.EndsWith(TEAM) : control == wanted;

    [Serializable] public class UnitRow { public string name; public int produced, died, defeated; }

    // 한 종족을 한 방식(직접 조작 또는 봇)으로 쓴 누적 기록
    [Serializable] public class RaceRow
    {
        public string race, control;
        public int games, wins, losses, army, workers, lostArmy, lostWorkers, kills, outpostsBuilt, outpostsLost, peakArmy;
        public int peakSum, peakGames; // 판마다의 최대 병력을 더한 값(평균용, 이 값을 적기 시작한 판부터)
        public long iron, oil, damage, seconds;
        public List<UnitRow> units = new List<UnitRow>(); // died: 내 유닛의 사망, defeated: 내가 쓰러뜨린 상대 유닛
    }

    [Serializable] public class SideRow
    {
        public string race, control;
        public bool won;
        public int iron, oil, army, workers, lostArmy, lostWorkers, kills, damage;
    }

    [Serializable] public class MatchRow
    {
        public string when, difficulty;
        public int seconds;
        public SideRow mine, enemy;
    }

    [Serializable] public class Data
    {
        public int version = 1;
        public List<RaceRow> races = new List<RaceRow>();
        public List<MatchRow> matches = new List<MatchRow>();
    }

    public static string Folder => Application.persistentDataPath;
    public static string FilePath => Path.Combine(Folder, "line_tactics_db.json");

    public static string RaceName(UnitRace race) =>
        race == UnitRace.Demonic ? "데모닉" : race == UnitRace.Angelic ? "엔젤릭" : "휴머닉";

    public static Data Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Data();
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
            if (data != null) return data;
        }
        catch (Exception e) // 읽기에 실패해도 경기 중인 유닛과 봇은 멈추지 않는다.
        {
            Debug.LogWarning($"기록 파일을 읽지 못했습니다: {e.Message}");
            // 잠깐 열지 못한 파일은 그대로 둔다.
            if (e is IOException || e is UnauthorizedAccessException) return new Data();
        }
        // 깨진 파일은 덮어쓰지 않고 이름을 바꿔 옆에 남긴다. 그래야 다음에 읽을 때 또 실패하지 않는다.
        try { File.Move(FilePath, FilePath + $".broken_{DateTime.Now:yyyyMMdd_HHmmss}"); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        return new Data();
    }

    private static void Save(Data data)
    {
        // 쓰는 도중 꺼져도 이전 기록이 남도록 임시 파일에 쓴 뒤 바꿔 놓는다.
        string temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonUtility.ToJson(data));
        if (File.Exists(FilePath)) File.Replace(temp, FilePath, FilePath + ".bak");
        else File.Move(temp, FilePath);
    }

    // 경기가 끝난 순간 한 번 부른다. 기록에 실패해도 게임은 계속된다.
    public static void Record(bool playerWon, UnitRace mine, UnitRace enemy, int seconds, bool team = false)
    {
        try
        {
            var data = Load();
            var match = new MatchRow
            {
                when = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                difficulty = Difficulty.Label,
                seconds = seconds,
                mine = Add(data, 0, mine, Arena.Enabled ? (team ? BOT_TEAM : BOT) : (team ? PLAYED_TEAM : PLAYED), playerWon, seconds),
                enemy = Add(data, 1, enemy, team ? BOT_TEAM : BOT, !playerWon, seconds),
            };
            data.matches.Add(match);
            if (data.matches.Count > KEPT_MATCHES) data.matches.RemoveRange(0, data.matches.Count - KEPT_MATCHES);
            Save(data);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"기록을 저장하지 못했습니다: {e.Message}");
        }
    }

    private static SideRow Add(Data data, int team, UnitRace race, string control, bool won, int seconds)
    {
        var side = MatchStats.Sides[team];
        var other = MatchStats.Sides[1 - team];
        string name = RaceName(race);
        var row = data.races.Find(r => r.race == name && r.control == control);
        if (row == null) data.races.Add(row = new RaceRow { race = name, control = control });

        row.games++;
        if (won) row.wins++; else row.losses++;
        row.iron += side.iron;
        row.oil += side.oil;
        row.army += side.army;
        row.workers += side.workers;
        row.lostArmy += side.lostArmy;
        row.lostWorkers += side.lostWorkers;
        row.kills += side.kills;
        row.damage += Mathf.RoundToInt(side.damage);
        row.outpostsBuilt += side.outpostsBuilt;
        row.outpostsLost += side.outpostsLost;
        row.peakArmy = Mathf.Max(row.peakArmy, side.peakArmy);
        row.peakSum += side.peakArmy;
        row.peakGames++;
        row.seconds += seconds;
        foreach (var pair in side.made) Unit(row, pair.Key).produced += pair.Value;
        foreach (var pair in side.died) Unit(row, pair.Key).died += pair.Value;
        foreach (var pair in other.died) Unit(row, pair.Key).defeated += pair.Value;

        return new SideRow
        {
            race = name, control = control, won = won, iron = side.iron, oil = side.oil, army = side.army, workers = side.workers,
            lostArmy = side.lostArmy, lostWorkers = side.lostWorkers, kills = side.kills, damage = Mathf.RoundToInt(side.damage),
        };
    }

    private static UnitRow Unit(RaceRow row, string name)
    {
        var unit = row.units.Find(u => u.name == name);
        if (unit == null) row.units.Add(unit = new UnitRow { name = name });
        return unit;
    }

    // 지금까지의 기록을 날짜가 붙은 파일로 옮기고 빈 기록에서 다시 시작한다.
    public static void Archive()
    {
        try
        {
            if (File.Exists(FilePath)) File.Move(FilePath, Path.Combine(Folder, $"line_tactics_db_{DateTime.Now:yyyyMMdd_HHmmss}.json"));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"기록을 옮기지 못했습니다: {e.Message}");
        }
    }

    // 이 종족으로 상대 종족마다 거둔 승패
    public static void Against(Data data, string race, string control, string enemy, out int wins, out int losses)
    {
        wins = losses = 0;
        foreach (var m in data.matches)
        {
            if (m.mine.race != race || m.enemy.race != enemy || !Fits(control, m.mine.control)) continue;
            if (m.mine.won) wins++; else losses++;
        }
    }

    // control이 null이면 직접 조작과 봇을 합친 1대1 기록
    public static RaceRow Total(Data data, string race, string control)
    {
        var total = new RaceRow { race = race, control = control };
        foreach (var r in data.races)
        {
            if (r.race != race || !Fits(control, r.control)) continue;
            total.games += r.games; total.wins += r.wins; total.losses += r.losses;
            total.iron += r.iron; total.oil += r.oil; total.damage += r.damage; total.seconds += r.seconds;
            total.army += r.army; total.workers += r.workers; total.kills += r.kills;
            total.lostArmy += r.lostArmy; total.lostWorkers += r.lostWorkers;
            total.outpostsBuilt += r.outpostsBuilt; total.outpostsLost += r.outpostsLost;
            total.peakArmy = Mathf.Max(total.peakArmy, r.peakArmy);
            total.peakSum += r.peakSum;
            total.peakGames += r.peakGames;
            foreach (var u in r.units)
            {
                var sum = Unit(total, u.name);
                sum.produced += u.produced; sum.died += u.died; sum.defeated += u.defeated;
            }
        }
        return total;
    }

    // 표 계산 프로그램에서 열 수 있게 CSV 세 개로 내보낸다(엑셀이 한글을 읽도록 BOM을 붙인다).
    public static string Export()
    {
        var data = Load();
        var races = new StringBuilder("종족,조작,판,승,패,획득 철,획득 기름,생산 병력,생산 일꾼,처치,손실 병력,손실 일꾼,가한 피해,지은 거점,잃은 거점,총 시간(초)\n");
        var units = new StringBuilder("종족,조작,유닛,생산,사망,쓰러뜨린 상대\n");
        var matches = new StringBuilder("날짜,난이도,시간(초),내 종족,내 조작,승패,내 처치,내 손실,적 종족,적 처치,적 손실\n");
        foreach (var r in data.races)
        {
            races.AppendLine($"{r.race},{r.control},{r.games},{r.wins},{r.losses},{r.iron},{r.oil},{r.army},{r.workers},{r.kills},{r.lostArmy},{r.lostWorkers},{r.damage},{r.outpostsBuilt},{r.outpostsLost},{r.seconds}");
            foreach (var u in r.units) units.AppendLine($"{r.race},{r.control},{u.name},{u.produced},{u.died},{u.defeated}");
        }
        foreach (var m in data.matches)
            matches.AppendLine($"{m.when},{m.difficulty},{m.seconds},{m.mine.race},{m.mine.control},{(m.mine.won ? "승" : "패")},{m.mine.kills},{m.mine.lostArmy},{m.enemy.race},{m.enemy.kills},{m.enemy.lostArmy}");
        try
        {
            var bom = new UTF8Encoding(true);
            File.WriteAllText(Path.Combine(Folder, "db_races.csv"), races.ToString(), bom);
            File.WriteAllText(Path.Combine(Folder, "db_units.csv"), units.ToString(), bom);
            File.WriteAllText(Path.Combine(Folder, "db_matches.csv"), matches.ToString(), bom);
            return Folder;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return null; // 엑셀로 열어 둔 파일은 덮어쓸 수 없다.
        }
    }
}
