using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 원정: 갈림길에서 전장을 고르고, 전리품과 페널티를 쌓으며 여섯 판을 간다.
// 여기의 이점과 불리함은 원정에만 걸린다. BOT의 지능과 조작은 보통 경기와 같다.
public static class Expedition
{
    public static bool Active => Modes.Active && Modes.Current == Modes.Kind.Expedition;

    public enum Field { Duel, Raid, Siege, Center, Escort }
    public static readonly string[] FieldNames = { "결전", "급습", "농성", "쟁탈", "호위" };
    public static readonly string[] Goals =
    {
        "적 왕성 파괴", "12분 안에 왕성 파괴. 적은 길목 건물을 갖고 시작", "10분 버티기. 적 증원이 점점 커짐",
        "중앙 거점을 3분 지키거나 왕성 파괴", "내 군주를 살리며 10분 버티기",
    };
    public static readonly string[] TraitNames = { "비행 편대", "요새", "물량", "확장" };
    private static readonly string[] Generals = { "매눈 세라", "돌벽 바르드", "북소리 가론", "땅꾼 모르" };

    public struct Entry
    {
        public readonly string name, text;
        public Entry(string name, string text) { this.name = name; this.text = text; }
    }

    public static readonly Entry[] Loots =
    {
        new Entry("감시병", "경기 내내 감시탑 자리가 보임"),
        new Entry("선발대", "병사 5기를 데리고 시작"),
        new Entry("활터", "원거리 생산 25% 빠름, 근접 10% 느림"),
        new Entry("대장간", "근접 생산 25% 빠름, 원거리 10% 느림"),
        new Entry("목수", "왕성 앞에 길목 건물을 지어 두고 시작"),
        new Entry("숙련 일꾼", "채취량 10% 증가"),
        new Entry("보수", "왕성의 상처가 낫고 체력 10% 증가"),
        new Entry("큰 깃발", "인구 5 증가"),
        new Entry("군주의 깃발", "전설: 내 군주가 모든 판에 함께 싸움"), // 적 군주 사냥의 보상
    };
    public const int WATCH = 0, VANGUARD = 1, ARCHERY = 2, SMITHY = 3, CARPENTER = 4, SKILLED = 5, REPAIR = 6, BANNER = 7, LORD = 8;

    public static readonly Entry[] Penalties =
    {
        new Entry("지친 일꾼", "채취량 5% 감소"),
        new Entry("늦은 보급", "병력 생산 시간 5% 증가"),
        new Entry("탈영", "인구 3 감소"),
        new Entry("금 간 성벽", "왕성 체력 7% 감소"),
        new Entry("밀린 외상", "시작 철 100 감소"),
        new Entry("흐린 눈", "처음 2분 동안 시야 감소"),
    };
    public const int TIRED = 0, LATE = 1, DESERT = 2, CRACKED = 3, DEBT = 4, DIM = 5, MAX_PENALTIES = 5;

    public static readonly Entry[] Events =
    {
        new Entry("군주의 친정", "내 군주가 직접 나옵니다. 쓰러지면 전리품 하나를 잃습니다. 살려서 이기면 전리품 둘을 더 고릅니다."),
        new Entry("적 군주 사냥", "적 군주가 전선을 옮겨 다닙니다. 8분 안에 잡고 이기면 전설 전리품 '군주의 깃발'을 얻습니다."),
        new Entry("칠흑의 밤", "시야가 크게 줄고 감시탑이 큰 눈이 됩니다. 이기면 전리품 하나를 더 고릅니다."),
        new Entry("배신하는 용병단", "강한 용병과 시작하지만 6분에 적으로 돌아섭니다. 그 전에 앞장세워 소모하세요. 이기면 전리품 둘을 더 고릅니다."),
    };
    public const int CAMPAIGN = 0, HUNT = 1, NIGHT = 2, MERCENARY = 3;

