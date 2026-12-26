using System.Collections.Generic;
using UnityEngine;
using TMPro;

// 🌟 [핵심 수정] Enum 정의를 이곳으로 이동 (모든 스크립트에서 참조 가능하도록)
public enum TacticalState { Defend, Attack, Siege }

public class TacticalCommandManager : SingletonBehaviour<TacticalCommandManager>
{
    protected override bool IsDontDestroy() => false;

    // 이 명령을 내리는 편. 적 편은 사람이 지휘하는 멀티 대전에서만 따로 만든다(봇은 EnemyBot을 쓴다).
    [System.NonSerialized] public string team = "Player";
    private static TacticalCommandManager rival;
    private static bool makingRival;

    // 사람 팀원의 명령을 처리하는 동안 그 팀원의 것(Seats)
    public static TacticalCommandManager Acting;
    [System.NonSerialized] public bool remote; // 다른 PC의 팀원 것. 이 화면은 건드리지 않는다

    public static TacticalCommandManager Remote(string tag)
    {
        makingRival = true;
        var made = new GameObject("[MateCommand " + tag + "]").AddComponent<TacticalCommandManager>();
        made.team = tag;
        made.remote = true;
        makingRival = false;
        made.UpdateRallyPoint();
        return made;
    }

    public static TacticalCommandManager Of(string tag)
    {
        if (Acting != null && Acting.team == tag) return Acting;
        if (tag != "Enemy") return I;
        if (!Versus.RivalHuman) return null;
        if (rival == null)
        {
            makingRival = true;
            rival = new GameObject("[RivalCommand]").AddComponent<TacticalCommandManager>();
            rival.team = "Enemy";
            makingRival = false;
            rival.UpdateRallyPoint();
        }
        return rival;
    }

    // 전진, 후퇴가 따라가는 지점들(내 본진부터 상대 본진까지)
    private List<Transform> Points => ConstructionManager.I == null ? null
        : team == "Player" && !remote ? ConstructionManager.I.tacticalPoints : ConstructionManager.I.PointsFrom(team, currentLane);

    [Header("현재 전술 상태")]
    public TacticalState currentState = TacticalState.Defend; 

    [Header("집결지 제어 (Rally Point)")]
    public int currentRallyIndex = 0; // 0 = 내 기지
    public Transform currentRallyPoint; // 실제 목표 Transform
    public int currentLane = 0; // 0 = 왼쪽, 1 = 오른쪽
    [System.NonSerialized] public bool retreating; // 마지막 명령이 후퇴면 도착할 때까지 싸움을 피한다

    [System.NonSerialized] public bool watching; // 분대에 없는 병력이 감시탑을 지키는 중
    [System.NonSerialized] public float issuedAt = -100f; // 마지막 전체 명령 시각

    // 감시탑으로 보내거나, 다시 누르면 원래 집결지로 돌린다.
    public void ToggleTower()
    {
        if (RoadPath.CrossOpen("Player") && Versus.Relay(NetCommand.Kind.Tower)) return;
        if (!watching && !RoadPath.CrossOpen(team))
        {
            ShowMessage("중앙 거점을 지어야 감시탑으로 갈 수 있습니다");
            if (team != "Player" || remote) return;
            // 지을 자리(지금 고른 갈래의 중앙)를 비춰 준다.
            var view = FindFirstObjectByType<VerticalScrollCamera>();
            if (view != null) view.JumpTo(currentLane == LaneMap.LEFT ? -LaneMap.LANE_X : LaneMap.LANE_X, 0f);
            return;
        }
        watching = !watching;
        issuedAt = Time.time;
        retreating = false;
        currentState = TacticalState.Defend;
        if (watching) Versus.Cue(team, Signals.Kind.Command, Watchtower.At(0));
        ShowMessage(watching ? "감시탑으로!" : "감시탑에서 복귀");
        UpdateUI();
    }

    void Update()
    {
        if (Versus.Puppet) return;
        if (watching && !RoadPath.CrossOpen(team)) { watching = false; UpdateUI(); }
    }

