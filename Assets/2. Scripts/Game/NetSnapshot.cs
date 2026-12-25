using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;

// 전장의 모습을 글 한 줄로 묶고 푼다. 매번 전부를 담으므로 하나를 놓쳐도, 중간에 들어와도 다음 것으로 맞는다.
// 상대에게는 편을 뒤바꾸고(앞뒤도 뒤집고) 안개에 가려 안 보이는 것을 뺀다. 관전자에게는 있는 그대로 모두 보낸다.
public static class NetSnapshot
{
    public const float EVERY = 0.1f; // 상대에게 보내는 간격. 관전자는 그 두 배
    private const int NOTHING = 255;

    // 마지막으로 보낸 뒤 쓰러진 유닛. 0 = 관전자에게, 1~3 = 그 자리의 사람에게 보낼 것
    private static readonly List<int>[] fallen = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

    public static bool Recording; // 다시 보기를 담는 중(Game/Replay.cs)

    public static void Reset()
    {
        Recording = false;
        foreach (var list in fallen) list.Clear();
        UnitController.OnDied -= Note;
        UnitController.OnDied += Note;
    }

    private static void Note(UnitController u)
    {
        if (!Versus.Hosting && !Recording || u == null) return;
        foreach (var list in fallen) if (list.Count < 500) list.Add(u.netId);
    }

    private static string Pack(Action<BinaryWriter> fill)
    {
        using (var memory = new MemoryStream())
        {
            using (var squeeze = new DeflateStream(memory, System.IO.Compression.CompressionLevel.Fastest, true))
            using (var w = new BinaryWriter(squeeze)) fill(w);
            return Convert.ToBase64String(memory.GetBuffer(), 0, (int)memory.Length);
        }
    }

    private static bool Unpack(string code, Action<BinaryReader> read)
    {
        try
        {
            using (var memory = new MemoryStream(Convert.FromBase64String(code)))
            using (var open = new DeflateStream(memory, CompressionMode.Decompress))
            using (var r = new BinaryReader(open)) read(r);
            return true;
        }
        catch (FormatException) { return false; }
        catch (IOException) { return false; }
        catch (InvalidDataException) { return false; }
    }

