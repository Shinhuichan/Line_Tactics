using UnityEngine;
using UnityEngine.SceneManagement;

// 배경음악: 로비, 봇 대 봇 관전, 그리고 내가 고른 종족마다 다른 곡. 바뀔 때는 천천히 넘어간다.
// 곡은 Resources/BGM의 wav이며 ArtSource/bgm.py로 만든다. 같은 이름으로 덮어쓰면 곡이 바뀐다.
public class Music : MonoBehaviour
{
    private const float FADE = 1.5f, LEVEL = 0.55f, CUT = 0.3f;
    private readonly AudioSource[] decks = new AudioSource[2];
    private int live;
    private string playing = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("[Music]", typeof(Music));
        DontDestroyOnLoad(go); // 다시 시작해도 음악이 끊기지 않는다.
    }

    private void Awake()
    {
        for (int i = 0; i < 2; i++)
        {
            decks[i] = gameObject.AddComponent<AudioSource>();
            decks[i].playOnAwake = false;
            decks[i].loop = true;
            decks[i].volume = 0f;
            decks[i].ignoreListenerPause = true;
        }
    }

    private static string Wanted()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted) return "lobby";
        if (game.IsGameOver && !Arena.Enabled && !Versus.Onlooker) return game.PlayerWon ? "victory" : "defeat";
        if (Arena.Enabled || Versus.Onlooker) return "spectator";
        if (Modes.Active) return Modes.Current == Modes.Kind.Daily ? "daily" : Modes.Current == Modes.Kind.Protect ? "protect" : "expedition";
        return game.playerRace == UnitRace.Demonic ? "demonic" : game.playerRace == UnitRace.Angelic ? "angelic" : "humanic";
    }

    private static bool Result(string song) => song == "victory" || song == "defeat";

    private static float Full(string song) =>
        GameSettings.Muted || !Application.isFocused ? 0f : // 창이 뒤에 있으면 조용히
        GameSettings.Music * (Result(song) ? 1f : LEVEL);

    private void Update()
    {
        string wanted = Wanted();
        if (wanted != playing)
        {
            var clip = Resources.Load<AudioClip>("BGM/" + wanted);
            playing = wanted;
            live = 1 - live;
            decks[live].clip = clip;
            decks[live].loop = !Result(wanted); // 결과 곡은 한 번만
            decks[live].volume = Result(wanted) ? Full(wanted) : 0f; // 결과 곡은 첫 음부터 들려야 한다
            if (clip != null) decks[live].Play();
        }

        // 배속이나 일시정지와 상관없이 실제 시간으로 바꾼다.
        float full = Full(playing), fade = Result(playing) ? CUT : FADE; // 결과 곡이 나오면 배경음악은 빨리 뺀다
        for (int i = 0; i < 2; i++)
        {
            float goal = i == live ? full : 0f;
            decks[i].volume = Mathf.MoveTowards(decks[i].volume, goal, Time.unscaledDeltaTime / fade * Mathf.Max(0.2f, full));
            if (i != live && decks[i].volume <= 0f && decks[i].isPlaying) decks[i].Stop();
        }
    }
}