    [Header("UI 연결")]
    public TextMeshProUGUI statusText; 

    protected override void Awake()
    {
        if (!makingRival) base.Awake(); // 상대 편의 것은 싱글톤이 아니다
    }

    void Start()
    {
        if (team != "Player" || remote) return;
        UpdateRallyPoint();
        UpdateUI();
    }

    // 감시탑은 중앙 거점 줄에 있으므로, 거기서 나가면 중앙 자리를 기준으로 한 칸 옮긴다.
    private void LeaveTower()
    {
        if (!watching || ConstructionManager.I == null) return;
        var points = Points;
        for (int i = 0; i < points.Count; i++)
            if (Mathf.Abs(points[i].position.y) < 3f) currentRallyIndex = i;
        watching = false;
    }

    [System.NonSerialized] public bool advancing; // 마지막 이동 명령이 전진이었는가

    // ▶ [UI 버튼] 전진
    public void OrderAdvance()
    {
        if (this == I) FirstGuide.Advanced = true; // 더 갈 곳이 없어도 누른 것으로 친다(튜토리얼)
        if (ConstructionManager.I == null || Versus.Relay(NetCommand.Kind.Advance)) return;
        LeaveTower();
        advancing = true;
        
        if (currentRallyIndex < Points.Count - 1)
        {
            currentRallyIndex++;
            watching = false;
            retreating = false;
            issuedAt = Time.time;
            currentState = TacticalState.Defend; // 이동 시 기본 상태는 Defend
            UpdateRallyPoint();
            Announce();
            ShowMessage("전군 전진!");
        }
        else
        {
            ShowMessage("더 이상 전진할 수 없습니다!");
        }
    }

    // ◀ [UI 버튼] 후퇴
    public void OrderRetreat()
    {
        if (Versus.Relay(NetCommand.Kind.Retreat)) return;
        LeaveTower();
        advancing = false;
        if (currentRallyIndex > 0)
        {
            currentRallyIndex--;
            watching = false;
            retreating = true;
            issuedAt = Time.time;
            currentState = TacticalState.Defend;
            UpdateRallyPoint();
            Announce();
            ShowMessage("전군 후퇴!");
        }
    }

    // [UI 버튼] 전진, 후퇴, 확장 건설이 향할 갈래를 바꾼다.
    public void ToggleLane()
    {
        if (ConstructionManager.I == null || Versus.Relay(NetCommand.Kind.Lane)) return;
        currentLane = 1 - currentLane;
        issuedAt = Time.time; // 갈래를 바꾸는 것도 명령이다
        if (team == "Player" && !remote) ConstructionManager.I.SelectLane(currentLane);
        UpdateRallyPoint();
        ShowMessage($"{LaneMap.Name(currentLane)} 갈래");
    }

    public void SetRallyPointAt(Vector3 position)
    {
        if (ConstructionManager.I == null) return;
        int lane = ConstructionManager.I.LaneOfPoint(position, out int index);
        if (lane < 0) return;
        // 본진처럼 두 갈래에 모두 있는 지점이면 지금 갈래를 유지한다.
        if (Mathf.Abs(position.x) <= LaneMap.CENTER) lane = currentLane;
        if (lane != currentLane)
        {
            currentLane = lane;
            ConstructionManager.I.SelectLane(lane);
            currentRallyIndex = -1;
        }
        SetRallyPointByIndex(index);
    }

    // 🏰 [UI 버튼] 농성 토글
    public void ToggleSiegeMode()
    {
        if (Versus.Relay(NetCommand.Kind.Siege)) return;
        watching = false;
        advancing = false;
        if (currentState == TacticalState.Defend || currentState == TacticalState.Attack)
        {
            currentState = TacticalState.Siege;
            ShowMessage("현재 지역에서 농성 모드 돌입!");
        }
        else
        {
            currentState = TacticalState.Defend;
            ShowMessage("농성 해제! 진형을 유지합니다.");
        }
        UpdateUI();
    }