    private static void Tenth(BinaryWriter w, float v) => w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(v * 10f), 0, 65535));
    private static float Tenth(BinaryReader r) => r.ReadUInt16() * 0.1f;
    private static void Place(BinaryWriter w, float v) => w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), -32000, 32000));
    private static float Place(BinaryReader r) => r.ReadInt16() * 0.01f;
    // 방향을 256으로 나눠 담는다. 위아래를 뒤집으면 각도는 180에서 뺀 것이 된다.
    private static void Turn(BinaryWriter w, Transform at, float flip)
    {
        float angle = at.rotation.eulerAngles.z;
        if (flip < 0f) angle = 180f - angle;
        w.Write((byte)(Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 360f * 256f) & 255));
    }
    private static float Turn(BinaryReader r) => r.ReadByte() / 256f * 360f;
    private static void Code(BinaryWriter w, int v) => w.Write((byte)(v < 0 || v > 254 ? NOTHING : v));
    private static int Code(BinaryReader r) { int v = r.ReadByte(); return v == NOTHING ? -1 : v; }

    // ───────── 묶기 (호스트) ─────────
    public static string Write(bool guest) => Pack(w => Write(w, guest ? "Enemy" : "Player", guest, guest ? 1 : 0));
    // 그 자리의 사람이 보는 모습. 팀원 자리는 Seats.Run 안에서 부른다.
    public static string WriteSeat(int seat) => Pack(w => Write(w, Seats.Team(seat), true, seat));

    // mine: 받는 사람 눈의 "Player". limited: 안개와 편성 가림(관전자는 모두 본다)
    private static void Write(BinaryWriter w, string mine, bool limited, int to)
    {
        float flip = mine == "Enemy" ? -1f : 1f;
        int me = mine == "Enemy" ? 1 : 0;

        w.Write(SpawnManager.I.MatchSeconds);
        int by = Versus.PausedBy;
        Code(w, by < 0 ? -1 : by == me ? 0 : 1);
        w.Write((byte)Mathf.Clamp(Mathf.CeilToInt(Versus.PauseTime), 0, 250));
        w.Write((byte)Mathf.Clamp(Mathf.CeilToInt(Versus.WaitTime), 0, 250));
        w.Write((byte)Versus.PausesLeft[me]);
        w.Write((byte)Versus.PausesLeft[1 - me]);
        w.Write((byte)TeamOut.Bits(mine)); // 거점보다 먼저: 열린 왕성 터에 거점이 놓일 수 있다

        w.Write((byte)(limited ? 1 : 2));
        WriteTeam(w, mine, flip);
        if (!limited) WriteTeam(w, "Enemy", flip);

        // 감시탑
        int Seen(int side) => side == Watchtower.NONE ? -1 : side == me ? 0 : 1;
        Code(w, Seen(Watchtower.Owner[0]));
        Code(w, Seen(Watchtower.Claimant(0)));
        w.Write((byte)Mathf.Clamp(Mathf.RoundToInt(Watchtower.Progress(0) * 200f), 0, 200));

        // 거점
        var bases = BaseController.activeBases.FindAll(b => b != null && !b.IsDestroyed && (!limited || b.CompareTag(mine) || FogOfWar.Knows(me, b)));
        w.Write((byte)bases.Count);
        foreach (var b in bases)
        {
            bool own = !limited || b.CompareTag(mine);
            bool seen = own || FogOfWar.Sees(me, b.transform.position);
            w.Write((byte)NetPlace.Of(b.transform.position, mine));
            int flags = (b.CompareTag(mine) ? 1 : 0) | (b.isConstructed ? 2 : 0) | (seen ? 4 : 0) |
                        (own && LaneHold.IsHeld(b) ? 8 : 0) | (own && b.Sallying ? 16 : 0) | (own ? 32 : 0) | (own && WorkerShelter.Pushed(b) ? 64 : 0) |
                        (b.isOutpost ? 0 : 128);
            w.Write((byte)flags);
            if (!seen) continue;
            w.Write(b.currentHP);
            w.Write(b.currentShield);
            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(b.currentProgress) * 200f));
            w.Write((byte)b.currentTask);
            w.Write(Time.time - b.workerRepairAt < 1.5f);
            w.Write((byte)b.buildingRace);
        }

        // 자원 자리
        var nodes = UnityEngine.Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None);
        w.Write((ushort)nodes.Length);
        foreach (var n in nodes)
        {
            Place(w, n.transform.position.x);
            Place(w, n.transform.position.y * flip);
            w.Write((ushort)Mathf.Clamp(n.currentAmount, 0, 65535));
        }

        // 유닛: 밖에 있는 유닛, 그다음 거점 안에 들어간 유닛
        var units = new List<(UnitController unit, int inside)>();
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && (!limited || u.CompareTag(mine) || FogOfWar.Sees(me, u.transform.position))) units.Add((u, -1));
        foreach (var b in BaseController.activeBases)
            if (b != null && (!limited || b.CompareTag(mine)))
                foreach (var u in b.garrisonedUnits)
                    if (u != null && !u.isDead) units.Add((u, NetPlace.Of(b.transform.position, mine)));
        w.Write((ushort)units.Count);
        foreach (var (u, inside) in units) WriteUnit(w, u, inside, mine, flip, limited);

        // 땅의 용암과 날아가는 검기: 피할 수 있게 상대에게도 보여야 한다
        var props = new List<(Transform at, int id, bool lava)>();
        foreach (var zone in UnityEngine.Object.FindObjectsByType<LavaZoneController>(FindObjectsSortMode.None)) props.Add((zone.transform, zone.id, true));
        foreach (var wave in UnityEngine.Object.FindObjectsByType<ShockwaveProjectile>(FindObjectsSortMode.None)) props.Add((wave.transform, wave.id, false));
        if (limited) props.RemoveAll(p => !FogOfWar.Sees(me, p.at.position));
        w.Write((byte)Mathf.Min(props.Count, 255));
        for (int i = 0; i < props.Count && i < 255; i++)
        {
            var (at, id, lava) = props[i];
            w.Write((ushort)(id * 2 + (lava ? 1 : 0)));
            Place(w, at.position.x);
            Place(w, at.position.y * flip);
            Turn(w, at, flip);
            Tenth(w, Mathf.Abs(at.localScale.x)); // 검기 틀은 배율이 음수다
            Tenth(w, Mathf.Abs(at.localScale.y));
        }

        var list = fallen[to];
        w.Write((ushort)list.Count);
        foreach (int id in list) w.Write((ushort)id);
        list.Clear();
    }

    private static void WriteUnit(BinaryWriter w, UnitController u, int inside, string mine, float flip, bool guest)
    {
        bool own = u.CompareTag(mine);
        w.Write((ushort)u.netId);
        w.Write((ushort)u.unitType);
        var worker = UnitKinds.IsWorker(u.unitType) ? u.GetComponent<WorkerAbility>() : null;
        int flags = (own ? 1 : 0) | (inside >= 0 ? 2 : 0) | (worker != null ? 4 : 0) | (u.roadWork != null ? 8 : 0) | (u.castleHome != null ? 16 : 0) | (u.mate ? 32 : 0);
        w.Write((byte)flags);
        w.Write((ushort)u.Marks);
        Place(w, u.transform.position.x);
        Place(w, u.transform.position.y * flip);
        Turn(w, u.transform, flip);
        Tenth(w, u.currentHP);
        Tenth(w, u.maxHP);
        Tenth(w, u.currentShield);
        Tenth(w, u.maxShield);
        w.Write((byte)Mathf.Clamp(Mathf.RoundToInt(u.transform.localScale.x * 50f), 1, 255));
        Code(w, guest && !own ? -1 : u.squadSlot); // 상대의 편성은 알려 주지 않는다
        w.Write((byte)(u.strikes & 255));
        if (inside >= 0) Code(w, inside);
        if (u.castleHome != null) Code(w, NetPlace.Of(u.castleHome.transform.position, mine));
        if (u.roadWork != null)
        {
            Code(w, NetPlace.Road(RoadWorks.Segments.IndexOf(u.roadWork), mine));
            w.Write(u.WorkAge);
        }
        if (worker != null) worker.WriteNet(w, mine);
    }

    private static void WriteTeam(BinaryWriter w, string team, float flip)
    {
        bool player = team == "Player";
        w.Write(player ? ResourceManager.I.currentIron : EnemyResourceManager.I.currentIron);
        w.Write(player ? ResourceManager.I.currentOil : EnemyResourceManager.I.currentOil);
        var stats = MatchStats.Of(team);
        w.Write(stats.iron);
        w.Write(stats.oil);
        w.Write(player ? SpawnManager.I.playerDefIronCost : SpawnManager.I.enemyDefIronCost);
        w.Write(player ? SpawnManager.I.playerDefOilCost : SpawnManager.I.enemyDefOilCost);

        var orders = SpawnManager.I.Orders(team);
        w.Write((byte)orders.Count);
        foreach (var o in orders) { w.Write((ushort)o.data.type); w.Write(o.total); w.Write(o.remaining); }

        WriteResearch(w, team);

        var command = TacticalCommandManager.Of(team);
        // 혼자 하는 판을 다시 보기로 담을 때 적 편(봇)에는 명령 객체가 없다.
        w.Write((byte)(command != null ? command.currentState : default));
        w.Write((byte)Mathf.Clamp(command != null ? command.currentRallyIndex : 0, 0, 10));
        w.Write((byte)(command != null ? command.currentLane : 0));
        w.Write((byte)(command != null ? (command.watching ? 1 : 0) | (command.retreating ? 2 : 0) : 0));

        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            var slot = ArmySquads.Get(i, team);
            w.Write((byte)slot.order);
            w.Write((byte)slot.lane);
            w.Write((byte)slot.step);
            Code(w, slot.choice);
            w.Write(slot.viaHome);
            Place(w, slot.point.x);
            Place(w, slot.point.y * flip);
            string view = flip < 0f ? "Enemy" : "Player";
            Code(w, slot.target != null ? NetPlace.Of(slot.target.transform.position, view) : -1);
        }
        var rally = ProductionRally.Of(team);
        Code(w, rally.Target != null ? NetPlace.Of(rally.Target.transform.position, flip < 0f ? "Enemy" : "Player") : -1);
        w.Write(rally.AtTower);
        w.Write((byte)(player ? UnitController.PlayerStance : UnitController.RivalStance));
    }

    private static void WriteResearch(BinaryWriter w, string team)
    {
        var all = UpgradeManager.I.allUpgrades;
        var done = new List<int>();
        var busy = new List<int>();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] == null) continue;
            if (UpgradeManager.I.IsUnlocked(all[i], team)) done.Add(i);
            else if (UpgradeManager.I.IsResearching(all[i], team)) busy.Add(i);
        }
        w.Write((byte)done.Count);
        foreach (int i in done) w.Write((ushort)i);
        w.Write((byte)busy.Count);
        foreach (int i in busy) { w.Write((ushort)i); w.Write(UpgradeManager.I.ResearchRemaining(all[i], team)); }
    }

    // ───────── 풀기 (상대, 관전자) ─────────
    public static bool Read(string code, bool guest) => Unpack(code, r => Read(r, guest));

    private static void Read(BinaryReader r, bool guest)
    {
        NetMirror.Clock(r.ReadSingle());
        int by = Code(r);
        float pause = r.ReadByte(), wait = r.ReadByte();
        Versus.Mirror(by, pause, wait, r.ReadByte(), r.ReadByte());
        TeamOut.Mirror(r.ReadByte());

        int teams = r.ReadByte();
        var squads = new Action[2]; // 분대와 집결지는 거점을 먼저 놓은 뒤에 가리킨다
        for (int t = 0; t < teams && t < 2; t++) squads[t] = ReadTeam(r, t == 0 ? "Player" : "Enemy");

        Watchtower.Mirror(Code(r), Code(r), r.ReadByte() / 200f);

        int bases = r.ReadByte();
        var standing = new HashSet<int>();
        for (int i = 0; i < bases; i++)
        {
            int place = r.ReadByte(), flags = r.ReadByte();
            standing.Add(place);
            string team = (flags & 1) != 0 ? "Player" : "Enemy";
            var b = NetMirror.Base(place, team, (flags & 128) != 0);
            bool seen = (flags & 4) != 0;
            float hp = 0f, shield = 0f, progress = 0f;
            int task = 0;
            bool mended = false;
            int race = -1;
            if (seen) { hp = r.ReadSingle(); shield = r.ReadSingle(); progress = r.ReadByte() / 200f; task = r.ReadByte(); mended = r.ReadBoolean(); race = r.ReadByte(); }
            if (b == null) continue;
            if (race >= 0 && race <= 2 && (int)b.buildingRace != race) ConstructionManager.I.Reskin(b, (UnitRace)race);
            b.Mirror((flags & 2) != 0, seen, hp, shield, progress, (BaseTask)task, mended, (flags & 16) != 0);
            if ((flags & 32) == 0) continue;
            LaneHold.Set(b, (flags & 8) != 0);
        }
        NetMirror.Fallen(standing);
        foreach (var point in squads) point?.Invoke();

        int nodes = r.ReadUInt16();
        var left = new List<Vector3>(nodes);
        for (int i = 0; i < nodes; i++) left.Add(new Vector3(Place(r), Place(r), r.ReadUInt16()));
        NetMirror.Nodes(left);

        int units = r.ReadUInt16();
        NetMirror.BeginUnits();
        for (int i = 0; i < units; i++) ReadUnit(r);
        NetMirror.BeginProps();
        for (int i = r.ReadByte(); i > 0; i--)
        {
            int id = r.ReadUInt16();
            NetMirror.Prop(id, (id & 1) != 0, new Vector3(Place(r), Place(r), 0f), Turn(r), new Vector3(Tenth(r), Tenth(r), 1f));
        }
        NetMirror.EndProps();

        var gone = new HashSet<int>();
        int dead = r.ReadUInt16();
        for (int i = 0; i < dead; i++) gone.Add(r.ReadUInt16());
        NetMirror.EndUnits(gone);
    }

    private static void ReadUnit(BinaryReader r)
    {
        int id = r.ReadUInt16();
        var type = (UnitType)r.ReadUInt16();
        int flags = r.ReadByte();
        var marks = (UnitController.Mark)r.ReadUInt16();
        var at = new Vector3(Place(r), Place(r), 0f);
        float angle = Turn(r);
        float hp = Tenth(r), top = Tenth(r), shield = Tenth(r), topShield = Tenth(r);
        float size = r.ReadByte() / 50f;
        int slot = Code(r), strikes = r.ReadByte();
        int inside = (flags & 2) != 0 ? Code(r) : -1;
        int castle = (flags & 16) != 0 ? Code(r) : -1;
        int road = -1;
        float age = 0f;
        if ((flags & 8) != 0) { road = Code(r); age = r.ReadSingle(); }

        var u = NetMirror.Unit(id, type, (flags & 1) != 0 ? "Player" : "Enemy", at, angle, inside);
        if (u != null)
        {
            u.mate = (flags & 32) != 0; // 아군 BOT의 병력은 내 인구·분대·일꾼에 세지 않는다
            u.Mirror(marks, hp, top, shield, topShield, size, slot, strikes);
            u.castleHome = castle >= 0 ? NetPlace.Base(castle) : null;
            if (road >= 0 && road < RoadWorks.Segments.Count) u.MirrorWork(RoadWorks.Segments[road], age);
        }
        if ((flags & 4) != 0) WorkerAbility.ReadNet(r, u != null ? u.GetComponent<WorkerAbility>() : null);
    }

    private static Action ReadTeam(BinaryReader r, string team)
    {
        bool player = team == "Player";
        int iron = r.ReadInt32(), oil = r.ReadInt32();
        if (player) ResourceManager.I.Mirror(iron, oil);
        else EnemyResourceManager.I.Mirror(iron, oil);
        var stats = MatchStats.Of(team);
        stats.iron = r.ReadInt32();
        stats.oil = r.ReadInt32();
        SpawnManager.I.MirrorDefense(team, r.ReadInt32(), r.ReadInt32());

        int orders = r.ReadByte();
        var queue = new List<(UnitType, float, float)>(orders);
        for (int i = 0; i < orders; i++) queue.Add(((UnitType)r.ReadUInt16(), r.ReadSingle(), r.ReadSingle()));
        SpawnManager.I.MirrorOrders(team, queue);
        ReadResearch(r, team, Versus.Received);

        var state = (TacticalState)r.ReadByte();
        int index = r.ReadByte(), lane = Mathf.Clamp((int)r.ReadByte(), 0, 1), mode = r.ReadByte();
        if (player && TacticalCommandManager.I != null) TacticalCommandManager.I.Mirror(state, index, lane, (mode & 1) != 0, (mode & 2) != 0);

        var targets = new int[ArmySquads.COUNT];
        for (int i = 0; i < ArmySquads.COUNT; i++)
        {
            var slot = ArmySquads.Get(i, team);
            slot.order = (ArmySquads.Order)r.ReadByte();
            slot.lane = r.ReadByte();
            slot.step = r.ReadByte();
            slot.choice = Code(r);
            slot.viaHome = r.ReadBoolean();
            slot.point = new Vector3(Place(r), Place(r), 0f);
            targets[i] = Code(r);
        }
        int rally = Code(r);
        bool tower = r.ReadBoolean();
        var stance = (Stance)r.ReadByte();
        if (player) UnitController.PlayerStance = stance; else UnitController.RivalStance = stance;
        return () =>
        {
            for (int i = 0; i < ArmySquads.COUNT; i++) ArmySquads.Get(i, team).target = targets[i] >= 0 ? NetPlace.Base(targets[i]) : null;
            ProductionRally.Of(team).Mirror(rally >= 0 ? NetPlace.Base(rally) : null, tower);
        };
    }

    private static void ReadResearch(BinaryReader r, string team, bool announce)
    {
        var done = new List<int>();
        var busy = new List<(int, float)>();
        for (int n = r.ReadByte(); n > 0; n--) done.Add(r.ReadUInt16());
        for (int n = r.ReadByte(); n > 0; n--) busy.Add((r.ReadUInt16(), r.ReadSingle()));
        UpgradeManager.I.Mirror(team, done, busy, announce);
    }

    // ───────── 결과 ─────────
    public static string WriteStats() => Pack(w =>
    {
        for (int t = 0; t < 2; t++)
        {
            var s = MatchStats.Sides[t];
            foreach (int v in new[] { s.iron, s.oil, s.army, s.workers, s.lostArmy, s.lostWorkers, s.kills, s.peakArmy, s.outpostsBuilt, s.outpostsLost, s.castles, s.works, s.razed, s.peakOutposts, s.peakPopulation }) w.Write(v);
            foreach (float v in new[] { s.centerSeconds, s.towerSeconds, s.firstOutpost, s.damage, s.repaired, s.powerNow, s.peakPower, s.idleSeconds, s.fullSeconds, s.outputNow, s.peakOutput }) w.Write(v);
            w.Write(s.history.Count); foreach (int v in s.history) w.Write(v);
            w.Write(s.lostMarks.Count); foreach (int v in s.lostMarks) w.Write(v);
            w.Write(s.power.Count); foreach (float v in s.power) w.Write(v);
            w.Write(s.output.Count); foreach (float v in s.output) w.Write(v);
            foreach (var table in new[] { s.produced, s.made, s.died })
            {
                w.Write(table.Count);
                foreach (var pair in table) { w.Write(pair.Key); w.Write(pair.Value); }
            }
            WriteResearch(w, t == 0 ? "Player" : "Enemy");
        }
        w.Write(MatchStats.Timeline.Count);
        foreach (var m in MatchStats.Timeline) { w.Write(m.at); w.Write((byte)m.team); w.Write(m.text); }
    });

    public static bool ReadStats(string code, bool guest) => Unpack(code, r =>
    {
        for (int t = 0; t < 2; t++)
        {
            int side = guest ? 1 - t : t;
            var s = new MatchStats.Side
            {
                iron = r.ReadInt32(), oil = r.ReadInt32(), army = r.ReadInt32(), workers = r.ReadInt32(), lostArmy = r.ReadInt32(), lostWorkers = r.ReadInt32(),
                kills = r.ReadInt32(), peakArmy = r.ReadInt32(), outpostsBuilt = r.ReadInt32(), outpostsLost = r.ReadInt32(), castles = r.ReadInt32(),
                works = r.ReadInt32(), razed = r.ReadInt32(), peakOutposts = r.ReadInt32(), peakPopulation = r.ReadInt32(),
                centerSeconds = r.ReadSingle(), towerSeconds = r.ReadSingle(), firstOutpost = r.ReadSingle(), damage = r.ReadSingle(), repaired = r.ReadSingle(),
                powerNow = r.ReadSingle(), peakPower = r.ReadSingle(), idleSeconds = r.ReadSingle(), fullSeconds = r.ReadSingle(), outputNow = r.ReadSingle(), peakOutput = r.ReadSingle()
            };
            for (int n = r.ReadInt32(); n > 0; n--) s.history.Add(r.ReadInt32());
            for (int n = r.ReadInt32(); n > 0; n--) s.lostMarks.Add(r.ReadInt32());
            for (int n = r.ReadInt32(); n > 0; n--) s.power.Add(r.ReadSingle());
            for (int n = r.ReadInt32(); n > 0; n--) s.output.Add(r.ReadSingle());
            foreach (var table in new[] { s.produced, s.made, s.died })
                for (int n = r.ReadInt32(); n > 0; n--) { string name = r.ReadString(); table[name] = r.ReadInt32(); }
            MatchStats.Sides[side] = s;
            ReadResearch(r, side == 0 ? "Player" : "Enemy", false);
        }
        MatchStats.Timeline.Clear();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var m = new MatchStats.Moment { at = r.ReadSingle(), team = r.ReadByte(), text = r.ReadString() };
            if (guest)
            {
                m.team = 1 - m.team;
                // 상대 PC는 편의 색이 뒤바뀌어 보인다.
                string blue = Sides.Color(0) + " 진영", red = Sides.Color(1) + " 진영";
                m.text = m.text.StartsWith(blue) ? red + m.text.Substring(blue.Length) : m.text.StartsWith(red) ? blue + m.text.Substring(red.Length) : m.text;
            }
            MatchStats.Timeline.Add(m);
        }
    });
}
