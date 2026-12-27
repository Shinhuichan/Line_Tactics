using System.Collections.Generic;
using UnityEngine;

// 안드로이드 작은 창(PiP). 경기 중에 홈으로 나가면 게임이 작은 창으로 뜬다(Assets/Plugins/Android/PipActivity.java).
// 작은 창에서는 조작할 수 없으므로 화면의 창과 단추를 감추고 전장만 보인다.
[DefaultExecutionOrder(10000)] // 다른 화면이 창을 켠 뒤에 감춘다
public class Pip : MonoBehaviour
{
    public static bool Ready { get; private set; }  // 지금 홈으로 나가면 작은 창이 된다
    public static bool Active { get; private set; } // 지금 작은 창이다

    // 지켜보는 판은 작은 창에서도 멈추지 않는다. 직접 하는 혼자 판은 '자동 일시정지' 설정을 따른다.
    public static bool Watching => Ready && (Spectator.Active || Replay.Playing || Lab.Active || Arena.Enabled);

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaClass activity;
    private readonly List<Canvas> hidden = new List<Canvas>();
    private float next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("[Pip]", typeof(Pip));
        DontDestroyOnLoad(go);
    }

    private void Start()
    {
        try
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var current = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var type = current.Call<AndroidJavaObject>("getClass");
            if (type.Call<string>("getName") == "com.linetactics.PipActivity") activity = new AndroidJavaClass("com.linetactics.PipActivity");
        }
        catch (AndroidJavaException e) { Debug.LogWarning("작은 창을 쓸 수 없습니다: " + e.Message); }
        if (activity == null) enabled = false;
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= next)
        {
            next = Time.unscaledTime + 0.2f;
            var game = GameManager.I;
            Ready = game != null && game.isGameStarted && !game.IsGameOver;
            activity.SetStatic("wanted", Ready);
            Active = activity.GetStatic<bool>("inPip");
            if (Active)
                foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (canvas.enabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace) hidden.Add(canvas);
        }
        if (Active)
            foreach (var canvas in hidden) { if (canvas != null) canvas.enabled = false; }
        else if (hidden.Count > 0)
        {
            foreach (var canvas in hidden) if (canvas != null) canvas.enabled = true;
            hidden.Clear();
        }
    }
#endif
}
