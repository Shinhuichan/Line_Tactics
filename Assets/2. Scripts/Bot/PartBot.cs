using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Part = PartBook.Part;

// 보통·어려움 봇의 전략: PartBook 의 부품을 초반·중반·후반에 하나씩 골라 이어 붙인다.
// 어려움은 그 상대 종족에 가장 잘 통한 1~4위에서, 보통은 5~8위에서 고른다.
// 쉬움, 도전, 특별 모드, 전략을 정해 준 판은 StrategyBook 의 전략표를 그대로 쓴다.
public static class PartBot
{
    private const int SHORTLIST = 4;
    public static int Teams = 3; // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적
    private static readonly Part[][] cur = { new Part[3], new Part[3] };
    private static readonly int[] stage = { -1, -1 };

    private static readonly UnitType[][] ANTI_AIR =
    {
        new[] { UnitType.Archer, UnitType.Ballista, UnitType.Mage },
        new[] { UnitType.Corpse, UnitType.Succubus, UnitType.Medusa, UnitType.Gargoyle, UnitType.Trumpeter },
        new[] { UnitType.Radiant, UnitType.Ark, UnitType.SkyBlade, UnitType.Arbiter, UnitType.Guardian },
    };
    private static readonly UnitType[] SUPPORT = { UnitType.Healer, UnitType.FlagBearer, UnitType.Trumpeter, UnitType.Choir };

    public static void Reset()
    {
        stage[0] = stage[1] = -1;
        Array.Clear(cur[0], 0, 3);
        Array.Clear(cur[1], 0, 3);
    }

    public static string OpeningKind(int team) => On(team) && cur[team][0] != null ? cur[team][0].kind : "";
    public static bool On(int team) => stage[team] >= 0;
    public static bool Owns(StrategyBook.Plan plan) => PartBook.All.Any(p => p.name == plan.name) ||
        BotBook.Lines.Any(race => race.Any(l => l.Any(p => p.name == plan.name)));
    public static bool Has(UnitRace race) => BotBook.Lines[RaceIndex(race)].Length > 0;

    private static int I(string tag) => tag == "Enemy" ? 1 : 0;
    private static string Tag(int team) => team == 1 ? "Enemy" : "Player";
    private static int RaceIndex(UnitRace race) => race == UnitRace.Demonic ? 1 : race == UnitRace.Angelic ? 2 : 0;
    private static Part Now(int team) => cur[team][stage[team]];

    private static bool Fits(Part a, Part b) =>
        a.units.Intersect(b.units).Any() && (a.owners.Length == 0 || a.owners.Intersect(b.units).Any());

