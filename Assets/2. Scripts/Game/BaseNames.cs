using System.Collections.Generic;
using UnityEngine;

// 건물 이름은 정해 둔 본래 이름만 쓴다(성채, 왕성, 초소, 움막, 대성소, 성소 초소, 목책, 포탑, 신전).
// 맵과 알림처럼 밖에서 보일 때는 같은 건물을 구별할 번호를 붙이고, 정보창에는 이름만 적는다.
public static class BaseNames
{
    private static readonly Dictionary<Component, int> numbers = new Dictionary<Component, int>();
    private static readonly Dictionary<string, int> last = new Dictionary<string, int>();

    public static string Plain(BaseController b)
    {
        if (b == null) return "";
        if (!string.IsNullOrEmpty(b.baseName) && b.baseName != "Base") return b.baseName;
        bool angel = b.buildingRace == UnitRace.Angelic;
        return b.isOutpost ? (angel ? "성소 초소" : b.buildingRace == UnitRace.Demonic ? "움막" : "초소") : angel ? "대성소" : b.buildingRace == UnitRace.Demonic ? "왕성" : "성채";
    }

    public static string Of(BaseController b)
    {
        if (b == null) return "";
        string name = Plain(b);
        if (b.isOutpost) name += " " + Number(b, b.tag + name); // 본진은 하나라 번호가 없다
        return (b.CompareTag("Player") ? "" : "적 ") + name;
    }

    // 어느 편의 눈으로 부를 때: 그 편의 상대 건물에만 "적"을 붙인다(관전의 분대 칸).
    public static string For(BaseController b, string viewerTag)
    {
        string name = Of(b);
        if (b == null) return name;
        if (name.StartsWith("적 ")) name = name.Substring(2);
        return (b.CompareTag(viewerTag) ? "" : "적 ") + name;
    }

    // 길목 건물
    public static string Of(UnitController work, string name) =>
        (work.CompareTag("Player") ? "" : "적 ") + name + " " + Number(work, work.tag + name);

    // 처음 불릴 때(지은 차례) 번호를 받고 끝까지 유지한다.
    private static int Number(Component building, string kind)
    {
        if (numbers.TryGetValue(building, out int n)) return n;
        // 앞 판의 건물이 모두 사라졌으면 1번부터 다시 센다.
        bool alive = false;
        foreach (var key in numbers.Keys) if (key != null) { alive = true; break; }
        if (!alive) { numbers.Clear(); last.Clear(); }
        last.TryGetValue(kind, out n);
        last[kind] = ++n;
        numbers[building] = n;
        return n;
    }
}
