using UnityEngine;

// 처음 하는 사람을 위한 한 줄 안내. 직접 플레이에서 화면 위쪽에 지금 해 볼 일 하나만 보여 준다.
public static class FirstGuide
{
    private const string KEY = "lt.guide";
    public static bool Advanced; // 이번 경기에서 전진 명령을 내렸는가
    public static bool UsedHotkey, UsedMap;
    private static readonly bool[] done = new bool[11];
    private static readonly string[] steps =
    {
        "일꾼을 1명 더 생산해 보세요 (아래 생산 버튼)",
        "병사를 생산해 보세요",
        "대기 병력 아이콘을 분대 칸에 끌어 놓아 보세요",
        "거점을 하나 확장해 보세요",
        "자원이 두 배인 중앙 거점을 지어 보세요",
        "{감시탑} 키를 눌러 새로 열린 연결 길의 감시탑에 병력을 보내 보세요",
        "{위} 또는 {아래} 키를 눌러 맨 앞 거점에서 버티기를 해 보세요",
        "{전진} 키를 눌러 분대를 전진시켜 보세요",
        "{길목} 키를 눌러 거점 옆 길목에 건물을 지어 보세요 (일꾼이 가서 짓습니다)",
        "{생산} 키를 누른 채 숫자키로 생산해 보세요 (누르는 동안 카드에 번호가 보입니다)",
        "마우스 휠로 확대한 뒤, 왼쪽 위 작은 지도를 눌러 이동해 보세요",
    };

    public static bool On => PlayerPrefs.GetInt(KEY, 1) == 1;
    public static void Restart() { PlayerPrefs.SetInt(KEY, 1); NewGame(); }
    private static void Off() => PlayerPrefs.SetInt(KEY, 0);

    public static void NewGame()
    {
        Advanced = UsedHotkey = UsedMap = false;
        System.Array.Clear(done, 0, done.Length);
    }

    private static bool Reached(int step)
    {
        switch (step)
        {
            case 0: return MatchStats.Sides[0].workers > 0;
            case 1: return MatchStats.Sides[0].army > 0;
            case 2:
                foreach (var u in UnitController.activeUnits)
                    if (u != null && u.CompareTag("Player") && u.squadSlot >= 0) return true;
                return false;
            case 3: return BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.CompareTag("Player"));
            case 4: return BaseController.activeBases.Exists(b => b != null && b.isOutpost && b.CompareTag("Player") && ConstructionManager.IsCenter(b.transform.position));
            case 5: return TacticalCommandManager.I != null && TacticalCommandManager.I.watching || Watchtower.Owner[0] == 0;
            case 6: return LaneHold.IsHeld(0) || LaneHold.IsHeld(1);
            case 7: return Advanced;
            case 8: return MatchStats.Sides[0].works > 0;
            case 9: return UsedHotkey || TouchInput.Active; // 터치에는 생산 단축키가 없다
            default: return UsedMap;
        }
    }

    // 지금 보여 줄 단계. 다 마쳤으면 -1.
    public static int Current()
    {
        for (int i = 0; i < steps.Length; i++)
        {
            if (!done[i] && Reached(i))
            {
                done[i] = true;
                Signals.Raise(Signals.Kind.Command, new Vector3(0f, -200f, 0f)); // 소리만(깃발은 화면 밖)
            }
        }
        for (int i = 0; i < steps.Length; i++)
            if (!done[i]) return i;
        return -1;
    }

    // 그린 높이를 돌려준다. 알림은 그만큼 아래에서 시작한다.
    public static float Draw(float width, float top)
    {
        var plain = new GUIStyle(GUI.skin.label) { wordWrap = true };
        string course = Practice.Line ?? Challenge.Line;
        if (course != null) // 연습과 도전 중에는 이 자리에 과제를 보여 준다.
        {
            float tall = Mathf.Max(40f, plain.CalcHeight(new GUIContent(course), 700f) + 10f);
            float from = (width - 720f) * 0.5f;
            HudBlock.Add(new Rect(from, top, 720f, tall));
            GUI.Box(new Rect(from, top, 720f, tall), "");
            GUI.Label(new Rect(from + 12f, top + 5f, 700f, tall - 8f), course, plain);
            return tall + 6f;
        }
        if (Practice.Active || !On) return 0f;
        int step = Current();
        if (step < 0) { Off(); return 0f; }
        float left = (width - 820f) * 0.5f;
        // 글꼴이나 화면에 따라 한 줄에 안 들어가면 줄을 바꿔 상자를 키운다. 글자는 자르지 않는다.
        var words = new GUIStyle(GUI.skin.label) { wordWrap = true };
        string text = $"{step + 1}/{steps.Length}  {Hotkeys.Fill(steps[step])}";
        float height = Mathf.Max(40f, words.CalcHeight(new GUIContent(text), 590f) + 10f);
        HudBlock.Add(new Rect(left, top, 610f, height));
        GUI.Box(new Rect(left, top, 610f, height), "");
        GUI.Label(new Rect(left + 12f, top + 5f, 590f, height - 8f), text, words);
        if (HudBlock.Button(new Rect(left + 616f, top, 110f, 40f), "건너뛰기")) done[step] = true;
        if (HudBlock.Button(new Rect(left + 732f, top, 88f, 40f), "끄기")) Off();
        return height + 6f;
    }
}
