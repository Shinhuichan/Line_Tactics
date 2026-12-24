using UnityEngine;

// 바꿀 수 있는 전투 단축키. 고른 키는 PlayerPrefs에 남는다.
public static class Hotkeys
{
    public enum Act { Advance, Retreat, Lane, Hold, HoldTop, HoldBottom, Work, Castle, Produce, Tower, Stance }

    public static readonly string[] Names = { "전진", "후퇴", "갈래 바꾸기", "맨 앞 버티기", "위쪽 버티기", "아래쪽 버티기", "길목 건물", "성채 유닛", "생산(누른 채 숫자)", "감시탑으로", "교전 방식" };
    private static readonly KeyCode[] DEFAULTS = { KeyCode.C, KeyCode.V, KeyCode.G, KeyCode.F, KeyCode.Q, KeyCode.E, KeyCode.R, KeyCode.T, KeyCode.Y, KeyCode.J, KeyCode.P };
    // 이동(WASD), 시야, 메뉴처럼 정해진 일을 하는 키는 고를 수 없다.
    private const string RESERVED = "WASDXBHIMZKNLUO";

    private static KeyCode[] keys;

    private static KeyCode[] Keys
    {
        get
        {
            if (keys != null) return keys;
            keys = (KeyCode[])DEFAULTS.Clone();
            for (int i = 0; i < keys.Length; i++)
                keys[i] = (KeyCode)PlayerPrefs.GetInt("lt.key." + i, (int)DEFAULTS[i]);
            return keys;
        }
    }

    public static KeyCode Get(Act act) => Keys[(int)act];
    public static bool Changed(Act act) => Get(act) != DEFAULTS[(int)act];
    public static string Name(Act act) => Get(act).ToString();
    public static bool Down(Act act) => Input.GetKeyDown(Get(act));

    // 쓸 수 없는 키면 false. 다른 기능이 쓰던 키를 고르면 서로 맞바꾼다.
    public static bool Set(Act act, KeyCode key)
    {
        if (key < KeyCode.A || key > KeyCode.Z || RESERVED.Contains(key.ToString())) return false;
        var all = Keys;
        for (int i = 0; i < all.Length; i++)
            if (all[i] == key && i != (int)act) all[i] = all[(int)act];
        all[(int)act] = key;
        Save();
        return true;
    }

    public static void Defaults()
    {
        keys = (KeyCode[])DEFAULTS.Clone();
        Save();
    }

    private static void Save()
    {
        for (int i = 0; i < keys.Length; i++) PlayerPrefs.SetInt("lt.key." + i, (int)keys[i]);
        PlayerPrefs.Save();
    }

    // 안내 문장 속 {전진} 같은 표시를 지금 키 이름으로 바꾼다.
    public static string Fill(string text) => text
        .Replace("{전진}", Name(Act.Advance)).Replace("{길목}", Name(Act.Work)).Replace("{위}", Name(Act.HoldTop))
        .Replace("{아래}", Name(Act.HoldBottom)).Replace("{생산}", Name(Act.Produce)).Replace("{감시탑}", Name(Act.Tower));
}
