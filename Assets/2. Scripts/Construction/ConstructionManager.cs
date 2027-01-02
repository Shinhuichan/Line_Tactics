using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using TMPro; 

public class ConstructionManager : SingletonBehaviour<ConstructionManager>
{
    protected override bool IsDontDestroy() => false;

    [Header("설정")]
    public GameObject outpostPrefab;    

    [Header("본진(Main Base) 데이터")]
    public UnitData humanicMainBaseData; 
    public UnitData demonicMainBaseData;   

    [Header("확장 기지(Outpost) 데이터")]
    public UnitData humanicOutpostData; 
    public UnitData demonicOutpostData; 
    [System.NonSerialized] public UnitData angelicMainBaseData, angelicOutpostData; // Game/Angelic.cs가 채운다

    [Header("UI 연결")]
    public TextMeshProUGUI buildButtonInfoText;

    [Header("건설 구역")]
    public List<ConstructionSpot> constructionSpots; 
    public List<Transform> tacticalPoints = new List<Transform>();

    protected override void Awake()
    {
        base.Awake();
        Picking = false;
        InitializeTacticalMap();
    }

    private readonly List<Transform>[] lanes = { new List<Transform>(), new List<Transform>() };

    // 전진/후퇴는 지금 고른 갈래의 지점들을 따라간다.
    public void SelectLane(int lane)
    {
        tacticalPoints.Clear();
        tacticalPoints.AddRange(lanes[lane]);
    }

    // 그 편에서 본 갈래의 지점들: 자기 본진이 처음이고 상대 본진이 끝이다.
    private readonly List<Transform>[] flipped = new List<Transform>[2];
    public List<Transform> PointsFrom(string teamTag, int lane)
    {
        if (teamTag != "Enemy") return lanes[lane];
        if (flipped[lane] == null) { flipped[lane] = new List<Transform>(lanes[lane]); flipped[lane].Reverse(); }
        return flipped[lane];
    }

    public int LaneOfPoint(Vector3 position, out int index)
    {
        for (int lane = 0; lane < 2; lane++)
            for (int i = 0; i < lanes[lane].Count; i++)
                if (lanes[lane][i] != null && Vector3.Distance(lanes[lane][i].position, position) < 5f) { index = i; return lane; }
        index = -1;
        return -1;
    }

    void InitializeTacticalMap()
    {
        LaneMap.Apply(constructionSpots);
        if (LaneMap.Team) TeamMate.Create();
        tacticalPoints.Clear();
        GameObject playerBase = GameObject.FindGameObjectWithTag("Player");
        if (playerBase != null) tacticalPoints.Add(playerBase.transform);

        if (playerBase != null)
        {
            constructionSpots = constructionSpots
                .OrderBy(spot => Vector3.Distance(playerBase.transform.position, spot.transform.position))
                .ToList();
        }

        GameObject enemyBase = GameObject.FindGameObjectWithTag("Enemy");
        for (int lane = 0; lane < 2; lane++)
        {
            lanes[lane].Clear();
            Transform mine = Castle(playerBase, lane), theirs = Castle(enemyBase, lane);
            if (mine != null) lanes[lane].Add(mine);
            foreach (var spot in constructionSpots)
                if (LaneMap.LaneOf(spot.transform.position.x) != 1 - lane) lanes[lane].Add(spot.transform);
            if (theirs != null) lanes[lane].Add(theirs);
        }
        SelectLane(LaneMap.PlayerMain); // 1대1은 위쪽, 팀전은 내 본진이 있는 갈래
    }

    // 그 편의 그 갈래 왕성. 1대1은 왕성이 하나뿐이다.
    private static Transform Castle(GameObject any, int lane)
    {
        if (any == null) return null;
        if (LaneMap.Team)
            foreach (var b in FindObjectsByType<BaseController>(FindObjectsSortMode.None))
                if (!b.isOutpost && b.CompareTag(any.tag) && LaneMap.LaneOf(b.transform.position.x) == lane) return b.transform;
        return any.transform;
    }