    private static bool SeesAir(int team)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.CompareTag(Tag(team)) && !u.IsStaticUnit && u.isFlyingUnit &&
                !UnitKinds.IsWorker(u.unitType) && FogOfWar.Remembers(team, u)) return true;
        return false;
    }

    // 단계마다 쓰는 통째 전략의 네 순위(5단계 1~4위, 4단계 5~8위 … 1단계 17~20위)에서 그 시기의 부품을 모은다.
    // 목록이 짧으면 있는 것 중 가장 아래 넷을 쓴다.
    private static List<Part> Window(int team, int race, int st)
    {
        var lines = BotBook.Lines[race];
        int start = ((int)Difficulty.Level.Hard - (int)Difficulty.Of(team)) * SHORTLIST;
        start = Math.Min(start, Math.Max(0, lines.Length - SHORTLIST));
        return lines.Skip(start).Take(SHORTLIST).Select(l => l[st]).ToList();
    }

    private static Part Choose(int team, int race, int st)
    {
        // 직접 지휘를 오간 판은 앞 단계가 비어 있을 수 있다.
        Part previous = null;
        for (int k = st - 1; k >= 0 && previous == null; k--) previous = cur[team][k];
        bool book = BotBook.Lines[race].Length > 0;
        var all = book ? Window(team, race, st) : PartBook.All.Where(p => p.race == race && p.stage == st).ToList();
        var level = Difficulty.Of(team);
        int foe = RaceIndex(team == 1 ? GameManager.I.playerRace : GameManager.I.enemyRace);
        // 상대 종족 기준 순위. 어려움은 위쪽 묶음, 보통은 그다음 묶음이라 서로 다른 전략을 쓴다.
        var ranked = book ? all : all.Where(p => !PartBook.Extra.Contains(p.name)).OrderByDescending(p => p.rate[foe]).ToList();
        int size = SHORTLIST;
        int start = book || level == Difficulty.Level.Hard ? 0 : size;

        var candidates = ranked.Where(p => previous == null || Fits(previous, p)).ToList();
        if (candidates.Count == 0) candidates = ranked;
        // 비행 적을 봤으면 그것을 칠 수 있는 부품에서 고른다.
        if (st > 0 && level >= Difficulty.Level.Normal && SeesAir(team))
        {
            var ready = candidates.Where(p => p.units.Intersect(ANTI_AIR[race]).Any()).ToList();
            if (ready.Count > 0) candidates = ready;
        }
        // 제 묶음에 이어지는 것이 없으면 바로 아래 순위에서 가져온다.
        var shortlist = candidates.Where(p => ranked.IndexOf(p) >= start && ranked.IndexOf(p) < start + size).ToList();
        if (shortlist.Count == 0) shortlist = candidates.Where(p => ranked.IndexOf(p) >= start).Take(SHORTLIST).ToList();
        if (shortlist.Count == 0) shortlist = candidates.Skip(Math.Max(0, candidates.Count - SHORTLIST)).ToList();
        // 덧붙인 부품은 순위에 끼우지 않고 보통 묶음에 하나 더 얹는다. 기존 부품이 밀려나 유닛 종류가 줄지 않게 한다.
        if (!book && level != Difficulty.Level.Hard) shortlist.AddRange(all.Where(p => PartBook.Extra.Contains(p.name) && (previous == null || Fits(previous, p))));
        var pick = shortlist[UnityEngine.Random.Range(0, shortlist.Count)];
        cur[team][st] = pick;
        stage[team] = st;
        return pick;
    }

    private static StrategyBook.Plan Make(int team, Part p)
    {
        string mix = string.Join(",", p.units.Select((u, i) => u + ":" + (p.weights != null ? p.weights[i] : SUPPORT.Contains(u) ? 2 : 6)));
        string finisher = p.kind == "압박" || p.kind == "결전" ? "속결" : p.kind == "견제" ? "사냥" :
                          p.kind == "수비" || p.kind == "반격" ? "한 방" : p.kind == "장악" ? "조이기" :
                          p.kind == "공성" ? "말려 죽이기" : "균형";
        float retreat = p.kind == "압박" || p.kind == "결전" ? 0.15f :
                        p.kind == "장악" || p.kind == "반격" || p.kind == "수비" ? 0.4f : 0.25f;
        int cap = p.stage == 0 ? 16 : p.stage == 1 ? 36 : 50;
        int army = Math.Max(3, (int)Math.Round(cap / p.pop));

        // 앞 부품에서 못 마친 연구는 이어서 먼저 마친다.
        var names = new List<string>();
        for (int k = 0; k < p.stage; k++)
            if (cur[team][k] != null) names.AddRange(cur[team][k].research);
        names.AddRange(p.research);
        string upgrades = string.Join(",", names.Distinct().Select(Asset));
        var phase = new StrategyBook.Phase(mix, upgrades, p.attack, p.attack >= 9999 ? 99 : army, retreat);

        string opening = p.units[0] + ":1";
        if (p.stage == 0)
        {
            string worker = StrategyBook.WorkerKey(p.race);
            int w = Math.Max(0, p.workers - 3);
            UnitType u0 = p.units[0], u1 = p.units[p.units.Length > 1 ? 1 : 0];
            opening = p.kind == "압박" ? $"{worker}:2,{u0}:4,{worker}:2,{u1}:3"
                    : p.kind == "확장" ? $"{worker}:{Math.Max(1, w)},{u0}:2,{u1}:1"
                    : $"{worker}:2,{u0}:2,{worker}:{Math.Max(1, w / 2)},{u1}:2,{worker}:{Math.Max(1, w - w / 2)}";
        }
        // 확장·수비 초반은 일꾼을 다 뽑기 전에 병력부터 낸다(3단계부터).
        if (p.stage == 0 && (p.kind == "확장" || p.kind == "수비") && Difficulty.Smart(team))
        {
            string worker = StrategyBook.WorkerKey(p.race);
            int rest = Math.Max(2, p.workers - 3);
            UnitType u0 = p.units[0], u1 = p.units[p.units.Length > 1 ? 1 : 0];
            opening = $"{worker}:3,{u0}:3,{worker}:{rest / 2},{u1}:3,{worker}:{rest - rest / 2}";
        }
        return new StrategyBook.Plan(p.name, finisher, StrategyBook.Counter.Melee, p.workers,
                                     p.expand.Length > 0 || p.stage > 0 ? 8f : 0f, p.kind == "장악" || p.kind == "압박",
                                     opening, phase, phase, phase);
    }

    // 부품표의 연구 이름(한글)을 자료 이름으로 바꾼다.
    private static string Asset(string name)
    {
        var upgrade = UpgradeManager.I != null ? UpgradeManager.I.allUpgrades.Find(x => x != null && x.upgradeName.Trim() == name) : null;
        return upgrade != null ? upgrade.name.Substring("Upgrade_".Length) : "";
    }

    public static StrategyBook.Plan Begin(int team, UnitRace race) => Make(team, Choose(team, RaceIndex(race), 0));

    public static StrategyBook.Plan Next(int team, UnitRace race, int st) => Make(team, Choose(team, RaceIndex(race), st));

    // ───── 확장, 길목 건물, 성채 유닛, 분대에 넣는 값 ─────
    public static int Workers(string tag) => Now(I(tag)).workers;
    public static int Road(int team) => Now(team).road;
    public static int Guard(int team) => Now(team).guard;
    // 0 = 전원 대기, 1 = 한 덩어리, 2 = 나눠 운용
    public static int Squad(int team) => Now(team).squad;

    // 거점을 짓기 시작할 시각: 지금까지 고른 부품과, 아직 안 고른 단계의 기본값을 이어 붙인다.
    private static List<int> Dues(int team)
    {
        var list = new List<int>();
        for (int s = 0; s <= stage[team]; s++)
            if (cur[team][s] != null) list.AddRange(cur[team][s].expand);
        if (stage[team] < 1) list.Add(420);
        if (stage[team] < 2) list.Add(750);
        while (list.Count < 3) list.Add(900);
        list.Sort();
        return list;
    }

    public static float Due(int team, int owned)
    {
        var dues = Dues(team);
        return dues[Math.Min(owned, dues.Count - 1)];
    }

    private static int Army(int team) => UnitController.activeUnits.Count(u => u != null && !u.isDead && !u.IsStaticUnit && u.CompareTag(Tag(team)) && !UnitKinds.IsWorker(u.unitType) && !UnitKinds.IsDrone(u.unitType));

    // 확장·수비로 시작한 봇은 병력을 갖추기 전에는 거점을 짓지 않고(3단계 아래는 둘째부터), 수비병은 하나만 산다.
    public const int ARMY_BEFORE_OUTPOST = 6;
    public static bool Cautious(int team)
    {
        string kind = OpeningKind(team);
        return kind == "확장" || kind == "수비";
    }

    public static bool MayExpand(int team)
    {
        if (!On(team)) return true;
        if (Cautious(team) && Army(team) < ARMY_BEFORE_OUTPOST &&
            (Difficulty.Smart(team) || BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.CompareTag(Tag(team))))) return false;
        int owned = BaseController.activeBases.Count(b => b != null && b.isOutpost && b.CompareTag(Tag(team)));
        return owned < Dues(team).Count(t => t <= SpawnManager.I.MatchSeconds);
    }
}
