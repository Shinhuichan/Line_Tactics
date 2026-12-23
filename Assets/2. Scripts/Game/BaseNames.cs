using UnityEngine;

// 거점을 화면 위치로 부른다. 가로 화면에서 플레이어 본진은 왼쪽이다.
public static class BaseNames
{
    // 건물 데이터에 적힌 본래 이름(성채, 움막, 대성소, 성소 초소). 비어 있거나 임시 이름이면 종류에 맞춰 채운다.
    private static string Building(BaseController b)
    {
        if (!string.IsNullOrEmpty(b.baseName) && b.baseName != "Base") return b.baseName;
        bool angel = b.buildingRace == UnitRace.Angelic;
        return b.isOutpost ? (angel ? "성소 초소" : "움막") : angel ? "대성소" : "성채";
    }

    public static string Of(BaseController b)
    {
        if (b == null) return "";
        string name = Building(b);
        if (!b.isOutpost) return (b.CompareTag("Player") ? "아군 " : "적 ") + name;
        float y = b.transform.position.y;
        string place = y < -9f ? "왼쪽" : y > 9f ? "오른쪽" : "중앙";
        int lane = LaneMap.LaneOf(b.transform.position.x);
        string side = lane < 0 ? "" : LaneMap.Name(lane) + " ";
        return (b.CompareTag("Player") ? "" : "적 ") + side + place + " " + name;
    }
}