    // ── 저장 ─────────────────────────────
    private static int Get(string key, int none = 0) => PlayerPrefs.GetInt("lt.exp." + key, none);
    private static void Set(string key, int value) => PlayerPrefs.SetInt("lt.exp." + key, value);

    private static List<int> List(string key) =>
        PlayerPrefs.GetString("lt.exp." + key, "").Split(',').Where(s => s.Length > 0).Select(int.Parse).ToList();
    private static void Save(string key, List<int> list) => PlayerPrefs.SetString("lt.exp." + key, string.Join(",", list));

    public static List<int> Loot => List("loot");
    public static List<int> Penalty => List("pen");
    public static List<int> Offer => List("offer");
    public static bool Has(int loot) => Active && Loot.Contains(loot);
    private static bool Suffers(int penalty) => Active && Penalty.Contains(penalty);
    public static int Picks => Offer.Count > 0 ? Get("picks") : 0;   // 더 고를 전리품 수
    public static int Offered => Get("event", -1);                   // 받을지 고를 이벤트
    public static int Event => Get("run", -1);                       // 다음 판에 걸린 이벤트
    public static float Wound => Get("wound") / 100f; // 저장은 백분율

    public static void Reset()
    {
        Set("seed", Random.Range(1, int.MaxValue));
        foreach (var key in new[] { "loot", "pen", "offer" }) PlayerPrefs.DeleteKey("lt.exp." + key);
        foreach (var key in new[] { "picks", "event", "run", "pick", "wound" }) PlayerPrefs.DeleteKey("lt.exp." + key);
        for (int i = 0; i < Modes.STAGES; i++)
        {
            PlayerPrefs.DeleteKey("lt.exp.field" + i);
            PlayerPrefs.DeleteKey("lt.exp.paid" + i);
        }
    }

    // ── 갈림길 ─────────────────────────────
    public struct Node
    {
        public Field field;
        public Trait trait;
        public bool hard;
        public string General => Generals[(int)trait];
    }
    public enum Trait { Air, Fort, Swarm, Expand }

    public static int Ways(int step) => step == 0 || step == Modes.STAGES - 1 ? 1 : 2;
    public static int Pick => Ways(Modes.Step) == 1 ? 0 : Mathf.Clamp(Get("pick"), 0, 1);
    public static void Choose(int pick) { Set("pick", pick); PlayerPrefs.Save(); }

    public static Node At(int step, int pick)
    {
        int seed = Get("seed", 1);
        var node = new Node { trait = (Trait)new System.Random(seed ^ (step * 31 + pick * 7 + 1)).Next(4), hard = pick == 1 };
        if (Ways(step) == 1) return node;
        int stored = Get("field" + step, -1);
        if (step < Modes.Step && stored >= 0) { node.field = (Field)stored; return node; }
        // 지나온 전장은 다시 나오지 않는다.
        var random = new System.Random(seed);
        var left = new[] { Field.Raid, Field.Siege, Field.Center, Field.Escort }.OrderBy(f => random.Next()).ToList();
        for (int i = 1; i < step; i++) left.Remove((Field)Get("field" + i, -1));
        node.field = left.Count > 0 ? left[(step + pick) % left.Count] : Field.Raid;
        return node;
    }

    public static Node Now => At(Modes.Stage, Ways(Modes.Stage) == 1 ? 0 : Mathf.Clamp(Get("pick"), 0, 1));

    // 판을 시작할 때: 고른 전장을 적어 두고, 험한 길이면 페널티를 한 번 안는다.
    public static void Depart()
    {
        int step = Modes.Step;
        var node = At(step, Pick);
        Set("field" + step, (int)node.field);
        if (node.hard && Get("paid" + step) == 0)
        {
            Set("paid" + step, 1);
            AddPenalty();
        }
    }

