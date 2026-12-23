using UnityEngine;
using UnityEngine.SceneManagement;

// 봇 대 봇 경기를 돌린다: 내 편 자동 조작과 배속을 켜고, 끝나면 전적을 적고 다음 판을 시작한다.
public class ArenaRunner : MonoBehaviour
{
    private bool started, recorded;
    private float wait;

    // 연속 대전에서 다음 판이 저절로 시작될 때까지 남은 초(대기 중이 아니면 0)
    public static int Countdown { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        Arena.Running = false;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[Arena]", typeof(ArenaRunner));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Update()
    {
        var game = GameManager.I;
        if (game == null || !Arena.Enabled || GameSettings.MenuOpen) return;

        if (!game.isGameStarted)
        {
            // 연속 대전의 다음 판은 처음 누른 카드 그대로 시작한다(무작위는 판마다 새로 뽑는다).
            if (!Arena.HasNext || Arena.Played == 0) return;
            wait += Time.unscaledDeltaTime;
            if (wait < 0.5f) return;
            var lobby = FindFirstObjectByType<RaceSelectionUI>();
            if (lobby != null) lobby.OnClickRace(Arena.Race);
            else game.SelectRaceAndStart(Arena.Race);
            return;
        }

        if (!started)
        {
            started = true;
            Countdown = 0;
            if (!Arena.Running) Arena.Begin(Arena.Picked ?? game.playerRace.ToString());
            var bot = FindFirstObjectByType<PlayerBot>();
            if (bot != null) bot.autoPlay = true;
            Time.timeScale = Arena.Speed;
            wait = 0f;
        }

        if (!game.IsGameOver) return;
        if (!recorded)
        {
            recorded = true;
            wait = 0f;
            Arena.Record(game.PlayerWon);
        }
        if (!Arena.HasNext) { Arena.Running = false; Countdown = 0; return; }
        wait += Time.unscaledDeltaTime;
        Countdown = Mathf.Max(1, Mathf.CeilToInt(10f - wait));
        if (wait >= 10f) game.RestartGame(); // 결과표를 읽을 시간
    }
}
