using System;
using System.Linq;
using UnityEngine;

// 1대1 멀티의 첫 단계: 플레이어의 명령을 한 줄짜리 글로 바꾸고, 어느 편이든 같은 통로로 실행한다.
// 지금은 생산, 생산 취소, 연구, 거점, 길목 건물, 항복만 있다. 분대 명령은 편별 상태를 만든 뒤에 넣는다.
public struct NetCommand
{
    public enum Kind { Produce, CancelProduce, Research, Outpost, RoadWork, Surrender }
    public Kind kind;
    public int number;   // 유닛 종류, 대기열 칸, 건설 자리, 길 번호
    public string id;    // 연구 id

    public static NetCommand Of(Kind kind, int number = 0, string id = "") => new NetCommand { kind = kind, number = number, id = id };

    public string Encode() => $"{(int)kind} {number} {id}";

    // 상대가 보낸 글은 믿지 않는다. 형식이 틀리면 false.
    public static bool TryDecode(string line, out NetCommand command)
    {
        command = default;
        if (string.IsNullOrEmpty(line) || line.Length > 128) return false;
        var part = line.Split(' ');
        if (part.Length < 2 || !int.TryParse(part[0], out int kind) || !int.TryParse(part[1], out int number)) return false;
        if (!Enum.IsDefined(typeof(Kind), kind)) return false;
        command = Of((Kind)kind, number, part.Length > 2 ? part[2] : "");
        return true;
    }

    // team은 "Player" 또는 "Enemy". 보낸 사람이 누구인지는 호스트가 정하고, 명령 글에서 읽지 않는다.
    public bool Apply(string team)
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || game.IsGameOver) return false;
        var race = team == "Player" ? game.playerRace : game.enemyRace;
        switch (kind)
        {
            case Kind.Produce:
                var spawn = SpawnManager.I;
                int wanted = number;
                var units = spawn != null ? spawn.UnitsOf(race) : null;
                // 내 종족의 유닛만 뽑을 수 있다.
                if (units == null || !units.Any(u => u != null && (int)u.type == wanted)) return false;
                return team == "Player" ? spawn.TrySpawnPlayerUnit(number) : spawn.TrySpawnEnemyUnit(number);
            case Kind.CancelProduce:
                if (SpawnManager.I == null || number < 0 || number >= SpawnManager.I.Orders(team).Count) return false;
                SpawnManager.I.CancelOrder(team, number);
                return true;
            case Kind.Research:
                var manager = UpgradeManager.I;
                string key = id;
                var upgrade = manager?.allUpgrades?.Find(u => u != null && u.id == key && (u.isCommonUpgrade || u.raceRequirement == race));
                if (upgrade == null || manager.IsResearching(upgrade, team) || !manager.IsResearchable(upgrade, team)) return false;
                manager.PurchaseUpgrade(upgrade, team);
                return manager.IsResearching(upgrade, team) || manager.IsUnlocked(upgrade, team);
            case Kind.Outpost:
                var sites = ConstructionManager.I != null ? ConstructionManager.I.constructionSpots : null;
                return sites != null && number >= 0 && number < sites.Count && ConstructionManager.I.TryBuildAt(sites[number], team);
            case Kind.RoadWork:
                var roads = RoadWorks.Segments;
                return number >= 0 && number < roads.Count && RoadWorks.Build(team, roads[number]);
            case Kind.Surrender:
                game.OnGameEnd(team != "Player");
                return true;
        }
        return false;
    }
}