    public static void AddPenalty()
    {
        var mine = Penalty;
        if (mine.Count >= MAX_PENALTIES) return;
        var left = Enumerable.Range(0, Penalties.Length).Where(i => !mine.Contains(i)).ToList();
        mine.Add(left[Random.Range(0, left.Count)]);
        Save("pen", mine);
    }

    // ── 전리품과 이벤트 ─────────────────────────
    private static void Roll()
    {
        var mine = Loot;
        var left = Enumerable.Range(0, Loots.Length).Where(i => i != LORD && !mine.Contains(i)).OrderBy(i => Random.value).Take(3).ToList();
        Save("offer", left);
        if (left.Count == 0) Set("picks", 0);
    }

    private static void Add(int loot)
    {
        var mine = Loot;
        if (!mine.Contains(loot)) mine.Add(loot);
        Save("loot", mine);
        if (loot == REPAIR) Set("wound", 0);
    }

    public static void Take(int loot)
    {
        if (Picks <= 0 || !Offer.Contains(loot)) return;
        Add(loot);
        Set("picks", Picks - 1);
        if (Get("picks") > 0) Roll(); else PlayerPrefs.DeleteKey("lt.exp.offer");
        PlayerPrefs.Save();
    }

    public static void Answer(bool accept)
    {
        if (accept) Set("run", Offered);
        PlayerPrefs.DeleteKey("lt.exp.event");
        PlayerPrefs.Save();
    }

    // 판이 끝난 뒤. step은 방금 치른 차례
    public static void Settle(bool won, int step)
    {
        int run = Event;
        bool fell = fallen || Gone(monarch);
        if (run == CAMPAIGN && fell)
        {
            var mine = Loot;
            if (mine.Count > 0) mine.RemoveAt(Random.Range(0, mine.Count));
            Save("loot", mine);
        }
        if (!won) { AddPenalty(); return; } // 재도전은 페널티 하나를 안고 간다. 이벤트는 그대로다.

        var castle = Castle();
        if (castle != null && castle.maxHP > 0f)
            Set("wound", Mathf.Min(30, Get("wound") + Mathf.RoundToInt((1f - Mathf.Clamp01(castle.currentHP / castle.maxHP)) * 25f)));

        int picks = At(step, Mathf.Clamp(Get("pick"), 0, Ways(step) - 1)).hard ? 2 : 1;
        if (run == CAMPAIGN && !fell) picks += 2;
        if (run == NIGHT) picks += 1;
        if (run == MERCENARY) picks += 2;
        if (run == HUNT) { if (hunted) Add(LORD); else AddPenalty(); }
        PlayerPrefs.DeleteKey("lt.exp.run");
        PlayerPrefs.DeleteKey("lt.exp.pick");
        Set("picks", picks);
        Roll();
        if (step + 1 < Modes.STAGES - 1 && Random.value < 0.65f)
        {
            var events = Enumerable.Range(0, Events.Length).Where(i => i != HUNT || !Loot.Contains(LORD)).ToList();
            Set("event", events[Random.Range(0, events.Count)]);
        }
    }

    // ── 경기에 거는 값 ─────────────────────────
    public static float Gather => !Active ? 1f : (Has(SKILLED) ? 1.1f : 1f) * (Suffers(TIRED) ? 0.95f : 1f);
    private static float carry;
    public static int Gathered(int load)
    {
        float amount = load * Gather + carry;
        int whole = Mathf.FloorToInt(amount + 0.001f);
        carry = amount - whole;
        return whole;
    }

    public static float BuildScale(UnitData data)
    {
        if (!Active || UnitKinds.IsWorker(data.type)) return 1f;
        float scale = Suffers(LATE) ? 1.05f : 1f;
        if (Has(ARCHERY)) scale *= data.isRangedUnit ? 0.75f : 1.1f;
        if (Has(SMITHY)) scale *= data.isRangedUnit ? 1.1f : 0.75f;
        return scale;
    }

