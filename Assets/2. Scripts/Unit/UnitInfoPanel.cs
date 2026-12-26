using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Text; 
using System.Collections.Generic;
using System.Collections;

public class UnitInfoPanel : SingletonBehaviour<UnitInfoPanel>
{
    protected override bool IsDontDestroy() => false;

    [Header("패널 제어")]
    public GameObject panelRoot;
    public CanvasGroup canvasGroup; 
    public float fadeSpeed = 10f;

    [Header("UI 요소 연결")]
    public Image unitIcon;           
    public TextMeshProUGUI nameText; 
    public TextMeshProUGUI statsText;
    public TextMeshProUGUI costText; 

    [Header("디자인 설정 (Hex Color)")]
    private string colorLabel = "#6b5d4f"; 
    private string colorValue = "#000000ff"; 
    private string colorIron  = "#4a4a55"; 
    private string colorOil   = "#8a3ab9"; 

    private Coroutine fadeCoroutine;

    // 떠 있는 동안 같은 대상을 다시 읽는다. 대상이 사라지면 false.
    private System.Func<bool> live;
    private float refreshIn;
    private const float REFRESH = 0.1f;

    private void Follow(System.Func<bool> source)
    {
        live = source;
        refreshIn = REFRESH;
    }

    // 안개에 들어간 적의 수치는 더 따라가지 않는다.
    private static bool Hidden(Component target) =>
        FogView.Active && target.CompareTag("Enemy") && !FogOfWar.Sees(0, target.transform.position);

    void Update()
    {
        if (live == null || panelRoot == null || !panelRoot.activeSelf) return;
        refreshIn -= Time.unscaledDeltaTime; // 일시정지 중에 연구나 명령을 바꿔도 따라간다
        if (refreshIn > 0f) return;
        if (!live()) HideInfo();
    }

