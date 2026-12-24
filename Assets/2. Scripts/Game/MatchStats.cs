using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 한 판의 기록. 0 = 내 편, 1 = 적. 결과 화면에서 쓴다.
public class MatchStats : MonoBehaviour
{
    public class Side
    {
        public int iron, oil, army, workers, lostArmy, lostWorkers, kills, peakArmy, outpostsBuilt, outpostsLost, castles, works, razed;
        public float centerSeconds; // 중앙 거점을 가지고 있던 게임 시간
        public float towerSeconds;  // 감시탑을 가지고 있던 게임 시간
        public float firstOutpost = -1f;
        public readonly List<int> history = new List<int>(); // 10초마다의 병력 수
        public float damage;
        public float repaired; // 일꾼이 수리한 체력
        public int peakOutposts, peakPopulation;
        public readonly List<int> lostMarks = new List<int>(); // 거점을 잃은 때(병력 기록의 몇 번째인지)
        public readonly List<float> power = new List<float>(); // 5초마다의 전투력
        public float powerNow, peakPower;
        public float idleSeconds, fullSeconds; // 돈이 있는데 생산이 쉰 시간, 인구가 막힌 시간(내 편만)
        public readonly Dictionary<string, int> produced = new Dictionary<string, int>(); // 병력만
        public readonly Dictionary<string, int> made = new Dictionary<string, int>();     // 일꾼까지
        public readonly Dictionary<string, int> died = new Dictionary<string, int>();

        // 가장 많이 뽑은 병과
        public string Favorite()
        {
            string best = "-";
            int count = 0;
            foreach (var pair in produced)
                if (pair.Value > count) { best = $"{pair.Key} {pair.Value}"; count = pair.Value; }
            return best;
        }
    }

    public static readonly Side[] Sides = { new Side(), new Side() };
    private static readonly HashSet<BaseController> built = new HashSet<BaseController>();
    private float timer;

    public static Side Of(string tag) => Sides[tag == "Enemy" ? 1 : 0];

    public static void Gather(string tag, int iron, int oil)
    {
        var side = Of(tag);
        side.iron += Mathf.Max(0, iron);
        side.oil += Mathf.Max(0, oil);
    }

    public static void Damage(string victimTag, float amount) => Sides[victimTag == "Enemy" ? 0 : 1].damage += Mathf.Max(0f, amount);

    // 결과 화면의 "다음에 해 볼 것" 한 줄. 위에서부터 처음 해당하는 것만 알려 준다.
    public static string NextTip(float playTime, int research)
    {
        var me = Sides[0];
        if (playTime < 60f) return null;
        if (me.idleSeconds >= playTime * 0.4f) return "자원이 있는데 생산이 자주 쉬었습니다. 여러 번 눌러 예약해 두세요.";
        if (me.fullSeconds >= playTime * 0.2f) return "인구가 자주 막혔습니다. 거점을 늘려 보세요.";
        if (playTime >= 300f && (me.firstOutpost < 0f || me.firstOutpost > 300f)) return "거점 확장이 늦었습니다. 5분 전에 첫 거점을 지어 보세요.";
        if (playTime >= 300f && research == 0) return "연구를 하지 않았습니다. 업그레이드를 하나 이상 해 보세요.";
        return null;
    }

    public static void OutpostLost(string tag)
    {
        Of(tag).outpostsLost++;
        Of(tag).lostMarks.Add(Mathf.Max(0, Sides[0].power.Count - 1));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Reset();
        var go = new GameObject("[MatchStats]", typeof(MatchStats));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    public static void Reset()
    {
        for (int i = 0; i < 2; i++) Sides[i] = new Side();
        built.Clear();
        Achievements.Fresh.Clear();
    }

    private void OnEnable() { UnitController.OnSpawned += Spawned; UnitController.OnDied += Died; }
    private void OnDisable() { UnitController.OnSpawned -= Spawned; UnitController.OnDied -= Died; }

    private static void Spawned(UnitController u)
    {
        if (u == null || u.isDecoy || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWork(u.unitType)) return;
        var side = Of(u.tag);
        Count(side.made, u);
        if (UnitKinds.IsWorker(u.unitType)) { side.workers++; return; }
        side.army++;
        Count(side.produced, u);
    }

    private static void Died(UnitController u)
    {
        // 상대가 부순 길목 건물만 센다(직접 헌 것은 맞은 적이 없다).
        if (u != null && UnitKinds.IsWork(u.unitType) && u.currentHP <= 0f) Sides[u.CompareTag("Enemy") ? 0 : 1].razed++;
        if (u == null || u.isDecoy || UnitKinds.IsDrone(u.unitType) || UnitKinds.IsWork(u.unitType)) return;
        var side = Of(u.tag);
        Count(side.died, u);
        if (UnitKinds.IsWorker(u.unitType)) side.lostWorkers++; else side.lostArmy++;
        Sides[u.CompareTag("Enemy") ? 0 : 1].kills++;
    }

    private static void Count(Dictionary<string, int> table, UnitController u)
    {
        string name = u.LinkedData != null ? u.LinkedData.unitName : u.unitType.ToString();
        table.TryGetValue(name, out int count);
        table[name] = count + 1;
    }

    private float lastSample, elapsed;

    private void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f || GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return;
        timer = 0.5f;
        float passed = lastSample > 0f && Time.time > lastSample ? Time.time - lastSample : 0f;
        lastSample = Time.time;
        if (SpawnManager.I != null && ResourceManager.I != null)
        {
            if (SpawnManager.I.Orders("Player").Count == 0 && ResourceManager.I.CheckCost(150, 0)) Sides[0].idleSeconds += passed;
            if (SpawnManager.I.IsPopulationFull("Player", UnitType.Worker)) Sides[0].fullSeconds += passed;
            Sides[0].peakPopulation = Mathf.Max(Sides[0].peakPopulation, SpawnManager.I.UsedPopulation("Player"));
            Sides[0].peakOutposts = Mathf.Max(Sides[0].peakOutposts,
                BaseController.activeBases.FindAll(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag("Player")).Count);
        }
        foreach (var tag in new[] { "Player", "Enemy" })
            if (BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.isConstructed && b.CompareTag(tag) && ConstructionManager.IsCenter(b.transform.position)))
                Of(tag).centerSeconds += passed;
        if (Watchtower.Owner[0] != Watchtower.NONE) Sides[Watchtower.Owner[0]].towerSeconds += passed;
        var army = new int[2];
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isDecoy && !u.IsStaticUnit && !UnitKinds.IsDrone(u.unitType) && !UnitKinds.IsWorker(u.unitType))
                army[u.CompareTag("Enemy") ? 1 : 0]++;
        for (int i = 0; i < 2; i++) Sides[i].peakArmy = Mathf.Max(Sides[i].peakArmy, army[i]);
        Achievements.Progress();
        elapsed += passed;
        if (elapsed >= Sides[0].history.Count * 10f)
            for (int i = 0; i < 2; i++) Sides[i].history.Add(army[i]);
        for (int i = 0; i < 2; i++)
        {
            Sides[i].powerNow = ArmyPower.Team(i == 0 ? "Player" : "Enemy");
            Sides[i].peakPower = Mathf.Max(Sides[i].peakPower, Sides[i].powerNow);
        }
        if (elapsed >= Sides[0].power.Count * 5f)
            for (int i = 0; i < 2; i++) Sides[i].power.Add(Sides[i].powerNow);
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && b.isConstructed && built.Add(b)) {
                var side = Of(b.tag);
                side.outpostsBuilt++;
                if (side.firstOutpost < 0f) side.firstOutpost = elapsed;
            }
    }
}