    // 탈락한 동료의 왕성 자리를 거점 부지로 연다.
    public void OpenHome(string teamTag, int lane)
    {
        var at = LaneMap.HomeOf(teamTag, lane);
        var spot = new GameObject("HomeSpot " + teamTag).AddComponent<ConstructionSpot>();
        spot.transform.position = at;
        spot.owner = teamTag;
        constructionSpots.Add(spot);
        for (int i = 0; i < 2; i++)
        {
            for (int k = 0; k < lanes[i].Count; k++)
                if (lanes[i][k] == null && i == lane) lanes[i][k] = spot.transform;
            flipped[i] = null;
        }
    }

    public UnitData GetOutpostData(UnitRace race)
    {
        return race == UnitRace.Angelic ? angelicOutpostData : race == UnitRace.Demonic ? demonicOutpostData : humanicOutpostData;
    }

    // 🌟 [신규] 맵에 남은 빈 부지가 있는지 확인
    public bool HasFreeSpot()
    {
        if (constructionSpots == null) return false;
        return constructionSpots.Any(spot => !spot.isOccupied);
    }

    public void UpdateBuildButtonUI()
    {
        if (buildButtonInfoText == null || GameManager.I == null) return;

        UnitRace race = GameManager.I.playerRace;
        UnitData data = GetOutpostData(race);

        if (Picking)
            buildButtonInfoText.text = "건설\n취소";
        else if (data != null && LaneMap.MainCastleDown("Player") && CastleSite("Player", LaneMap.PlayerMain) == null)
            buildButtonInfoText.text = $"본진 재건\n철 {data.ironCost}";
        else if (data != null)
        {
            buildButtonInfoText.text = $"{data.unitName}\n철 {data.ironCost}";
        }
    }

    public void InitializeStartingBases(UnitRace playerRace, UnitRace enemyRace)
    {
        foreach (var baseCtrl in BaseController.activeBases)
        {
            if (baseCtrl == null) continue;

            if (!baseCtrl.isOutpost)
            {
                if (baseCtrl.CompareTag("Player"))
                {
                    ApplyBaseData(baseCtrl, playerRace, "Player");
                }
                else if (baseCtrl.CompareTag("Enemy"))
                {
                    ApplyBaseData(baseCtrl, enemyRace, "Enemy");
                }
            }
        }
    }

    // 상대 PC와 관전 화면: 편과 다른 종족의 건물이면 그 종족의 것으로 바꾼다.
    public void Reskin(BaseController b, UnitRace race)
    {
        if (!b.isOutpost) { ApplyBaseData(b, race, b.tag); return; }
        var data = GetOutpostData(race);
        if (data != null) b.Initialize(data, b.tag);
    }

    public void ApplyBaseData(BaseController baseCtrl, UnitRace race, string teamTag)
    {
        UnitData targetData = race == UnitRace.Angelic ? angelicMainBaseData : race == UnitRace.Demonic ? demonicMainBaseData : humanicMainBaseData;
        
        if (targetData != null)
        {
            baseCtrl.Initialize(targetData, teamTag);
            Debug.Log($"🏰 [{teamTag}] 기지 초기화 완료: {targetData.unitName} (종족: {race})");
        }
        else
        {
            Debug.LogWarning($"⚠️ [{teamTag}] 초기화 실패: {race}용 MainBaseData가 ConstructionManager에 연결되지 않음!");
        }
    }

    // ───────── 사람의 거점 건설: 거점 단추를 누르면 지도에 건설할 자리를 띄우고, 고른 곳에 짓는다. ─────────
    public static bool Picking { get; private set; }

    public struct Choice
    {
        public ConstructionSpot spot; // 본진 재건이면 null
        public Vector3 at;
        public bool resume;           // 멈춘 공사를 잇는 자리
    }

    public void OnBuildOutpostClick()
    {
        if (TeamOut.Main("Player")) return;
        if (!Picking && Choices().Count == 0)
        {
            if (UIManager.I != null) UIManager.I.ShowToast("지을 수 있는 거점 자리가 없습니다");
            return;
        }
        SetPicking(!Picking);
    }

    public void SetPicking(bool on)
    {
        if (Picking == on) return;
        Picking = on;
        if (on)
        {
            RoadWorks.CancelPlacing();
            if (SpawnManager.I != null) SpawnManager.I.CancelDefensePlacement();
        }
        UpdateBuildButtonUI();
    }