    // 🤖 [신규] 봇 전용: 특정 거점 인덱스로 즉시 이동 명령
    // Bot이 "아, 저기 Outpost가 지어졌으니 저기로 집결하자"라고 판단할 때 사용
    public void SetRallyPointByIndex(int index)
    {
        if (ConstructionManager.I == null) return;
        if (index < 0 || index >= ConstructionManager.I.tacticalPoints.Count) return;

        watching = false;
        // 이미 거기가 목표라면 무시 (중복 명령 방지)
        if (currentRallyIndex == index) return;

        advancing = index > currentRallyIndex && currentRallyIndex >= 0;
        currentRallyIndex = index;
        retreating = false;
        // 봇은 이동 시 기본적으로 Defend(진형 유지 이동) 상태를 유지
        if (currentState != TacticalState.Siege) 
        {
            currentState = TacticalState.Defend;
        }
        
        UpdateRallyPoint();
        Debug.Log($"🤖 Bot Command: Rally Point Moved to Index {index}");
    }

    // 🤖 [신규] 봇 전용 강제 명령 함수
    public void SetState(TacticalState newState)
    {
        if (Versus.Puppet) return;
        if (newState != TacticalState.Defend) watching = false;
        if (currentState == newState) return;

        currentState = newState;
        UpdateUI();
    }

    private void Announce()
    {
        if (currentRallyPoint != null) Versus.Cue(team, retreating ? Signals.Kind.Retreat : Signals.Kind.Command, currentRallyPoint.position);
    }

    void UpdateRallyPoint()
    {
        var points = Points;
        if (points != null && points.Count > 0) currentRallyPoint = points[Mathf.Clamp(currentRallyIndex, 0, points.Count - 1)];
        UpdateUI();
    }

    // 상대 PC와 관전 화면: 호스트가 보낸 상태를 그대로 보여 준다.
    public void Mirror(TacticalState state, int index, int lane, bool tower, bool back)
    {
        if (ConstructionManager.I != null && lane != currentLane) ConstructionManager.I.SelectLane(lane);
        currentState = state;
        currentLane = lane;
        currentRallyIndex = index;
        watching = tower;
        retreating = back;
        UpdateRallyPoint();
    }

    // 집결지에 거점이 있으면 그 건물 이름으로 부른다.
    private static string BaseAt(Vector3 point)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null && b.CompareTag("Player") && Vector2.Distance(b.transform.position, point) < 3f) return BaseNames.Of(b);
        return null;
    }

    void UpdateUI()
    {
        if (statusText != null)
        {
            string locName = "Unknown";
            if (watching) locName = "감시탑";
            else if (currentRallyPoint != null)
            {
                string raw = currentRallyPoint.name;
                locName = raw == "MyBase" ? Sides.Color(0) + " 본진" : raw == "EnemyBase" ? Sides.Color(1) + " 본진"
                        : BaseAt(currentRallyPoint.position) ?? LaneMap.Name(currentLane) + " 갈래";
            }
            
            string stateStr = "";
            switch (currentState)
            {
                case TacticalState.Defend: stateStr = "<color=green>이동/대기</color>"; break;
                case TacticalState.Siege: stateStr = "<color=orange>농성 중</color>"; break;
                case TacticalState.Attack: stateStr = "<color=red>진격</color>"; break;
            }

            statusText.text = $"전군 명령 → {locName} · {stateStr}"; // 한 줄. 아래에 갈래 칸이 있다
        }
    }

    void ShowMessage(string msg)
    {
        if (team != "Player" || remote) { Versus.Toast(team, msg); return; }
        if (UIManager.I != null) UIManager.I.ShowToast(msg);
        // 화면 알림 줄에 이미 나오므로, 지도 한가운데(감시탑 자리)에 한 번 더 띄우지 않는다.
        else if (FloatingTextManager.I != null) FloatingTextManager.I.ShowText(Vector3.zero, msg, Color.white, 40);
        Debug.Log(msg);
    }
}