    public static float BotBuildScale => Active && Now.trait == Trait.Swarm ? 0.85f : 1f;
    public static int Population => !Active ? 0 : (Has(BANNER) ? 5 : 0) - (Suffers(DESERT) ? 3 : 0);

    public static float SightScale(string team)
    {
        if (!Active || team != "Player") return 1f;
        float scale = Event == NIGHT ? 0.6f : 1f;
        if (Suffers(DIM) && played < 120f) scale *= 0.75f;
        return scale;
    }

    // 적 장수가 쓰는 전략: 특기에 가장 가까운 것
    public static int EnemyPlan
    {
        get
        {
            var race = (UnitRace)Modes.EnemyRace;
            var plans = StrategyBook.Of(race);
            var trait = Now.trait;
            var order = Enumerable.Range(0, plans.Length).OrderByDescending(i => Score(plans[i], trait)).Take(3).ToList();
            return order[new System.Random(Get("seed", 1) + Modes.Stage).Next(order.Count)];
        }
    }

    private static float Score(StrategyBook.Plan plan, Trait trait)
    {
        if (trait == Trait.Expand) return plan.expand + plan.workers;
        if (trait == Trait.Fort) return plan.finisher == "말려 죽이기" || plan.finisher == "조이기" ? 1f : 0f;
        if (trait == Trait.Swarm) return plan.finisher == "속결" ? 1f : 0f;
        float air = 0f, all = 0f;
        foreach (var phase in plan.phases)
            foreach (var entry in StrategyBook.Parse(phase.mix))
            {
                var data = SpawnManager.I != null ? SpawnManager.I.GetUnitDataByType(entry.Key) : null;
                all += entry.Value;
                if (data != null && data.isFlyingUnit) air += entry.Value;
            }
        return all > 0f ? air / all : 0f;
    }

    // ── 경기 진행 ─────────────────────────────
    private const float RAID_SECONDS = 720f, HOLD_SECONDS = 600f, CENTER_SECONDS = 180f, WAVE_SECONDS = 120f;
    private const float HUNT_SECONDS = 480f, BETRAY_SECONDS = 360f, ROAM_SECONDS = 40f;

    private static float played, held, roamAt;
    private static int holder, waves, mention;
    private static bool hunted, betrayed, fallen;

    // 쓰러진 유닛은 다른 유닛으로 다시 쓰이므로 군주 표시가 남았는지도 본다.
    private static bool Gone(UnitController lord) => lord != null && (lord.isDead || !lord.monarch);
    private static UnitController monarch, prey;
    private static readonly List<(UnitController unit, int life)> mercenaries = new List<(UnitController, int)>();

    public static void Begin()
    {
        played = held = roamAt = carry = 0f;
        holder = waves = 0;
        mention = 0;
        hunted = betrayed = fallen = false;
        monarch = prey = null;
        mercenaries.Clear();

        var node = Now;
        var game = GameManager.I;
        int run = Event;

        var castle = Castle();
        if (castle != null)
        {
            float scale = (1f - Wound) * (Suffers(CRACKED) ? 0.93f : 1f) * (Has(REPAIR) ? 1.1f : 1f);
            castle.maxHP *= scale;
            castle.currentHP = castle.maxHP;
        }
        if (Suffers(DEBT) && ResourceManager.I != null) ResourceManager.I.SpendResource(Mathf.Min(100, ResourceManager.I.currentIron), 0);

        if (node.field == Field.Escort || run == CAMPAIGN || Has(LORD))
        {
            monarch = Lord(game.playerRace, "Player");
            // 호위의 군주는 왕성 앞을 지킨다. 전군 명령에 끌려 나가지 않는다.
            if (monarch != null && node.field == Field.Escort && castle != null)
            {
                monarch.roaming = true;
                monarch.roamPoint = castle.transform.position + Vector3.up * 2f;
            }
        }
        if (Modes.Stage == Modes.STAGES - 1) Lord(game.enemyRace, "Enemy");
        if (Has(VANGUARD)) for (int i = 0; i < 5; i++) Grant(Soldier(game.playerRace, i % 2 == 1), "Player", i);
        if (Has(CARPENTER)) Works("Player", game.playerRace, -LaneMap.END);
        if (node.field == Field.Raid || node.trait == Trait.Fort) Works("Enemy", game.enemyRace, LaneMap.END);
        if (node.trait == Trait.Expand && EnemyResourceManager.I != null) EnemyResourceManager.I.AddResource(300, 0);
        if (run == HUNT)
        {
            prey = Lord(game.enemyRace, "Enemy");
            if (prey != null) prey.roaming = true;
        }
        if (run == MERCENARY)
        {
            var race = game.playerRace;
            var type = race == UnitRace.Demonic ? UnitType.Gluttony : race == UnitRace.Angelic ? UnitType.Seraph : UnitType.Cavalry;
            int count = race == UnitRace.Angelic ? 3 : 5;
            for (int i = 0; i < count; i++)
                if (Grant(type, "Player", i) is { } hired) mercenaries.Add((hired, hired.Life));
        }
        Toast($"{FieldNames[(int)node.field]} · {node.General}({TraitNames[(int)node.trait]}): {Goals[(int)node.field]}");
    }