    void Start()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    // ========================================================================
    // 1️⃣ 기존 기능 유지: 유닛 데이터 표시
    // ========================================================================
    public void ShowUnitInfo(UnitData data)
    {
        if (data == null) return;
        Follow(() => { ShowUnitInfo(data); return true; });

        // 비용 텍스트 생성
        string ironStr = $"<color={colorIron}>철재: {data.ironCost}</color>";
        string oilStr = data.oilCost > 0 ? $"   <color={colorOil}>기름: {data.oilCost}</color>" : "";
        float seconds = GameRules.BuildSeconds(data.type);
        string timeStr = seconds > 0 ? $"   {seconds}초 · 인구 {GameRules.Population(data.type)}" : "   즉시 · 인구 0";
        string costInfo = $"{ironStr}{oilStr}{timeStr}";

        // 스탯 텍스트 생성: 항목마다 한 줄
        StringBuilder sb = new StringBuilder();
        AppendStats(sb, data.type, UnitKinds.IsCastle(data.type) ? "<color=#c25a00>무적</color>" : FormatStat("체력", data.hp), !UnitKinds.IsCastle(data.type) && data.shield > 0f ? FormatStat("보호막", data.shield) : null,
                    data.attackDamage, data.defense, data.moveSpeed, data.attackRange, data.attackCooldown, data.detectRange);
        if (!UnitKinds.CannotAttack(data.type) && !UnitKinds.IsWorker(data.type)) AppendAir(sb, data);
        sb.Append($"\n{UnitKinds.SizeText(data.type)}{(data.isMechanical ? " · 기계" : "")}");
        if (UnitKinds.IsCastle(data.type)) sb.Append("\n<color=#c25a00>무적 · 거점 원(사거리 7.5) 안의 적만 공격</color>");

        // 공용 함수 호출
        int owned = 0;
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && !u.isDecoy && u.unitType == data.type && u.CompareTag("Player")) owned++;
        ShowGenericInfo(owned > 0 ? $"{data.unitName} · 보유 {owned}" : data.unitName, data.icon, sb.ToString(), costInfo);
    }

    // ========================================================================
    // 2️⃣ [신규] 자원 노드 정보 표시
    // ========================================================================
    public void ShowResourceInfo(ResourceNode node)
    {
        if (node == null) return;
        Follow(() => { if (node == null || !node.gameObject.activeInHierarchy) return false; ShowResourceInfo(node); return true; });

        // 아이콘이 없으면 표시하지 않거나 기본값 처리 (여기선 예외처리)
        if (node.icon == null) 
        {
            // Debug.LogWarning($"ResourceNode {node.nodeName} has no icon assigned!");
        }

        StringBuilder sb = new StringBuilder();
        
        // 자원 타입에 따라 색상 다르게
        string amountColor = (node.resourceType == ResourceType.Oil) ? colorOil : colorIron;
        
        bool isOil = node.resourceType == ResourceType.Oil;
        sb.AppendLine($"<size=90%>종류: {(isOil ? "기름" : "철")}</size>");
        sb.AppendLine(); // 줄바꿈
        sb.Append($"남은 양: <color={amountColor}><b>{node.currentAmount}</b></color> / {node.maxAmount}");

        // 비용 정보는 없음
        ShowGenericInfo((Mathf.Abs(node.transform.position.y) < 9f ? "대형 " : "") + (isOil ? "유전" : "철 광맥"), node.icon, sb.ToString(), "");
    }

    // ========================================================================
    // 3️⃣ [신규] 기지(Base/Outpost) 정보 표시
    // ========================================================================
    public void ShowBaseInfo(BaseController baseCtrl)
    {
        if (baseCtrl == null) return;
        Follow(() => { if (baseCtrl == null || !baseCtrl.gameObject.activeInHierarchy || baseCtrl.IsDestroyed || Hidden(baseCtrl)) return false; ShowBaseInfo(baseCtrl); return true; });

        StringBuilder sb = new StringBuilder();

        // 1. 상태 표시 (건설중 / 완료)
        if (!baseCtrl.isConstructed)
        {
            sb.AppendLine($"<color=#c25a00>건설 중</color>");
            sb.AppendLine($"진행: <color=#24222c>{(baseCtrl.currentProgress * 100):F0}%</color>");
            sb.AppendLine(FormatStat("체력", Mathf.RoundToInt(baseCtrl.currentHP), $" / {Mathf.RoundToInt(baseCtrl.maxHP)}"));
        }
        else
        {
            // 2. 체력 표시
            sb.Append(FormatStat("체력", Mathf.RoundToInt(baseCtrl.currentHP), $" / {Mathf.RoundToInt(baseCtrl.maxHP)}"));
            if (baseCtrl.MaxShield > 0f) sb.Append("\n" + FormatStat("보호막", Mathf.RoundToInt(baseCtrl.currentShield), $" / {Mathf.RoundToInt(baseCtrl.MaxShield)}"));
            sb.AppendLine();

            // 3. 작업 상태 or 주둔 병력
            if (baseCtrl.garrisonedUnits.Count > 0)
            {
                 sb.AppendLine($"<color=#c25a00>주둔: {baseCtrl.garrisonedUnits.Count}명</color>");
            }
            else
            {
                sb.AppendLine($"작업: {(baseCtrl.currentTask == BaseTask.Iron ? "철재" : baseCtrl.currentTask == BaseTask.Oil ? "기름" : "대기")}");
            }
        }
        
        int castles = SpawnManager.CastleCount(baseCtrl);
        if (castles > 0) sb.AppendLine($"수비병: <color=#24222c>{castles}명</color>");

        // 4. 할당된 일꾼 수
        sb.AppendLine($"일꾼: <color=#24222c>{baseCtrl.assignedWorkers.Count}</color>");

        ShowGenericInfo(BaseNames.Plain(baseCtrl), baseCtrl.icon, sb.ToString(), "");
    }


    // ========================================================================
    // 🛠️ [공용] 내부 정보 갱신 및 패널 활성화
    // ========================================================================
    private void ShowGenericInfo(string title, Sprite icon, string mainText, string bottomText, UnitController researchOf = null)
    {
        // 1. 패널 활성화 및 페이드 인. 이미 떠 있으면 내용만 바꾼다(매 프레임 갱신해도 깜박이지 않게).
        bool shown = panelRoot != null && panelRoot.activeSelf;
        if (panelRoot != null) panelRoot.SetActive(true);
        if (canvasGroup != null && !shown)
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeIn());
        }

        // 2. 데이터 바인딩
        if (nameText != null) nameText.text = title;
        if (unitIcon != null)
        {
            unitIcon.sprite = icon;
            unitIcon.enabled = (icon != null);
        }

        // 스탯 부분 (HTML 태그가 포함된 문자열 그대로 적용)
        if (statsText != null) statsText.text = mainText;

        // 하단 텍스트 (비용 등)
        if (costText != null) costText.text = bottomText;
        ShowResearch(researchOf);
        Grow();
    }

    // 그 유닛에 적용 중인 연구를 아이콘으로 늘어놓는다. 수치와 비용 사이에 둔다.
    private const float ICON = 30f, ICON_GAP = 4f;
    private RectTransform research;
    private readonly List<Image> researchIcons = new List<Image>();
    private readonly List<UpgradeData> applied = new List<UpgradeData>();
    private float researchHeight;

    private void ShowResearch(UnitController unit)
    {
        researchHeight = 0f;
        if (unit != null) RaceUpgrades.AppliedTo(unit, applied);
        else applied.Clear();
        applied.RemoveAll(d => d.icon == null);
        var stat = statsText != null ? statsText.transform.parent as RectTransform : null;
        if (stat == null || applied.Count == 0 && research == null) return;
        var data = stat.parent as RectTransform;
        if (research == null)
        {
            research = new GameObject("Area_Research", typeof(RectTransform)).GetComponent<RectTransform>();
            research.SetParent(data, false);
            research.SetSiblingIndex(stat.GetSiblingIndex() + 1);
        }
        research.gameObject.SetActive(applied.Count > 0);
        if (applied.Count == 0) return;

        float width = data.sizeDelta.x - 10f;
        int perRow = Mathf.Max(1, Mathf.FloorToInt((width + ICON_GAP) / (ICON + ICON_GAP)));
        for (int i = 0; i < applied.Count || i < researchIcons.Count; i++)
        {
            if (i >= researchIcons.Count)
            {
                var image = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
                image.transform.SetParent(research, false);
                image.raycastTarget = false;
                image.preserveAspect = true;
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(ICON, ICON);
                researchIcons.Add(image);
            }
            var icon = researchIcons[i];
            icon.gameObject.SetActive(i < applied.Count);
            if (i >= applied.Count) continue;
            icon.sprite = applied[i].icon;
            icon.rectTransform.anchoredPosition = new Vector2(i % perRow * (ICON + ICON_GAP), -(i / perRow) * (ICON + ICON_GAP));
        }
        int rows = (applied.Count + perRow - 1) / perRow;
        researchHeight = rows * (ICON + ICON_GAP) - ICON_GAP;
        research.sizeDelta = new Vector2(width, researchHeight);
    }

    // 헬퍼: 스탯 문자열 포맷팅
    string FormatStat(string label, float value, string suffix = "")
    {
        return $"<color={colorLabel}>{label}</color> <color={colorValue}>{value}{suffix}</color>";
    }

    public void HideInfo()
    {
        live = null;
        if (panelRoot != null) panelRoot.SetActive(false);
        if (canvasGroup != null) canvasGroup.alpha = 0f;
    }

    // 🌟 [신규] 유닛 실시간 정보 표시 (UnitController의 실제 스탯 사용)
    public void ShowDynamicUnitInfo(UnitController unit)
    {
        if (unit == null || unit.LinkedData == null) return;
        var shownData = unit.LinkedData; // 재사용된 몸에 다른 병사가 들어오면 닫는다
        Follow(() => { if (unit == null || unit.isDead || !unit.gameObject.activeInHierarchy || unit.LinkedData != shownData || Hidden(unit)) return false; ShowDynamicUnitInfo(unit); return true; });

        UnitData staticData = unit.LinkedData;
        if (UnitKinds.IsWork(unit.unitType)) { ShowWorkInfo(unit, staticData); return; }
        // 비용 정보는 변하지 않으므로 원본 데이터에서 가져옴
        string ironStr = $"<color={colorIron}>철재: {staticData.ironCost}</color>";
        string oilStr = staticData.oilCost > 0 ? $"   <color={colorOil}>기름: {staticData.oilCost}</color>" : "";
        string costInfo = $"{ironStr}{oilStr}";

        // 실시간 스탯: 버프와 연구가 반영된 값을 항목마다 한 줄씩
        StringBuilder sb = new StringBuilder();
        bool guard = UnitKinds.IsCastle(unit.unitType);
        AppendStats(sb, unit.unitType, guard ? "<color=#c25a00>무적</color>" : Gauge("체력", unit.currentHP, unit.maxHP, staticData.hp),
                    !guard && unit.maxShield > 0f ? Gauge("보호막", unit.currentShield, unit.maxShield, staticData.shield) : null,
                    unit.attackDamage, unit.defense, unit.moveSpeed, unit.attackRange, unit.attackCooldown, unit.detectRange, staticData,
                    unit.unitType == UnitType.Skeleton && unit.isRangedUnit ? 2.5f : staticData.attackRange);
        if (!UnitKinds.CannotAttack(unit.unitType) && !UnitKinds.IsWorker(unit.unitType)) AppendAir(sb, staticData);
        sb.Append($"\n{UnitKinds.SizeText(unit.unitType, unit.monarch)}{(unit.isMechanical ? " · 기계" : "")}");
        if (ArmyPower.Counts(unit)) sb.Append($"\n<color=#6b5d4f>전투력 {ArmyPower.Of(unit, 0f):0}</color>");
        // 생산하지 않고 소환되는 병사는 어디서 오는지 적는다.
        if (unit.unitType == UnitType.Skeleton)
        {
            sb.Append("\n<color=#6b5d4f>주술병이나 뼈의 성벽이 일으키는 언데드 병사</color>");
            costInfo = "<color=#6b5d4f>소환 유닛 · 비용과 인구 없음</color>";
        }

        // 공용 함수 호출하여 패널 갱신
        // 해골 궁수는 이름과 초상이 따로다.
        bool bow = unit.unitType == UnitType.Skeleton && unit.isRangedUnit;
        Sprite portrait = bow ? Resources.Load<Sprite>("LTArt/Icons/Unit_SkeletonArcher") : null;
        Sprite dressed = LineTacticsArt.Skins.UnitPortrait(unit);
        if (dressed != null) portrait = dressed;
        ShowGenericInfo(bow ? "해골 궁수" : staticData.unitName, portrait != null ? portrait : staticData.icon, sb.ToString(), costInfo, unit);
    }

    // 길목 건물: 공격 0, 사거리 0.5 같은 뜻 없는 수치는 빼고 하는 일을 적는다.
    private void ShowWorkInfo(UnitController unit, UnitData data)
    {
        var sb = new StringBuilder();
        sb.AppendLine(FormatStat("체력", Mathf.CeilToInt(unit.currentHP), $" / {Mathf.CeilToInt(unit.maxHP)}"));
        sb.AppendLine(FormatStat("방어력", unit.defense));
        if (unit.UnderConstruction) sb.AppendLine($"<color=#c25a00>건설 {unit.BuildPercent}% · {(unit.BeingBuilt ? "짓는 중" : unit.HasBuilder ? "일꾼 오는 중" : "일꾼 기다림")}</color>");
        if (unit.unitType == UnitType.Palisade)
            sb.Append("적 지상 유닛이 지나가지 못함\n<color=#6b5d4f>공중 유닛은 넘어감</color>");
        else if (unit.unitType == UnitType.Turret)
        {
            sb.AppendLine(FormatStat("공격력", unit.attackDamage));
            sb.Append(FormatStat("사거리", unit.attackRange));
            sb.Append("\n지상과 공중을 모두 쏨");
        }
        else
            sb.Append($"사거리 {RoadWorks.SHRINE_RADIUS} 안의 아군 보호막\n초당 {RoadWorks.SHRINE_RATE} 회복");

        string bottom = unit.CompareTag("Player") ? $"<color={colorIron}>철재: {data.ironCost}</color>   R 누른 뒤 클릭: 철거" : "적의 건물";
        ShowGenericInfo(data.unitName, data.icon, sb.ToString(), bottom);
    }

    // 유닛과 건물의 수치를 한 줄에 하나씩 쓴다.
    private void AppendStats(StringBuilder sb, UnitType type, string hp, string shield, float attack, float defense, float speed, float range, float cooldown, float sight,
                             UnitData origin = null, float originRange = 0f)
    {
        sb.AppendLine(hp);
        if (shield != null) sb.AppendLine(shield);
        if (UnitKinds.CannotAttack(type)) sb.AppendLine("<color=#c25a00>공격 불가</color>");
        else sb.AppendLine(Changed("공격력", attack, origin != null ? origin.attackDamage : attack));
        sb.AppendLine(Changed("방어력", defense, origin != null ? origin.defense : defense));
        sb.AppendLine(Changed("이동 속도", speed, origin != null ? origin.moveSpeed : speed));
        if (!UnitKinds.CannotAttack(type))
        {
            sb.AppendLine(Changed("사거리", range, origin != null ? originRange : range));
            sb.AppendLine(Changed("공격 간격", cooldown, origin != null ? origin.attackCooldown : cooldown, "초", true));
        }
        sb.Append(Changed("감지 범위", sight, origin != null ? origin.detectRange : sight));
    }

    // 원래 값과 다르면 "원래 값(+차이)"로 적는다. 좋아진 차이는 초록, 나빠진 차이는 빨강(공격 간격은 줄어야 좋다).
    private string Changed(string label, float now, float origin, string suffix = "", bool lowerIsBetter = false)
    {
        float diff = now - origin;
        if (Mathf.Abs(diff) < 0.005f) return FormatStat(label, Round(now), suffix);
        return $"<color={colorLabel}>{label}</color> <color={colorValue}>{Round(origin)}</color>{Difference(diff, lowerIsBetter)}<color={colorValue}>{suffix}</color>";
    }

    // 체력과 보호막: "남은 값 / 원래 최대(+차이)"
    private string Gauge(string label, float current, float max, float origin)
    {
        float diff = Mathf.Round(max) - Mathf.Round(origin);
        string now = $"<color={colorLabel}>{label}</color> <color={colorValue}>{Mathf.RoundToInt(current)} / {Mathf.RoundToInt(diff == 0f ? max : origin)}</color>";
        return diff == 0f ? now : now + Difference(diff, false);
    }

    private static float Round(float value) => Mathf.Round(value * 100f) / 100f;

    private static string Difference(float diff, bool lowerIsBetter) =>
        $"<color={(diff > 0f != lowerIsBetter ? "#1d6b32" : "#b02a1e")}>({(diff > 0f ? "+" : "-")}{Round(Mathf.Abs(diff))})</color>";

    private void AppendAir(StringBuilder sb, UnitData data)
    {
        string air = UnitKinds.AirText(data);
        sb.Append($"\n<color={(air == "대공 불가" ? "#b02a1e" : "#1d6b32")}>{air}</color>");
    }

    // 창의 높이를 글 줄 수에 맞춘다. 아래가 고정이라 위로 늘어난다.
    private const float ROW_NAME = 30f, GAP = 5f, MIN_HEIGHT = 160f;

    private void Grow()
    {
        if (statsText == null || costText == null) return;
        var stat = statsText.transform.parent as RectTransform;
        var cost = costText.transform.parent as RectTransform;
        var data = stat != null ? stat.parent as RectTransform : null;
        var info = data != null ? data.parent as RectTransform : null;
        if (info == null || cost == null) return;

        statsText.enableAutoSizing = costText.enableAutoSizing = false;
        statsText.fontSize = costText.fontSize = 18f;
        float width = data.sizeDelta.x - 2f * GAP - 10f;
        float statHeight = Mathf.Max(80f, Mathf.Ceil(statsText.GetPreferredValues(statsText.text, width, 0f).y) + 12f);
        float costHeight = string.IsNullOrEmpty(costText.text) ? 25f : Mathf.Max(25f, Mathf.Ceil(costText.GetPreferredValues(costText.text, width, 0f).y) + 12f);
        stat.sizeDelta = new Vector2(stat.sizeDelta.x, statHeight);
        cost.sizeDelta = new Vector2(cost.sizeDelta.x, costHeight);
        float height = ROW_NAME + statHeight + costHeight + 4f * GAP + (researchHeight > 0f ? researchHeight + GAP : 0f);
        data.sizeDelta = new Vector2(data.sizeDelta.x, height);
        info.sizeDelta = new Vector2(info.sizeDelta.x, Mathf.Max(MIN_HEIGHT, height + 10f));
    }

    IEnumerator FadeIn()
    {
        canvasGroup.blocksRaycasts = false; 
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * fadeSpeed;
            canvasGroup.alpha = t;
            yield return null;
        }
        canvasGroup.alpha = 1f;
    }
}