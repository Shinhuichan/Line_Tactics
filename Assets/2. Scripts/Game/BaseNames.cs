using UnityEngine;

// 거점을 화면 위치로 부른다. 가로 화면에서 플레이어 본진은 왼쪽이다.
public static class BaseNames
{
    public static string Of(BaseController b)
    {
        if (b == null) return "";
        if (!b.isOutpost) return b.CompareTag("Player") ? "아군 본진" : "적 본진";
        float y = b.transform.position.y;
        string place = y < -9f ? "왼쪽" : y > 9f ? "오른쪽" : "중앙";
        int lane = LaneMap.LaneOf(b.transform.position.x);
        string side = lane < 0 ? "" : LaneMap.Name(lane) + " ";
        return (b.CompareTag("Player") ? "" : "적 ") + side + place + " 움막";
    }
}