    public static void Tick(float passed)
    {
        var game = GameManager.I;
        var node = Now;
        played += passed;
        if (Gone(monarch)) { fallen = true; monarch = null; if (node.field != Field.Escort) Toast("내 군주가 쓰러졌습니다"); }

        if (node.field == Field.Raid)
        {
            Remind(RAID_SECONDS - played, "제한 시간");
            if (played >= RAID_SECONDS) { game.OnGameEnd(false); return; }
        }
        if (node.field == Field.Siege || node.field == Field.Escort)
        {
            if (node.field == Field.Escort && fallen) { game.OnGameEnd(false); return; }
            Remind(HOLD_SECONDS - played, "버티기");
            if (waves < 4 && played >= WAVE_SECONDS * (waves + 1)) Wave(++waves);
            if (played >= HOLD_SECONDS) { game.OnGameEnd(true); return; }
        }
        if (node.field == Field.Center) Hold(passed);

        if (prey != null && !hunted)
        {
            if (Gone(prey))
            {
                if (played <= HUNT_SECONDS) { hunted = true; Toast("적 군주를 잡았습니다. 이기면 '군주의 깃발'을 얻습니다"); }
                prey = null;
            }
            else if (played >= roamAt)
            {
                roamAt = played + ROAM_SECONDS;
                // 적 쪽 절반의 거점 자리를 돌아다닌다.
                int lane = Random.value < 0.5f ? LaneMap.LEFT : LaneMap.RIGHT;
                prey.roamPoint = ArmySquads.Point(lane, Random.Range(1, 3), "Enemy");
            }
        }
        if (!betrayed && mercenaries.Count > 0 && played >= BETRAY_SECONDS) Betray();
        else if (!betrayed && mercenaries.Count > 0 && mention == 0 && played >= BETRAY_SECONDS - 60f) { mention = 1; Toast("용병들이 1분 뒤 돌아섭니다"); }
    }

    // 용병은 살아남은 수만큼 그 자리에서 적이 된다.
    private static void Betray()
    {
        betrayed = true;
        int turned = 0;
        foreach (var (u, life) in mercenaries)
        {
            if (u == null || u.Life != life || u.isDead || !u.gameObject.activeInHierarchy || !u.CompareTag("Player")) continue;
            var type = u.unitType;
            var at = u.transform.position;
            u.TakeDamage(99999f, true);
            var enemy = Grant(type, "Enemy", 0);
            if (enemy != null) { enemy.transform.position = at; turned++; }
        }
        mercenaries.Clear();
        if (turned > 0) Toast($"용병 {turned}기가 적으로 돌아섰습니다!");
    }

