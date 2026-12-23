using UnityEngine;

// 거점을 위치로 부른다. 플레이어 본진이 아래쪽이므로 "아래"가 우리 쪽이다.
public static class BaseNames
{
    public static string Of(BaseController b)
    {
        if (b == null) return "";
        if (!b.isOutpost) return b.CompareTag("Player") ? "아군 본진" : "적 본진";
        float y = b.transform.position.y;
        string place = y < -9f ? "아래" : y > 9f ? "위" : "중앙";
        int lane = LaneMap.LaneOf(b.transform.position.x);
        string side = lane < 0 ? "" : LaneMap.Name(lane) + " ";
        return (b.CompareTag("Player") ? "" : "적 ") + side + place + " 움막";
    }
}
