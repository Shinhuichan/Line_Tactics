using TMPro;
using UnityEngine;

// 모드별 튜토리얼: 일반 대전의 규칙은 안다고 보고 달라지는 것만 알려 준다.
// 모드 화면에 처음 들어가면 한 번 묻고, 듣고 싶은 주제를 골라 듣는다.
public static class ModeGuide
{
    private static readonly string[] Keys = { "expedition", "daily", "protect", "challenge", "watch", "versus" };
    private static readonly string[] Names = { "원정", "오늘의 전장", "나를 지켜라!", "도전 과제", "BOT 대 BOT", "함께 하기" };

    private static readonly (string topic, string words)[][] Talks =
    {
        new[]
        {
            ("여섯 번의 전투", "여섯 판을 차례로 이기는 긴 여행이야. 뒤로 갈수록 적이 똑똑해진단다."),
            ("갈림길과 전장", "갈 곳마다 전장과 적 장수가 달라. 험한 길은 페널티를 안는 대신 전리품이 둘이야."),
            ("전리품과 사건", "이길 때마다 전리품을 골라 끝까지 지녀. 가끔 사건이 찾아오는데 지나쳐도 된단다."),
            ("재도전", "져도 원정 전체에서 딱 한 번은 다시 할 수 있어. 두 번 지면 처음부터야."),
            ("보상", "여섯 판을 모두 이기면 그 종족의 크리스마스 옷을 받는단다."),
        },
        new[]
        {
            ("오늘의 규칙", "날마다 종족과 특별한 규칙이 정해져. 하루 동안은 모두 똑같아."),
            ("기록과 연속 승리", "가장 빨리 이긴 시간이 남고, 날마다 이기면 연속 승리가 쌓여."),
        },
        new[]
        {
            ("본진이 없어", "이번엔 큰 성이 없어. 병사와 일꾼은 맵 밖의 길에서 걸어 들어온단다."),
            ("군주와 호위", "군주가 쓰러지면 끝이야. 군주는 네 마음대로 못 움직이고, 호위가 지켜 줘."),
            ("거점 이동", "군주는 5분마다 다른 거점으로 가. 가기 전에 길을 미리 지켜 두렴."),
            ("낮과 밤", "5분마다 낮과 밤이 바뀌어. 그때마다 호위가 다시 채워진단다."),
            ("지원 고르기", "적 대장을 쓰러뜨리면 원군, 보급, 회복 중 하나를 고를 수 있어."),
            ("적의 길", "적은 여러 길에서 와. 시간이 지나면 길이 더 열리니 조심해."),
        },
        new[]
        {
            ("특별 규칙", "과제마다 평소와 다른 규칙이 하나 있어. 목록에서 읽고 고르렴."),
            ("성공 기록", "이긴 과제에는 난이도가 남아. 열 개를 모두 깨면 로비에 도장이 생겨."),
        },
        new[]
        {
            ("구경하기", "BOT끼리 싸우는 걸 구경해. 명령은 못 내리지만 카메라와 배속은 마음대로야."),
            ("시야와 그래프", "어느 편 눈으로 볼지 고를 수 있고, 그래프로 누가 센지 볼 수 있어."),
        },
        new[]
        {
            ("방 만들고 들어가기", "한 사람이 방을 만들고 코드를 알려 주면 친구가 들어올 수 있어."),
            ("팀과 관전", "둘씩 팀을 짤 수도 있고, 구경만 할 수도 있어."),
            ("핑과 항복", "핑으로 친구에게 신호를 보내. 팀전 항복은 함께 투표해야 해."),
        },
    };

    private static GameObject popup;
    public static bool Open => popup != null;

    public static int Index(string key) => System.Array.IndexOf(Keys, key);

    // 처음 들어왔을 때 한 번만 묻는다. 창이 다시 그려져도 열린 창은 그대로 둔다.
    public static void Offer(Transform canvas, int mode)
    {
        if (popup != null || PlayerPrefs.GetInt("lt.tut.mode." + Keys[mode], 0) == 1) return;
        Ask(canvas, mode);
    }

