using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TimeManager : SingletonBehaviour<TimeManager>
{
    protected override bool IsDontDestroy() => false;

    [Header("UI References")]
    public TextMeshProUGUI txtSpeed;
    public Image pauseIcon;
    public Image playIcon;

    private float previousTimeScale = 1f;
    private int speedIndex = 0;
    private readonly float[] speeds = { 1f, 2f, 4f, 8f }; // 배속 단계(직접 플레이와 봇 대 봇 공통)

    void Start()
    {
        UpdateUI();
    }

    // 직접 플레이 중에 다른 창으로 넘어가면 멈춘다. 돌아와서 Space로 계속한다.
    void OnApplicationFocus(bool focused)
    {
        if (focused || Arena.Enabled || Versus.Active || Time.timeScale == 0f || Pip.Watching) return;
        if (PlayerPrefs.GetInt("lt.autopause", 1) != 1) return; // 자동 일시정지를 끈 경우
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver) return;
        TogglePause();
    }

    void Update()
    {
        // 시작 전과 결과 화면에서는 단축키로 시간이 움직이면 안 된다.
        if (GameManager.I == null || !GameManager.I.isGameStarted || GameManager.I.IsGameOver || GameSettings.MenuOpen) return;
        // 단축키 입력 (Space: 일시정지 토글, Tab: 배속 변경)
        if (Input.GetKeyDown(KeyCode.Space)) TogglePause();
        if (Versus.Active) return; // 멀티 대전은 늘 1배속이다
        if (Input.GetKeyDown(KeyCode.Tab)) CycleSpeed();
        
        if (ProductionKeys.Held) return; // Y를 누른 동안 숫자키는 생산에 쓴다

        // 숫자키 1~4로 배속 직접 지정
        if (Input.GetKeyDown(KeyCode.Alpha1)) SetSpeed(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetSpeed(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SetSpeed(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SetSpeed(3);
    }

    public void TogglePause()
    {
        if (Versus.Active)
        {
            if (Versus.Refereeing) return;
            // 관전자는 멈출 수 없다. 상대 PC는 호스트에 부탁한다.
            if (!Versus.Relay(NetCommand.Kind.Pause)) Versus.TogglePause("Player");
            return;
        }
        if (Time.timeScale > 0)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0;
            Signals.Raise(Signals.Kind.Pause, Vector3.zero);
        }
        else
        {
            Time.timeScale = previousTimeScale;
            Signals.Raise(Signals.Kind.Resume, Vector3.zero);
        }
        UpdateUI();
    }

    public void CycleSpeed()
    {
        if (Versus.Active) return;
        if (Time.timeScale == 0) Time.timeScale = previousTimeScale; // 일시정지 해제

        bool down = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        speedIndex = (speedIndex + (down ? speeds.Length - 1 : 1)) % speeds.Length;
        Time.timeScale = speeds[speedIndex];
        previousTimeScale = Time.timeScale;
        UpdateUI();
    }

    public void SetSpeed(int index)
    {
        if (index < 0 || index >= speeds.Length || Versus.Active) return;
        speedIndex = index;
        Time.timeScale = speeds[index];
        previousTimeScale = Time.timeScale;
        UpdateUI();
    }

    void UpdateUI()
    {
        if (txtSpeed) txtSpeed.text = Time.timeScale == 0 ? "PAUSED" : $"x{Time.timeScale}";
        
        // 아이콘 교체 (선택 사항)
        if (pauseIcon && playIcon)
        {
            bool isPaused = Time.timeScale == 0;
            pauseIcon.enabled = !isPaused;
            playIcon.enabled = isPaused;
        }
    }
}