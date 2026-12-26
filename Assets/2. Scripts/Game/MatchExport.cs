using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// 한 판의 자세한 기록. 나중에 그 판의 상황을 그대로 따져 볼 수 있게 한 줄에 하나씩(JSON Lines) 적는다.
//   meta  : 판의 설정과 읽는 법      state : 3초마다의 자원, 병력, 거점, 모든 유닛
//   spawn, death : 유닛이 나오고 죽은 때와 자리      order : 명령이 바뀐 때      note : 큰일(연구, 거점, 교전)
//   end   : 승패와 합계
// 모든 모드(유닛 실험실과 온라인 손님 포함, 다시 보기만 제외)에서 게임이 끝나거나 도중에 나가면 match_detail 폴더에 저장하고 최근 30판을 남긴다.
public class MatchExport : MonoBehaviour
{
    public const float EVERY = 3f;
    private const float CHECK = 0.5f;
    private const int KEEP = 30;

    public static string Folder => Path.Combine(Application.persistentDataPath, "match_detail");
    public static string LastPath { get; private set; } // 이번 판을 저장한 파일
    private static MatchExport current;
    // 아직 끝나지 않아 파일로 남기지 않은 이번 판
    public static string Ongoing => current != null && current.recording && !current.saved && current.log.Length > 0 ? current.log.ToString() : null;

    private readonly StringBuilder log = new StringBuilder();
    private readonly Dictionary<UnitController, int> ids = new Dictionary<UnitController, int>();
    private readonly string[] orders = new string[2];
    private bool recording, saved;
    private float nextState, nextCheck, now;
    private int nextId, noted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        LastPath = null;
        var go = new GameObject("[MatchExport]", typeof(MatchExport));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void OnEnable() { current = this; UnitController.OnSpawned += Spawned; UnitController.OnDied += Died; }

