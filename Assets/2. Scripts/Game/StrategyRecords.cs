using System;
using System.Collections.Generic;
using System.IO;

// 경기 기록(match_log.csv)에서 전략별 승패를 센다. 두 편의 봇이 쓴 전략을 모두 센다.
public static class StrategyRecords
{
    public struct Record
    {
        public int wins, losses;
        public int Games => wins + losses;
        public float Rate => Games > 0 ? (float)wins / Games : 0f;
    }

    public static Dictionary<string, Record> Read(string path)
    {
        var table = new Dictionary<string, Record>();
        if (!File.Exists(path)) return table;
        string[] lines;
        try { lines = File.ReadAllLines(path); }
        catch (IOException) { return table; }

        foreach (var line in lines)
        {
            var cell = line.Split(',');
            if (cell.Length < 7 || (cell[5] != "나" && cell[5] != "적")) continue;
            bool mineWon = cell[5] == "나";
            if (cell[3].StartsWith("봇:")) Add(table, cell[3].Substring(2), mineWon);
            Add(table, cell[4], !mineWon);
        }
        return table;
    }

    private static void Add(Dictionary<string, Record> table, string plan, bool won)
    {
        if (plan.Length == 0) return;
        table.TryGetValue(plan, out var record);
        if (won) record.wins++; else record.losses++;
        table[plan] = record;
    }

    // 지우지 않고 이름을 바꿔 남긴다.
    public static void Archive(string path)
    {
        if (!File.Exists(path)) return;
        try { File.Move(path, path.Replace(".csv", $"_{DateTime.Now:yyyyMMdd_HHmmss}.csv")); }
        catch (IOException) { }
    }
}