    private static void Wave(int wave)
    {
        var race = GameManager.I.enemyRace;
        var castle = Castle();
        for (int i = 0; i < wave + 1; i++)
        {
            var unit = Grant(Soldier(race, i % 2 == 1), "Enemy", i);
            if (unit != null && castle != null) unit.SetStateToAttackMove(castle.transform.position);
        }
        Toast($"적 증원 {wave + 1}기가 몰려옵니다");
    }

    private static void Hold(float passed)
    {
        bool mine = false, theirs = false;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.isConstructed && ConstructionManager.IsCenter(b.transform.position))
            {
                if (b.CompareTag("Player")) mine = true; else theirs = true;
            }
        int side = mine && !theirs ? 1 : theirs && !mine ? -1 : 0;
        if (side != holder)
        {
            holder = side;
            held = 0f;
            if (side != 0) Toast(side > 0 ? "중앙 점령! 3분 지키면 승리합니다" : "적이 중앙을 점령했습니다. 3분 안에 빼앗으세요");
        }
        if (side == 0) return;
        held += passed;
        if (held >= CENTER_SECONDS) GameManager.I.OnGameEnd(side > 0);
    }

    // 화면 위쪽의 한 줄
    public static string Line
    {
        get
        {
            var node = Now;
            string head = $"원정 {Modes.Stage + 1}/{Modes.STAGES} {FieldNames[(int)node.field]}   ";
            if (node.field == Field.Raid) return head + "남은 시간 " + Clock(RAID_SECONDS - played);
            if (node.field == Field.Siege || node.field == Field.Escort) return head + "남은 시간 " + Clock(HOLD_SECONDS - played);
            if (node.field == Field.Center && holder != 0) return head + (holder > 0 ? "중앙 승리까지 " : "적의 중앙 승리까지 ") + Clock(CENTER_SECONDS - held);
            return head + $"{node.General}({TraitNames[(int)node.trait]})";
        }
    }

    private static string Clock(float seconds)
    {
        int left = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return $"{left / 60}:{left % 60:00}";
    }

    private static float reminded;
    private static void Remind(float left, string what)
    {
        float mark = left <= 60f ? 60f : left <= 300f ? 300f : 0f;
        if (mark <= 0f) { reminded = 0f; return; }
        if (mark == reminded) return;
        reminded = mark;
        Toast($"{what} {mark / 60f:0}분 남음");
    }

    private static BaseController Castle() =>
        BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag("Player"));

    private static UnitType Soldier(UnitRace race, bool ranged) =>
        race == UnitRace.Humanic ? (ranged ? UnitType.Archer : UnitType.Swordsman)
        : race == UnitRace.Demonic ? (ranged ? UnitType.Harpooner : UnitType.Corpse)
        : ranged ? UnitType.Radiant : UnitType.Warden;

    // 인구와 값이 들지 않는 병력
    private static UnitController Grant(UnitType type, string team, int place)
    {
        var unit = SpawnManager.I.Grant(SpawnManager.I.GetUnitDataByType(type), team, place);
        if (unit != null) unit.bonus = true;
        return unit;
    }

    private static UnitController Lord(UnitRace race, string team)
    {
        var lord = SpawnManager.I.Grant(Protect.MonarchData(race), team, 0);
        if (lord != null) { lord.monarch = true; lord.Enlarge(1.6f); }
        return lord;
    }

    // 왕성에서 가까운 길목에 그 종족의 건물을 지어 둔다.
    private static void Works(string team, UnitRace race, float end)
    {
        foreach (var seg in RoadWorks.Segments)
            if (Mathf.Approximately(seg.b.y, end) || Mathf.Approximately(seg.a.y, end))
                RoadWorks.Grant(team, seg, RoadWorks.DataOf(race));
    }

    private static void Toast(string text) { if (UIManager.I != null) UIManager.I.ShowToast(text); }
}