    private void OnDisable()
    {
        UnitController.OnSpawned -= Spawned;
        UnitController.OnDied -= Died;
        Save(false); // 도중에 로비로 나가도 남긴다
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || saved || Replay.Playing || SpawnManager.I == null) return; // 다시 보기는 이미 적은 판이다
        now = SpawnManager.I.MatchSeconds;
        if (!recording) Begin();
        if (game.IsGameOver) { Save(true); return; }
        if (now >= nextCheck) { nextCheck = now + CHECK; Orders(); Notes(); }
        if (now >= nextState) { nextState = now + EVERY; State(); }
    }

    private void Begin()
    {
        recording = true;
        log.Length = 0;
        ids.Clear();
        orders[0] = orders[1] = null;
        noted = 0;
        nextState = nextCheck = now;
        var game = GameManager.I;
        var line = Start("meta");
        line.Append(",\"when\":").Append(Text(DateTime.Now.ToString("yyyy-MM-dd HH:mm")))
            .Append(",\"map\":").Append(Text(LaneMap.Team ? "2v2" : "1v1"))
            .Append(",\"mode\":").Append(Text(Lab.Active ? "lab" : Versus.Active ? (Versus.Puppet ? "online_guest" : "online") : Arena.Enabled ? "bot_vs_bot" : Challenge.Active ? "challenge" : Practice.Active ? "practice" : Modes.Active ? "mode" : "direct"))
            .Append(",\"detail\":").Append(Text(Challenge.Active ? Challenge.Name : Modes.Active ? Modes.Current.ToString() + " " + (Modes.Step + 1) : ""))
            .Append(",\"version\":").Append(Text(Application.version))
            .Append(",\"difficulty\":[").Append(Text(Difficulty.Of(0).ToString())).Append(',').Append(Text(Difficulty.Of(1).ToString())).Append(']')
            .Append(",\"race\":[").Append(Text(game.playerRace.ToString())).Append(',').Append(Text(game.enemyRace.ToString())).Append(']')
            .Append(",\"guide\":").Append(Text("side 0 = Player(left), 1 = Enemy(right). y = road axis (Player home negative), x = lane (negative/positive). unit = [id, side, type, x, y, hp, shield, tags]. tags: worker job (iron/oil/idle/build/repair), status (burn/poison/shock/stun/sleep/stone/slow/seal), in = inside a base, mate = 2v2 teammate, sqN = squad N, botN = bot squad N."));
        End(line);
    }

    private static int SideOf(Component c) => c.CompareTag("Enemy") ? 1 : 0;
    private static string Name(UnitController u) => u.LinkedData != null ? u.LinkedData.unitName : u.unitType.ToString();

    private int Id(UnitController u)
    {
        if (!ids.TryGetValue(u, out int id)) ids[u] = id = ++nextId;
        return id;
    }

    private void Spawned(UnitController u)
    {
        if (!recording || saved || u == null || u.isDecoy || UnitKinds.IsDrone(u.unitType)) return;
        ids[u] = ++nextId; // 죽었던 몸을 다시 쓰는 유닛은 새 번호를 받는다
        Unit("spawn", u, nextId);
    }

    private void Died(UnitController u)
    {
        if (!recording || saved || u == null || u.isDecoy || UnitKinds.IsDrone(u.unitType) || GameManager.I == null) return;
        Unit("death", u, Id(u));
    }

    private void Unit(string kind, UnitController u, int id)
    {
        var line = Start(kind);
        var at = u.transform.position;
        line.Append(",\"id\":").Append(id).Append(",\"side\":").Append(SideOf(u)).Append(",\"type\":").Append(Text(Name(u)))
            .Append(",\"x\":").Append(Num(at.x)).Append(",\"y\":").Append(Num(at.y));
        if (u.mate) line.Append(",\"mate\":1");
        End(line);
    }

    // 전체 명령, 분대, 거점 버티기가 바뀌면 적는다.
    private void Orders()
    {
        for (int side = 0; side < 2; side++)
        {
            string tag = side == 0 ? "Player" : "Enemy";
            var text = new StringBuilder();
            var command = TacticalCommandManager.Of(tag);
            if (command != null)
                text.Append("\"all\":{\"state\":").Append(Text(command.currentState.ToString())).Append(",\"point\":").Append(command.currentRallyIndex)
                    .Append(",\"lane\":").Append(command.currentLane).Append(",\"retreat\":").Append(Flag(command.retreating))
                    .Append(",\"tower\":").Append(Flag(command.watching)).Append("},");
            text.Append("\"squads\":[");
            for (int i = 0; i < ArmySquads.COUNT; i++)
            {
                var slot = ArmySquads.Get(i, tag);
                var bot = BotSquads.Get(side, i < BotSquads.COUNT ? i : 0);
                if (i > 0) text.Append(',');
                text.Append("{\"order\":").Append(Text(slot.order.ToString())).Append(",\"lane\":").Append(slot.lane).Append(",\"step\":").Append(slot.step);
                if (i < BotSquads.COUNT && bot.target != null)
                    text.Append(",\"bot\":").Append(Text(bot.task.ToString())).Append(",\"botY\":").Append(Num(bot.target.transform.position.y)).Append(",\"botLane\":").Append(bot.lane);
                text.Append('}');
            }
            text.Append("],\"held\":[");
            bool first = true;
            foreach (var b in BaseController.activeBases)
                if (b != null && b.CompareTag(tag) && LaneHold.IsHeld(b))
                {
                    text.Append(first ? "" : ",").Append('[').Append(Num(b.transform.position.x)).Append(',').Append(Num(b.transform.position.y)).Append(']');
                    first = false;
                }
            text.Append(']');
            string current = text.ToString();
            if (current == orders[side]) continue;
            orders[side] = current;
            var line = Start("order");
            line.Append(",\"side\":").Append(side).Append(',').Append(current);
            End(line);
        }
    }

    private void Notes()
    {
        var list = MatchStats.Timeline;
        for (; noted < list.Count; noted++)
        {
            var line = Start("note");
            line.Append(",\"side\":").Append(list[noted].team).Append(",\"text\":").Append(Text(list[noted].text));
            End(line);
        }
    }

    private void State()
    {
        var line = Start("state");
        line.Append(",\"side\":[");
        for (int side = 0; side < 2; side++)
        {
            if (side > 0) line.Append(',');
            Side(line, side);
        }
        line.Append("],\"base\":[");
        bool first = true;
        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            var at = b.transform.position;
            line.Append(first ? "" : ",").Append("{\"side\":").Append(SideOf(b)).Append(",\"outpost\":").Append(Flag(b.isOutpost))
                .Append(",\"x\":").Append(Num(at.x)).Append(",\"y\":").Append(Num(at.y))
                .Append(",\"hp\":").Append(Num(b.currentHP)).Append(",\"max\":").Append(Num(b.maxHP)).Append(",\"shield\":").Append(Num(b.currentShield))
                .Append(",\"built\":").Append(Flag(b.isConstructed)).Append(",\"held\":").Append(Flag(LaneHold.IsHeld(b)))
                .Append(",\"task\":").Append(Text(b.currentTask.ToString())).Append(",\"workers\":").Append(b.assignedWorkers.Count)
                .Append(",\"inside\":").Append(b.garrisonedUnits.Count).Append(",\"guards\":").Append(SpawnManager.CastleCount(b))
                .Append(",\"ironLeft\":").Append(b.GetSurroundingResourceAmount(ResourceType.Iron))
                .Append(",\"oilLeft\":").Append(b.GetSurroundingResourceAmount(ResourceType.Oil)).Append('}');
            first = false;
        }
        line.Append("],\"tower\":").Append(Watchtower.Owner[0]).Append(",\"unit\":[");
        first = true;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || UnitKinds.IsDrone(u.unitType)) continue;
            var at = u.transform.position;
            line.Append(first ? "" : ",").Append('[').Append(Id(u)).Append(',').Append(SideOf(u)).Append(',').Append(Text(Name(u)))
                .Append(',').Append(Num(at.x)).Append(',').Append(Num(at.y)).Append(',').Append(Num(u.currentHP)).Append(',').Append(Num(u.currentShield))
                .Append(',').Append(Text(Tags(u))).Append(']');
            first = false;
        }
        line.Append(']');
        End(line);
    }

    private static string Tags(UnitController u)
    {
        string tags = "";
        var w = u.GetComponent<WorkerAbility>();
        if (w != null)
            tags = w.currentState == WorkerState.Repairing ? "repair" : w.currentState == WorkerState.Building ? "build" :
                   w.currentState == WorkerState.Idle || w.currentState == WorkerState.Attack ? "idle" :
                   w.targetResourceType == ResourceType.Oil ? "oil" : "iron";
        if (u.IsBurning) tags += " burn";
        if (u.IsPoisoned) tags += " poison";
        if (u.IsShocked) tags += " shock";
        if (u.isStunned) tags += " stun";
        if (u.isSleeping) tags += " sleep";
        if (u.isPetrified) tags += " stone";
        if (u.IsSlowed) tags += " slow";
        if (u.isUnhealable) tags += " seal";
        if (u.sheltered) tags += " in";
        if (u.mate) tags += " mate";
        if (u.squadSlot >= 0) tags += " sq" + u.squadSlot;
        if (u.botSquad >= 0) tags += " bot" + u.botSquad;
        return tags.Trim();
    }

    private void Side(StringBuilder line, int side)
    {
        string tag = side == 0 ? "Player" : "Enemy";
        int iron = 0, oil = 0;
        if (side == 0 && ResourceManager.I != null) { iron = ResourceManager.I.currentIron; oil = ResourceManager.I.currentOil; }
        if (side == 1 && EnemyResourceManager.I != null) { iron = EnemyResourceManager.I.currentIron; oil = EnemyResourceManager.I.currentOil; }
        var stats = MatchStats.Sides[side];
        var bot = side == 0 ? FindFirstObjectByType<PlayerBot>() : null;
        bool botRun = side == 0 ? bot != null && bot.autoPlay : !Versus.RivalHuman;
        line.Append("{\"control\":").Append(Text(botRun ? "bot" : "human"));
        if (botRun) line.Append(",\"plan\":").Append(Text(side == 0 ? StrategyDirector.PlayerPlanName : StrategyDirector.EnemyPlanName));
        line.Append(",\"iron\":").Append(iron).Append(",\"oil\":").Append(oil)
            .Append(",\"gotIron\":").Append(stats.iron).Append(",\"gotOil\":").Append(stats.oil)
            .Append(",\"pop\":").Append(SpawnManager.I.UsedPopulation(tag)).Append(",\"cap\":").Append(SpawnManager.I.PopulationCap(tag))
            .Append(",\"power\":").Append(Num(stats.powerNow)).Append(",\"queue\":[");
        var orderList = SpawnManager.I.Orders(tag);
        for (int i = 0; i < orderList.Count; i++) line.Append(i > 0 ? "," : "").Append(Text(orderList[i].data.unitName));
        line.Append("],\"research\":[");
        bool first = true;
        if (UpgradeManager.I != null && UpgradeManager.I.allUpgrades != null)
            foreach (var up in UpgradeManager.I.allUpgrades)
                if (up != null && UpgradeManager.I.IsUnlocked(up, tag)) { line.Append(first ? "" : ",").Append(Text(up.upgradeName)); first = false; }
        line.Append(']');
        var mate = TeamMate.Of(tag);
        if (mate != null) line.Append(",\"mate\":{\"iron\":").Append(mate.iron).Append(",\"oil\":").Append(mate.oil).Append(",\"plan\":").Append(Text(mate.PlanName)).Append('}');
        line.Append('}');
    }

    private void Save(bool over)
    {
        if (!recording || saved) return;
        saved = true;
        if (now < (Lab.Active ? 2f : 10f)) return; // 시작하자마자 나간 판은 버린다
        if (over && GameManager.I != null)
        {
            Notes();
            State();
            var line = Start("end");
            line.Append(",\"winner\":").Append(GameManager.I.PlayerWon ? 0 : 1).Append(",\"total\":[");
            for (int i = 0; i < 2; i++)
            {
                var s = MatchStats.Sides[i];
                line.Append(i > 0 ? "," : "").Append("{\"iron\":").Append(s.iron).Append(",\"oil\":").Append(s.oil).Append(",\"army\":").Append(s.army)
                    .Append(",\"workers\":").Append(s.workers).Append(",\"lostArmy\":").Append(s.lostArmy).Append(",\"lostWorkers\":").Append(s.lostWorkers)
                    .Append(",\"kills\":").Append(s.kills).Append(",\"damage\":").Append(Num(s.damage)).Append(",\"outposts\":").Append(s.outpostsBuilt)
                    .Append(",\"outpostsLost\":").Append(s.outpostsLost).Append(",\"peakArmy\":").Append(s.peakArmy).Append(",\"repaired\":").Append(Num(s.repaired))
                    .Append(",\"centerSeconds\":").Append(Num(s.centerSeconds)).Append(",\"armyEvery10s\":[").Append(string.Join(",", s.history)).Append("]}");
            }
            line.Append(']');
            End(line);
        }
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, $"match_{DateTime.Now:yyyyMMdd_HHmmss}.jsonl");
            File.WriteAllText(path, log.ToString());
            LastPath = path;
            var files = Directory.GetFiles(Folder, "match_*.jsonl");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length - KEEP; i++) File.Delete(files[i]);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("상세 기록 저장 실패: " + e.Message); }
        log.Length = 0;
    }

    private StringBuilder Start(string kind) => new StringBuilder("{\"k\":\"").Append(kind).Append("\",\"t\":").Append(Num(now));
    private void End(StringBuilder line) => log.Append(line.ToString()).Append("}\n");

    private static string Num(float value) => float.IsNaN(value) || float.IsInfinity(value) ? "0" : Math.Round(value, 1).ToString(CultureInfo.InvariantCulture);
    private static string Flag(bool value) => value ? "1" : "0";
    private static string Text(string value) => "\"" + (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "") + "\"";
}
