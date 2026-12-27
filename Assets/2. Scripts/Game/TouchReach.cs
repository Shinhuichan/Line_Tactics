using UnityEngine;
using UnityEngine.UI;

// 터치 기기에서 낮은 단추는 그림은 그대로 두고 누르는 영역만 위아래로 넓힌다.
// 위아래에 다른 단추가 있으면 사이의 절반까지만 넓혀 서로 겹치지 않는다.
public class TouchReach : MonoBehaviour
{
    private const float TALL = 80f, MOST = 18f; // 1920x1080 기준 크기
    private static readonly Vector3[] corners = new Vector3[4];

    private void Start()
    {
        if (!ScreenFit.Phone && !TouchInput.Active) return;
        var rect = (RectTransform)transform;
        var image = GetComponent<Image>();
        var canvas = GetComponentInParent<Canvas>();
        Rect own = rect.rect;
        float want = Mathf.Min((TALL - own.height) * 0.5f, MOST);
        if (image == null || canvas == null || want <= 0f) return;

        float above = want, below = want;
        foreach (var other in canvas.rootCanvas.GetComponentsInChildren<Button>())
        {
            if (other.gameObject == gameObject) continue;
            ((RectTransform)other.transform).GetWorldCorners(corners);
            Vector2 low = rect.InverseTransformPoint(corners[0]), high = rect.InverseTransformPoint(corners[2]);
            if (low.x >= own.xMax || high.x <= own.xMin) continue;
            if (low.y >= own.yMax - 0.5f) above = Mathf.Min(above, Mathf.Max(0f, low.y - own.yMax) * 0.5f);
            if (high.y <= own.yMin + 0.5f) below = Mathf.Min(below, Mathf.Max(0f, own.yMin - high.y) * 0.5f);
        }
        image.raycastPadding = new Vector4(0f, -below, 0f, -above); // 음수는 바깥으로 넓힌다
    }
}
