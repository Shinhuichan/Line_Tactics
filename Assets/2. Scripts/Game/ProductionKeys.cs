using UnityEngine;

// 생산 단축키: Y를 누른 채 1~9, 0, -, = 를 누르면 그 번호의 생산 카드를 누른 것과 같다(Shift: 5개).
// 누르는 동안에만 카드에 번호가 보인다. 그동안 숫자키의 배속·분대 명령은 쉰다.
public static class ProductionKeys
{
    private static readonly KeyCode[] keys =
    {
        KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6,
        KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Minus, KeyCode.Equals,
    };
    private static readonly string[] names = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };

    public static bool Held => Input.GetKey(Hotkeys.Get(Hotkeys.Act.Produce));

    public static string Name(int unitIndex) => unitIndex >= 0 && unitIndex < names.Length ? names[unitIndex] : null;

    // 이번 프레임에 고른 생산 카드 번호. 없으면 -1.
    public static int Pressed()
    {
        if (!Held) return -1;
        for (int i = 0; i < keys.Length; i++)
            if (Input.GetKeyDown(keys[i])) return i;
        return -1;
    }
}