    public static void Close()
    {
        if (popup != null) Object.Destroy(popup);
        popup = null;
    }

    private static Transform Window(Transform canvas, float tall)
    {
        Close();
        var back = Ltk.Box(canvas, 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.55f), false);
        var all = back.rectTransform;
        all.anchorMin = Vector2.zero;
        all.anchorMax = Vector2.one;
        all.offsetMin = all.offsetMax = Vector2.zero;
        back.raycastTarget = true; // 아래 단추가 눌리지 않게
        popup = back.gameObject;
        var area = Ltk.Area(back.transform, 0f, 0f, 900f, tall);
        area.anchorMin = area.anchorMax = area.pivot = new Vector2(0.5f, 0.5f);
        area.anchoredPosition = Vector2.zero;
        Ltk.Box(area, 0f, 0f, 900f, tall, Ltk.Ink);
        var box = Ltk.Box(area, 6f, 6f, 888f, tall - 12f, Ltk.Paper).transform;
        ProfileUI.Picture(box, 24f, 24f, 150f, Profile.Lord(UnitRace.Humanic));
        return box;
    }

    private static void Words(Transform box, string text)
    {
        var words = Ltk.Text(box, 200f, 30f, 660f, 140f, text, 24f, Ltk.Ink, TextAlignmentOptions.Left);
        words.textWrappingMode = TextWrappingModes.Normal;
    }

    private static void Seen(int mode)
    {
        PlayerPrefs.SetInt("lt.tut.mode." + Keys[mode], 1);
        PlayerPrefs.Save();
    }

    public static void Ask(Transform canvas, int mode)
    {
        var box = Window(canvas, 300f);
        Words(box, $"'{Names[mode]}' 이야기를 들을래?");
        Ltk.Button(box, 200f, 196f, 260f, 66f, "응, 알려 줘", Ltk.Gold, Ltk.Ink, () => Topics(canvas, mode), 26f);
        Ltk.Button(box, 480f, 196f, 260f, 66f, "이건 알아", Ltk.Card, Ltk.Ink, () => { Seen(mode); Close(); }, 26f);
    }

    private static void Topics(Transform canvas, int mode)
    {
        Seen(mode);
        var talks = Talks[mode];
        float tall = 300f + (talks.Length + 1) / 2 * 76f;
        var box = Window(canvas, tall);
        Words(box, "듣고 싶은 것을 골라 보렴.");
        for (int i = 0; i < talks.Length; i++)
        {
            int index = i;
            Ltk.Button(box, 40f + i % 2 * 410f, 196f + i / 2 * 76f, 396f, 64f, talks[i].topic, Ltk.Card, Ltk.Ink,
                       () => Talk(canvas, mode, index), 24f);
        }
        Ltk.Button(box, 320f, tall - 92f, 250f, 62f, "다 들었어", Ltk.Gold, Ltk.Ink, Close, 24f);
    }

    private static void Talk(Transform canvas, int mode, int index)
    {
        var box = Window(canvas, 300f);
        Words(box, Talks[mode][index].words);
        Ltk.Button(box, 320f, 196f, 260f, 66f, "다른 것도 들을래", Ltk.Gold, Ltk.Ink, () => Topics(canvas, mode), 24f);
    }

    // 게임을 처음 켰을 때 튜토리얼을 할지 한 번만 묻는다.
    public static void Welcome(Transform canvas, System.Action start)
    {
        if (popup != null || PlayerPrefs.GetInt("lt.tut.asked", 0) == 1 || Practice.DoneCount > 0) return;
        var box = Window(canvas, 300f);
        Words(box, "처음 왔구나! 내가 하나씩 알려 줄까?");
        void Answer()
        {
            PlayerPrefs.SetInt("lt.tut.asked", 1);
            PlayerPrefs.Save();
            Close();
        }
        Ltk.Button(box, 200f, 196f, 260f, 66f, "응, 알려 줘", Ltk.Gold, Ltk.Ink, () => { Answer(); start(); }, 26f);
        Ltk.Button(box, 480f, 196f, 260f, 66f, "괜찮아", Ltk.Card, Ltk.Ink, Answer, 26f);
    }
}