    private readonly List<Choice> choices = new List<Choice>();

    // 멈춘 공사, 그리고 갈래(위·아래)마다 내 본진에서 가장 가까운 빈 자리. 팀전에서 본진이 무너졌으면 본진부터다.
    public List<Choice> Choices()
    {
        choices.Clear();
        if (TeamOut.Main("Player")) return choices;
        foreach (var spot in constructionSpots)
        {
            if (spot == null || !spot.isOccupied) continue;
            var site = spot.currentBuilding;
            if (site == null || site.isConstructed || !site.CompareTag("Player") || TeamMate.Owns(site) || IsAnyoneBuildingThis(site)) continue;
            choices.Add(new Choice { spot = spot, at = spot.transform.position, resume = true });
        }
        if (LaneMap.MainCastleDown("Player") && CastleSite("Player", LaneMap.PlayerMain) == null)
        {
            choices.Add(new Choice { at = LaneMap.HomeOf("Player", LaneMap.PlayerMain) });
            return choices;
        }
        var main = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag("Player"));
        var home = Protect.Home("Player");
        if (main == null && home == null) return choices;
        Vector3 origin = main != null ? main.transform.position : home.transform.position;
        for (int lane = 0; lane < 2; lane++)
        {
            if (LaneMap.Team && !TeamOut.Mate("Player") && lane != LaneMap.MainLane("Player")) continue; // 반대쪽은 팀원의 땅
            ConstructionSpot best = null;
            float near = Mathf.Infinity;
            foreach (var spot in constructionSpots)
            {
                if (spot == null || spot.isOccupied || !spot.Allows("Player") || TeamMate.Owns(spot)) continue;
                int of = LaneMap.LaneOf(spot.transform.position.x);
                if (of == 1 - lane) continue;
                float d = Vector3.Distance(origin, spot.transform.position) + (of < 0 ? 1000f : 0f); // 갈래 밖 자리는 그 갈래에 자리가 없을 때만
                if (d < near) { near = d; best = spot; }
            }
            if (best != null && !choices.Exists(c => c.spot == best)) choices.Add(new Choice { spot = best, at = best.transform.position });
        }
        return choices;
    }

    public bool Pick(Choice choice)
    {
        SetPicking(false);
        if (choice.spot != null) return TryBuildAt(choice.spot);
        if (Versus.Relay(NetCommand.Kind.Expand)) return true;
        return RebuildCastle("Player");
    }

    // 상대 PC의 확장 요청: 멈춘 공사부터 잇고, 없으면 고른 갈래에서 본진에 가까운 빈 자리에 짓는다.
    public bool Expand(string teamTag)
    {
        if (TeamOut.Main(teamTag)) return false;
        if (TryResumeAbandonedConstruction(teamTag)) return true;
        // 팀전에서 본진이 무너졌으면 본진부터 다시 짓는다.
        if (LaneMap.MainCastleDown(teamTag) && CastleSite(teamTag, LaneMap.MainLane(teamTag)) == null) return RebuildCastle(teamTag);
        return TryBuildOutpost(teamTag, Vector3.zero, false);
    }

    // 다시 짓는 중인 왕성
    public BaseController CastleSite(string teamTag, int lane) => BaseController.activeBases.Find(b =>
        b != null && !b.isOutpost && !b.IsDestroyed && b.CompareTag(teamTag) && LaneMap.LaneOf(b.transform.position.x) == lane);

    // 플레이어나 기존 BOT의 본진을 제자리에 다시 짓는다. 값은 거점 하나와 같고 일꾼이 와서 지어야 한다.
    private bool RebuildCastle(string teamTag)
    {
        if (TeamOut.Main(teamTag)) return false;
        var race = teamTag == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;
        var cost = GetOutpostData(race);
        if (cost == null) return false;
        if (teamTag == "Player")
        {
            if (!ResourceManager.I.CheckCost(cost.ironCost, cost.oilCost)) return false;
            if (!BuildCastle(teamTag, LaneMap.MainLane(teamTag))) return false;
            ResourceManager.I.SpendResource(cost.ironCost, cost.oilCost);
        }
        else
        {
            if (!EnemyResourceManager.I.CheckCost(cost.ironCost, cost.oilCost)) return false;
            if (!BuildCastle(teamTag, LaneMap.MainLane(teamTag))) return false;
            EnemyResourceManager.I.SpendResource(cost.ironCost, cost.oilCost);
        }
        return true;
    }

    // BOT이 맡은 본진이 무너졌으면 다시 짓는다.
    public bool RebuildBotCastle(string teamTag) =>
        LaneMap.MainCastleDown(teamTag) && CastleSite(teamTag, LaneMap.MainLane(teamTag)) == null && RebuildCastle(teamTag);

    // 값은 부른 쪽이 치른다.
    public bool BuildCastle(string teamTag, int lane, UnitRace? chosen = null)
    {
        if (GameManager.I == null || outpostPrefab == null || CastleSite(teamTag, lane) != null) return false;
        var race = chosen ?? (teamTag == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace);
        UnitData data = race == UnitRace.Angelic ? angelicMainBaseData : race == UnitRace.Demonic ? demonicMainBaseData : humanicMainBaseData;
        var outpost = GetOutpostData(race);
        if (data == null || outpost == null) return false;
        var made = Instantiate(outpostPrefab, LaneMap.HomeOf(teamTag, lane), teamTag == "Player" ? Quaternion.identity : Quaternion.Euler(0, 0, 180));
        var castle = made.GetComponent<BaseController>();
        made.tag = teamTag;
        castle.isOutpost = false;
        castle.Initialize(data, teamTag);
        castle.constructionTime = outpost.constructionTime; // 거점을 짓는 만큼 걸린다
        var standing = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b != castle);
        if (standing != null) castle.resourceScanRange = standing.resourceScanRange;
        DispatchWorker(castle, teamTag);
        return true;
    }

    // 고른 빈 자리에 내 거점을 짓는다. 병력을 먼저 보낸 곳에 지을 때 쓴다.
    public bool TryBuildAt(ConstructionSpot spot, string teamTag = "Player")
    {
        if (GameManager.I == null || spot == null || !spot.Allows(teamTag) || TeamOut.Main(teamTag)) return false;
        if (TeamMate.Owns(spot, teamTag)) return false; // 팀원의 갈래는 팀원이 짓는다.
        var site = spot.isOccupied ? spot.currentBuilding : null;
        if (spot.isOccupied && (site == null || site.isConstructed || !site.CompareTag(teamTag))) return false;
        if (teamTag == "Player" && Versus.Relay(NetCommand.Kind.Outpost, NetPlace.Of(spot.transform.position))) return true;
        if (site != null) // 멈춘 공사는 값 없이 일꾼만 다시 보낸다
        {
            if (IsAnyoneBuildingThis(site)) return false;
            DispatchWorker(site, teamTag);
            return true;
        }
        bool mine = teamTag == "Player";
        UnitData data = GetOutpostData(mine ? GameManager.I.playerRace : GameManager.I.enemyRace);
        if (data == null) return false;
        if (mine)
        {
            if (ResourceManager.I == null || !ResourceManager.I.CheckCost(data.ironCost, data.oilCost)) return false;
            ResourceManager.I.SpendResource(data.ironCost, data.oilCost);
        }
        else
        {
            if (EnemyResourceManager.I == null || !EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost)) return false;
            EnemyResourceManager.I.SpendResource(data.ironCost, data.oilCost);
        }
        StartConstruction(spot, teamTag, data);
        if (mine && RoadWorks.Worker(teamTag, spot.transform.position) == null)
            Versus.Toast(teamTag, "일꾼이 없어 공사가 멈춰 있습니다. 일꾼을 뽑아 주세요");
        return true;
    }

    // 값은 부른 쪽(팀원 BOT)이 치른다.
    public bool BuildFor(ConstructionSpot spot, string teamTag, UnitData data)
    {
        if (spot == null || spot.isOccupied || !spot.Allows(teamTag) || data == null) return false;
        StartConstruction(spot, teamTag, data);
        return true;
    }

    public void ResumeAbandoned(string teamTag) => TryResumeAbandonedConstruction(teamTag);

    bool TryResumeAbandonedConstruction(string teamTag)
    {
        foreach (var spot in constructionSpots)
        {
            if (spot.isOccupied && spot.currentBuilding != null && 
                !spot.currentBuilding.isConstructed && spot.currentBuilding.CompareTag(teamTag) && !TeamMate.Owns(spot.currentBuilding))
            {
                BaseController targetBase = spot.currentBuilding;
                if (IsAnyoneBuildingThis(targetBase)) continue;

                DispatchWorker(targetBase, teamTag);
                
                if (FloatingTextManager.I != null)
                    FloatingTextManager.I.ShowText(targetBase.transform.position, "Resume Build!", Color.cyan, 30);
                
                return true; 
            }
        }
        return false; 
    }

    bool IsAnyoneBuildingThis(BaseController target)
    {
        WorkerAbility[] workers = FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None);
        foreach (var w in workers)
        {
            if (w.currentState == WorkerState.Building && w.targetConstructionSite == target)
            {
                return true;
            }
        }
        return false;
    }

    public bool TryBuildEnemyOutpost(ExpansionPolicy policy)
    {
        Vector3 searchOrigin = Vector3.zero;
        GameObject enemyBase = GameObject.FindGameObjectWithTag("Enemy");
        
        if (enemyBase == null) return false;
        if (BaseController.activeBases.Count(b => b != null && b.isOutpost && !TeamMate.Owns(b) && b.CompareTag("Enemy")) >= Difficulty.MaxOutposts(1)) return false;

        switch (policy)
        {
            case ExpansionPolicy.ForwardBase:
                searchOrigin = Vector3.zero; 
                break;
            case ExpansionPolicy.SafeExpand:
                searchOrigin = enemyBase.transform.position;
                break;
            default:
                searchOrigin = enemyBase.transform.position;
                break;
        }

        return TryBuildOutpost("Enemy", searchOrigin, true);
    }

    public bool TryBuildPlayerOutpost(ExpansionPolicy policy)
    {
        // 봇 대 봇 관전에서는 내 편 봇도 난이도의 확장 한도를 지킨다.
        if ((Arena.Enabled || Versus.BotPlayer || PlayerBot.AutoPlaying) && BaseController.activeBases.Count(b => b != null && b.isOutpost && !TeamMate.Owns(b) && b.CompareTag("Player")) >= Difficulty.MaxOutposts(0)) return false;
        Vector3 searchOrigin = Vector3.zero;
        GameObject playerBase = Protect.Home("Player");
        
        if (playerBase == null) return false;

        switch (policy)
        {
            case ExpansionPolicy.ForwardBase:
                searchOrigin = Vector3.zero; 
                break;
            case ExpansionPolicy.SafeExpand:
                searchOrigin = playerBase.transform.position;
                break;
            default:
                searchOrigin = playerBase.transform.position;
                break;
        }

        return TryBuildOutpost("Player", searchOrigin, true);
    }

    private bool TryBuildOutpost(string teamTag, Vector3 searchOrigin, bool useSearchOrigin)
    {
        if (GameManager.I == null || TeamOut.Main(teamTag)) return false;

        GameObject teamBase = Protect.Home(teamTag);
        if (teamBase == null) return false;

        UnitRace race = (teamTag == "Player") ? GameManager.I.playerRace : GameManager.I.enemyRace;
        UnitData data = GetOutpostData(race);

        if (data == null)
        {
            Debug.LogError($"[ConstructionManager] {race} Outpost Data missing!");
            return false;
        }

        // 어느 확장 방식이든 그 갈래에서 내 본진에 가장 가까운 빈 자리부터 짓는다.
        // (태그로 찾으면 유닛이 잡힐 수 있어 거점 목록에서 본진을 고른다)
        BaseController main = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag(teamTag));
        Vector3 origin = main != null ? main.transform.position : teamBase.transform.position;
        // 직접 누른 건설은 고른 갈래에 먼저, 봇은 거리가 같으면 좌우 중 아무 곳.
        var command = TacticalCommandManager.Of(teamTag);
        int lane = !useSearchOrigin && command != null ? command.currentLane : -1;
        ConstructionSpot bestSpot = GetNearestFreeSpot(origin, lane, teamTag) ?? GetNearestFreeSpot(origin, -1, teamTag);
        // 봇은 갈래마다 가까운 순서를 지키되, 한 갈래의 앞자리를 잡았으면 다른 갈래를 열기 전에 그 갈래의 중앙을 선점한다.
        if (useSearchOrigin) bestSpot = GetRichSpot(teamTag, origin) ?? bestSpot;

        // 봇은 완전히 안전하다고 판단한 자리에만 짓는다. 고른 자리가 위험하면 안전한 자리 가운데 가까운 곳을 다시 고른다.
        if (useSearchOrigin && bestSpot != null && !SafeSpot(teamTag, bestSpot.transform.position)) bestSpot = SafestNearest(teamTag, origin);

        // 팀전에서 반대쪽 갈래는 팀원의 땅이다.
        if (LaneMap.Team && !TeamOut.Mate(teamTag) && (bestSpot == null || LaneMap.LaneOf(bestSpot.transform.position.x) != LaneMap.MainLane(teamTag)))
            bestSpot = GetNearestFreeSpot(origin, LaneMap.MainLane(teamTag), teamTag);
        if (bestSpot == null) return false;

        bool canAfford = false;
        
        if (teamTag == "Player")
        {
            if (ResourceManager.I.CheckCost(data.ironCost, data.oilCost))
            {
                ResourceManager.I.SpendResource(data.ironCost, data.oilCost);
                canAfford = true;
            }
        }
        else 
        {
            if (EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(data.ironCost, data.oilCost))
            {
                EnemyResourceManager.I.SpendResource(data.ironCost, data.oilCost);
                canAfford = true;
            }
        }

        if (!canAfford) return false;

        StartConstruction(bestSpot, teamTag, data); 
        if (!useSearchOrigin || teamTag == "Player") Versus.Cue(teamTag, Signals.Kind.Construct, bestSpot.transform.position);
        return true;
    }

    // 상대 PC와 관전 화면: 호스트에서 지은 거점을 같은 자리에 놓는다. 일꾼은 부르지 않는다.
    public BaseController MirrorOutpost(ConstructionSpot spot, string teamTag)
    {
        if (GameManager.I == null) return null;
        UnitData data = GetOutpostData(teamTag == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace);
        if (data == null || outpostPrefab == null) return null;
        var made = Instantiate(outpostPrefab, spot.transform.position, teamTag == "Player" ? Quaternion.identity : Quaternion.Euler(0, 0, 180)).GetComponent<BaseController>();
        if (made == null) return null;
        made.tag = teamTag;
        made.Initialize(data, teamTag);
        spot.OccupySpot(made);
        made.linkedSpot = spot;
        return made;
    }

    // 처음부터 주는 거점: 그 자리를 그 편의 거점 부지로 열고 다 지은 채로 놓는다(부서지면 다시 지을 수 있다).
    public BaseController Grant(Vector3 at, string teamTag, float scanRange)
    {
        var spot = new GameObject("StartSpot " + teamTag).AddComponent<ConstructionSpot>();
        spot.transform.position = at;
        spot.owner = teamTag;
        constructionSpots.Add(spot);
        var made = MirrorOutpost(spot, teamTag);
        if (made == null) return null;
        made.resourceScanRange = scanRange;
        made.isConstructed = true;
        made.currentProgress = 1f;
        made.currentHP = made.maxHP;
        made.currentTask = BaseTask.Iron;
        if (made.constructionSlider != null) made.constructionSlider.gameObject.SetActive(false);
        return made;
    }

    // 상대 PC와 관전 화면: 다시 짓는 왕성(팀전)을 같은 자리에 놓는다.
    public BaseController MirrorCastle(string teamTag, int lane)
    {
        if (GameManager.I == null || outpostPrefab == null) return null;
        var race = teamTag == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;
        UnitData data = race == UnitRace.Angelic ? angelicMainBaseData : race == UnitRace.Demonic ? demonicMainBaseData : humanicMainBaseData;
        if (data == null) return null;
        var made = Instantiate(outpostPrefab, LaneMap.HomeOf(teamTag, lane), teamTag == "Player" ? Quaternion.identity : Quaternion.Euler(0, 0, 180));
        var castle = made.GetComponent<BaseController>();
        made.tag = teamTag;
        castle.isOutpost = false;
        castle.Initialize(data, teamTag);
        return castle;
    }

    void StartConstruction(ConstructionSpot spot, string teamTag, UnitData data)
    {
        Quaternion rot = (teamTag == "Player") ? Quaternion.identity : Quaternion.Euler(0, 0, 180);
        GameObject newObj = Instantiate(outpostPrefab, spot.transform.position, rot);
        
        BaseController newBase = newObj.GetComponent<BaseController>();
        newObj.tag = teamTag;
        
        if (newBase != null && data != null)
        {
            newBase.Initialize(data, teamTag);
        }
        
        spot.OccupySpot(newBase);
        newBase.linkedSpot = spot;
        if (!string.IsNullOrEmpty(spot.owner)) // 왕성 자리의 자원까지 닿게
        {
            var castle = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b != newBase);
            if (castle != null) newBase.resourceScanRange = castle.resourceScanRange;
        }

        DispatchWorker(newBase, teamTag);
        if (Versus.Human(teamTag)) Versus.Cue(teamTag, Signals.Kind.Construct, newObj.transform.position);
    }

    public static int RichTeams = 3; // 0번 비트 = 내 편, 1번 비트 = 적. 모의 시험에서 비교할 때만 바꾼다.
    private const float CENTER_ROW = 9f, DANGER = 12f;

    ConstructionSpot GetRichSpot(string teamTag, Vector3 origin)
    {
        if ((RichTeams & (teamTag == "Enemy" ? 2 : 1)) == 0) return null;
        ConstructionSpot best = null;
        float minDst = Mathf.Infinity;
        foreach (var spot in constructionSpots)
        {
            Vector3 at = spot.transform.position;
            if (spot.isOccupied || !spot.Allows(teamTag) || !IsCenter(at) || !HasStepTo(teamTag, origin, at) || Threatened(teamTag, at)) continue;
            float dst = Vector3.Distance(origin, at) + Random.Range(0f, 0.4f);
            if (dst < minDst) { minDst = dst; best = spot; }
        }
        return best;
    }

    public const float SAFE_RADIUS = 18f;
    public static int SafeTeams = 3; // 모의 시험에서 한쪽만 켜서 비교한다. 1 = 내 편, 2 = 적

    // 눈에 보이는 적 병력이 근처에 없고, 본진에서 그 자리까지 가는 길목에도 없어야 한다.
    // 적진 쪽 자리는 지켜 줄 아군이 곁에 있어야 한다.
    public static bool SafeSpot(string teamTag, Vector3 at)
    {
        if ((SafeTeams & (teamTag == "Enemy" ? 2 : 1)) == 0) return true;
        int side = teamTag == "Enemy" ? 1 : 0;
        BaseController main = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag(teamTag));
        int lane = LaneMap.LaneOf(at.x), foes = 0, friends = 0;
        foreach (var u in UnitController.activeUnits)
        {
            if (u == null || u.isDead || u.isDecoy || u.IsStaticUnit || UnitKinds.IsWorker(u.unitType) || UnitKinds.IsDrone(u.unitType)) continue;
            Vector3 p = u.transform.position;
            float d = (p - at).sqrMagnitude;
            if (u.CompareTag(teamTag)) { if (d < SAFE_RADIUS * SAFE_RADIUS) friends++; continue; }
            if (!FogOfWar.Sees(side, p)) continue;
            if (d < SAFE_RADIUS * SAFE_RADIUS) foes++;
            else if (main != null && LaneMap.LaneOf(p.x) == lane && (p.y - main.transform.position.y) * (at.y - p.y) > 0f) foes++; // 길목을 막고 있다
        }
        if (foes > 2) return false; // 정찰 한둘은 일꾼이 무릅쓴다
        if (ExpansionScout.Refuses(teamTag, side, at)) return false;
        bool deep = main != null && at.y * main.transform.position.y < 0f && !IsCenter(at);
        return !deep || friends >= 4;
    }

    public bool HasSafeSpot(string teamTag)
    {
        var main = BaseController.activeBases.Find(b => b != null && !b.isOutpost && b.CompareTag(teamTag));
        return main != null && SafestNearest(teamTag, main.transform.position) != null;
    }

    private ConstructionSpot SafestNearest(string teamTag, Vector3 origin)
    {
        ConstructionSpot best = null;
        float near = Mathf.Infinity;
        foreach (var spot in constructionSpots)
        {
            if (spot.isOccupied || !spot.Allows(teamTag)) continue;
            float d = Vector3.Distance(origin, spot.transform.position);
            // 가까운 자리를 비워 둔 채 그 너머에 짓지 않는다. 앞자리가 위험하면 다른 갈래의 앞자리를 보거나 기다린다.
            if (d < near && HasStepTo(teamTag, origin, spot.transform.position) && SafeSpot(teamTag, spot.transform.position)) { near = d; best = spot; }
        }
        return best;
    }

    public static bool IsCenter(Vector3 at) => Mathf.Abs(at.y) < CENTER_ROW;

    // 그 갈래에서 그 자리보다 가까운 자리를 모두 내가 지었는가
    private bool HasStepTo(string teamTag, Vector3 origin, Vector3 center)
    {
        int lane = LaneMap.LaneOf(center.x);
        float far = Vector3.Distance(origin, center);
        foreach (var spot in constructionSpots)
        {
            Vector3 at = spot.transform.position;
            if (!string.IsNullOrEmpty(spot.owner) || LaneMap.LaneOf(at.x) != lane || Vector3.Distance(origin, at) >= far - 0.5f) continue;
            if (!spot.isOccupied || spot.currentBuilding == null || !spot.currentBuilding.CompareTag(teamTag)) return false;
        }
        return true;
    }

    // 중앙 거점을 하나도 못 가졌고 빈 중앙 자리가 남아 있으면 확장을 서두른다.
    public bool WantsCenter(string teamTag)
    {
        if (BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.CompareTag(teamTag) && IsCenter(b.transform.position))) return false;
        foreach (var spot in constructionSpots)
            if (!spot.isOccupied && IsCenter(spot.transform.position)) return true;
        return false;
    }

    // 그 자리 가까이에 상대 전투 병력이 있는가
    private static bool Threatened(string teamTag, Vector3 at)
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.IsStaticUnit && !u.CompareTag(teamTag) && !UnitKinds.IsWorker(u.unitType) &&
                FogOfWar.Sees(teamTag, u.transform.position) && (u.transform.position - at).sqrMagnitude < DANGER * DANGER) return true;
        return false;
    }

    ConstructionSpot GetNearestFreeSpot(Vector3 fromPos, int lane, string teamTag)
    {
        int ties = 0;
        ConstructionSpot best = null;
        float minDst = Mathf.Infinity;

        foreach (var spot in constructionSpots)
        {
            if (spot.isOccupied || !spot.Allows(teamTag)) continue;
            if (lane >= 0 && LaneMap.LaneOf(spot.transform.position.x) != lane) continue;

            float dst = Vector3.Distance(fromPos, spot.transform.position);
            if (dst < minDst - 0.5f)
            {
                minDst = dst;
                best = spot;
                ties = 1;
            }
            else if (dst < minDst + 0.5f && Random.Range(0, ++ties) == 0) best = spot;
        }
        return best;
    }

    void DispatchWorker(BaseController targetBuilding, string teamTag)
    {
        WorkerAbility[] workers = FindObjectsByType<WorkerAbility>(FindObjectsSortMode.None);
        WorkerAbility bestWorker = null;
        float minDst = Mathf.Infinity;
        Vector3 targetPos = targetBuilding.transform.position;

        foreach (var w in workers)
        {
            if (!w.CompareTag(teamTag)) continue;
            if (LaneMap.Team && w.GetComponent<UnitController>().mate != TeamMate.Owns(targetBuilding)) continue;
            if (w.currentState == WorkerState.Building) continue;

            float dst = Vector3.Distance(w.transform.position, targetPos) + (w.owner.squadSlot >= 0 ? 10000f : 0f);
            if (dst < minDst)
            {
                minDst = dst;
                bestWorker = w;
            }
        }

        if (bestWorker != null)
        {
            bestWorker.SetStateToBuild(targetBuilding);
        }
    }
}