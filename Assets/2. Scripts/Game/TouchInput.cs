using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// 휴대폰과 터치 화면의 입력. 마우스로 하던 일을 손가락으로 할 수 있게 한다.
//   누르기 = 왼쪽 클릭, 길게 누르기 = 오른쪽 클릭(취소, 집결지), 끌기 = 지도 옮기기, 두 손가락 = 확대·축소
// EventSystem(-1000)보다 먼저 돌아, 단추가 눌림을 받을 때 이미 길게 누르기인지 알 수 있다.
[DefaultExecutionOrder(-1100)]
public class TouchInput : MonoBehaviour
{
    private static readonly TouchGesture gesture = new TouchGesture();
    private static TouchInput instance;
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    // 휴대폰이거나, 터치 화면을 한 번이라도 손으로 눌렀다.
    public static bool Active { get; private set; }

    public static bool Holding => Active && gesture.Down && gesture.Long && !gesture.OnUI;
    public static bool LongPressed => Active && gesture.Long;
    public static Vector2 Pan => Active ? gesture.Pan : Vector2.zero;
    public static float Pinch => Active ? gesture.Pinch : 1f;
    public static Vector2 Center => gesture.At;
    // 전장에 손가락을 대고 있다
    public static bool Dragging => Active && gesture.Down && !gesture.OnUI;

    // 전장을 누른 프레임인지: 마우스는 왼쪽 단추, 손가락은 짧게 눌렀다 뗀 때
    public static bool Clicked => Active ? gesture.Tapped : Input.GetMouseButtonDown(0);
    // 마우스는 오른쪽 단추, 손가락은 전장을 길게 누른 때
    public static bool AltClicked => Active ? gesture.LongNow && !gesture.OnUI : Input.GetMouseButtonDown(1);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Active = Application.isMobilePlatform;
        if (Active) Application.targetFrameRate = 60; // 휴대폰의 처음 값은 30이다
        if (instance != null) return;
        var go = new GameObject("[Touch]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TouchInput>();
    }

    // 휴대폰은 앱을 뒤로 보낸 채 그대로 끝내기도 하므로, 나갈 때 설정을 저장한다.
    private void OnApplicationPause(bool away) { if (away) PlayerPrefs.Save(); }

    // 경기 중에는 손을 대지 않아도(봇 대 봇 관전 등) 화면이 꺼지지 않는다. 대전 중에는 Versus가 맡는다.
    private bool awake;
    private void KeepAwake()
    {
        if (Versus.Active) { awake = false; return; }
        var game = GameManager.I;
        bool playing = Application.isMobilePlatform && game != null && game.isGameStarted && !game.IsGameOver && Time.timeScale > 0f;
        if (playing == awake) return;
        awake = playing;
        Screen.sleepTimeout = playing ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
    }

    private void Update()
    {
        KeepAwake();
        int fingers = 0;
        Vector2 first = Vector2.zero, second = Vector2.zero;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            // 한 프레임 안에 눌렀다 뗀 것도 놓치지 않는다(다음 프레임에 누르기로 본다).
            if (t.phase == TouchPhase.Canceled || t.phase == TouchPhase.Ended && gesture.Down) continue;
            if (fingers == 0) first = t.position;
            else if (fingers == 1) second = t.position;
            fingers++;
        }
        if (fingers > 0) Active = true;
        // 터치 화면이 있는 PC: 마우스를 다시 쓰면 마우스 조작으로 돌아간다.
        else if (!Application.isMobilePlatform && Input.touchCount == 0 && !gesture.Down &&
                 (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.mouseScrollDelta.y != 0f)) Active = false;
        if (!Active) return;

        bool starting = fingers > 0 && !gesture.Down;
        float slop = Mathf.Max(12f, Screen.height * 0.02f); // 손가락은 가만히 있어도 조금 움직인다
        gesture.Step(fingers, first, second, Time.unscaledTime, starting && OverUI(first), slop);
    }

    private static bool OverUI(Vector2 at)
    {
        if (HudBlock.Over(at) || MiniMap.Blocks(at)) return true;
        var events = EventSystem.current;
        if (events == null) return false;
        hits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = at }, hits);
        return hits.Count > 0;
    }
}
