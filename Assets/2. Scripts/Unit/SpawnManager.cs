using UnityEngine;
using System.Collections.Generic;

public class SpawnManager : SingletonBehaviour<SpawnManager>
{
    protected override bool IsDontDestroy() => false;

    [Header("종족별 유닛 리스트 (인덱스 순서 중요!)")]
    // 0:기본보병, 1:기본원거리, 2:탱커 ... 순서로 Inspector에서 할당해야 함
    public List<UnitData> humanicUnits;
    public List<UnitData> demonicUnits;

    [Header("방어 유닛 데이터 리스트")]
    // 0: Humanic (BaseArcher), 1: Demonic (BaseCorpse) 순서로 Inspector에서 넣어주세요.
    public List<UnitData> baseDefenseUnits;

    // 💰 [수정] 자원별/진영별 현재 비용 관리 변수
    public int playerDefIronCost { get; private set; }
    public int playerDefOilCost { get; private set; }

    public int enemyDefIronCost { get; private set; }
    public int enemyDefOilCost { get; private set; }

    [Header("버튼 부모 객체 (UI 갱신용)")]
    public Transform unitButtonGrid;

    [Header("기타 설정")]
    private Transform playerSpawnPoint;
    private Transform enemySpawnPoint;

    // 성채 가격 관리 (구형 변수 유지 - 하위 호환성)
    public int baseArcherStartCost = 255;

    private UnitRace? lastInitializedRace;
    private UnitRace? lastEnemyRace;
    public int playerBaseArcherCost => playerDefIronCost;
    public int enemyBaseArcherCost => enemyDefIronCost;

    private void Start()
    {
        FindSpawnPoints();
    }

    // 🔄 비용 초기화 (종족 변경 시 또는 최초 실행 시 호출)
    void InitializeDefenseCosts()
    {
        if (GameManager.I == null) return;

        // 현재 종족 기록
        lastInitializedRace = GameManager.I.playerRace;
        lastEnemyRace = GameManager.I.enemyRace;

        // 1. 플레이어 데이터 (현재 종족에 맞게)
        UnitData playerData = GetBaseDefenseData("Player");
        if (playerData != null)
        {
            playerDefIronCost = playerData.ironCost;
            playerDefOilCost = playerData.oilCost;
            Debug.Log($"💰 [SpawnManager] Player Defense Cost Initialized: Fe {playerDefIronCost} (Race: {GameManager.I.playerRace})");
        }

        // 2. 적 데이터 (적 종족에 맞게)
        UnitData enemyData = GetBaseDefenseData("Enemy");
        if (enemyData != null)
        {
            enemyDefIronCost = enemyData.ironCost;
            enemyDefOilCost = enemyData.oilCost;
        }
    }

    // 🔍 종족 변경 감지 및 데이터 반환
    void CheckAndRefreshCosts()
    {
        if (GameManager.I == null) return;

        // 초기화가 안 됐거나, 저장된 종족과 현재 종족이 다르면 재초기화
        if (lastEnemyRace != GameManager.I.enemyRace || lastInitializedRace != GameManager.I.playerRace)
        {
            InitializeDefenseCosts();
        }
    }

    // 🔍 종족에 맞는 방어 유닛 데이터 반환
    public UnitData GetBaseDefenseData(string teamTag)
    {
        if (GameManager.I == null) return null;

        UnitRace race = (teamTag == "Player") ? GameManager.I.playerRace : GameManager.I.enemyRace;

        // 리스트 순서: 0=Humanic, 1=Demonic
        int index = (race == UnitRace.Humanic) ? 0 : 1;

        if (baseDefenseUnits != null && index < baseDefenseUnits.Count)
        {
            return baseDefenseUnits[index];
        }
        return null;
    }


    public UnitData GetUnitData(int listIndex) => GetTeamUnit(listIndex, "Player");

    private UnitData GetTeamUnit(int index, string team)
    {
        if (GameManager.I == null || index < 0) return null;
        CheckAndRefreshCosts();
        UnitRace race = team == "Player" ? GameManager.I.playerRace : GameManager.I.enemyRace;
        var units = race == UnitRace.Humanic ? humanicUnits : demonicUnits;
        if (units == null) return null;
        // 기존 씬의 방어 버튼은 일반 유닛 목록 뒤의 인덱스를 사용한다.
        return index < units.Count ? units[index] : GetBaseDefenseData(team);
    }

    public UnitData GetUnitDataByType(UnitType type)
    {
        var data = humanicUnits?.Find(u => u != null && u.type == type);
        if (data == null) data = demonicUnits?.Find(u => u != null && u.type == type);
        if (data == null) data = baseDefenseUnits?.Find(u => u != null && u.type == type);
        return data;
    }

    public void RefreshUnitButtons()
    {
        if (unitButtonGrid == null) return;

        UnitSpawnButton[] buttons = unitButtonGrid.GetComponentsInChildren<UnitSpawnButton>(true);
        foreach (var btn in buttons)
        {
            btn.UpdateUnitInfo();
        }
    }


    private static bool IsDefense(UnitData data) =>
        data.type == UnitType.BaseArcher || data.type == UnitType.BaseCorpse;

    // 버튼, BOT 예산과 실제 결제가 같은 가격을 사용한다.
    public void GetPurchaseCost(UnitData data, string team, out int iron, out int oil)
    {
        iron = data.ironCost;
        oil = data.oilCost;
        if (!IsDefense(data) || GameManager.I == null) return;
        CheckAndRefreshCosts();
        iron = team == "Player" ? playerDefIronCost : enemyDefIronCost;
        oil = team == "Player" ? playerDefOilCost : enemyDefOilCost;
    }

    public void TrySpawnBaseDefense(string teamTag) => TrySpawnBaseArcher(teamTag);

    public bool TrySpawnBaseArcher(string tag) =>
        TryAtBase(GetBaseDefenseData(tag), tag);

    public bool TrySpawnBaseArcherAt(string teamTag, Vector3 spawnPos) =>
        TryPurchase(GetBaseDefenseData(teamTag), teamTag, spawnPos);

    public void SpawnUnit(int unitTypeIndex) =>
        TryAtBase(GetUnitData(unitTypeIndex), "Player", true);

    public void SpawnEnemyUnit(int unitTypeIndex) =>
        TryAtBase(GetTeamUnit(unitTypeIndex, "Enemy"), "Enemy");

    public bool TrySpawnEnemyUnit(int unitIdentity) =>
        TryAtBase(GetUnitDataByType((UnitType)unitIdentity), "Enemy");

    public bool TrySpawnPlayerUnit(int unitIdentity) =>
        TryAtBase(GetUnitDataByType((UnitType)unitIdentity), "Player");

    private bool TryAtBase(UnitData data, string team, bool notify = false)
    {
        if (data == null) return false;
        if (IsDefense(data)) data = GetBaseDefenseData(team);
        if (playerSpawnPoint == null || enemySpawnPoint == null) FindSpawnPoints();
        var point = team == "Player" ? playerSpawnPoint : enemySpawnPoint;
        return point != null && TryPurchase(data, team, point.position, notify);
    }

    private bool TryPurchase(UnitData data, string team, Vector3 position, bool notify = false)
    {
        if (data == null || GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return false;
        if (team != "Player" && team != "Enemy") return false;

        bool player = team == "Player";
        GetPurchaseCost(data, team, out int iron, out int oil);
        bool affordable = player
            ? ResourceManager.I != null && ResourceManager.I.CheckCost(iron, oil)
            : EnemyResourceManager.I != null && EnemyResourceManager.I.CheckCost(iron, oil);
        if (!affordable)
        {
            if (notify && FloatingTextManager.I != null)
                FloatingTextManager.I.ShowText(position + Vector3.up, "자원 부족!", Color.red, 30);
            return false;
        }

        if (!TryCreate(data, team, position)) return false;
        if (player) ResourceManager.I.SpendResource(iron, oil);
        else EnemyResourceManager.I.SpendResource(iron, oil);

        if (IsDefense(data))
        {
            if (player)
            {
                playerDefIronCost = NextCost(iron);
                playerDefOilCost = NextCost(oil);
                RefreshUnitButtons();
            }
            else
            {
                enemyDefIronCost = NextCost(iron);
                enemyDefOilCost = NextCost(oil);
            }
        }
        return true;
    }

    private static int NextCost(int cost) =>
        (int)System.Math.Min(int.MaxValue, (long)cost * 3 / 2);

    private bool TryCreate(UnitData data, string team, Vector3 position)
    {
        if (PoolManager.I == null) return false;
        var obj = PoolManager.I.Get(data.type);
        if (obj == null) return false;
        var unit = obj.GetComponent<UnitController>();
        if (unit == null)
        {
            Debug.LogError($"Missing UnitController: {data.type}", obj);
            PoolManager.I.Return(data.type, obj);
            return false;
        }
        obj.transform.position = position;
        obj.transform.rotation = team == "Enemy" ? Quaternion.Euler(0, 0, 180) : Quaternion.identity;
        unit.Initialize(data, team);
        return true;
    }

    public void SpawnUnitFree(int unitTypeIndex)
    {
        if (playerSpawnPoint == null) FindSpawnPoints();
        var data = GetUnitData(unitTypeIndex);
        if (data != null && playerSpawnPoint != null)
            TryCreate(data, "Player", playerSpawnPoint.position);
    }

    void FindSpawnPoints()
    {
        GameObject pBase = BaseController.FindMainBase("Player");
        playerSpawnPoint = pBase != null ? pBase.transform : null;

        GameObject eBase = BaseController.FindMainBase("Enemy");
        enemySpawnPoint = eBase != null ? eBase.transform : null;
    }
}
