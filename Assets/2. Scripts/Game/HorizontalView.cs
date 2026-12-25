using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// 맵을 가로로 본다. 게임 계산은 그대로 두고 카메라만 90도 돌린다: 아군은 왼쪽, 적은 오른쪽.
// 월드에 놓인 체력바와 이름표는 화면에서 바로 서도록 함께 돌린다.
public class HorizontalView : MonoBehaviour
{
    public const float ROLL = 90f, SIZE = 28f, SHIFT = 6f, HALF_LENGTH = 50f;
    private const float PHONE_SIZE = 1.07f, PHONE_SHIFT = 7.5f;

    private readonly Dictionary<Transform, float> heights = new Dictionary<Transform, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var view = Camera.main;
        if (view == null || !view.orthographic) return;
        view.transform.rotation = Quaternion.Euler(0f, 0f, ROLL);
        // 휴대폰은 조작 창을 키우므로 지도를 조금 작게, 위로 올려 아래 갈래가 가리지 않게 한다.
        view.orthographicSize = ScreenFit.Phone ? SIZE * PHONE_SIZE : SIZE;
        var at = view.transform.position;
        // 화면 아래 조작 창에 아래 갈래가 가리지 않게 카메라를 화면 아래쪽(+x)으로 내린다.
        view.transform.position = new Vector3(ScreenFit.Phone ? PHONE_SHIFT : SHIFT, 0f, at.z);
        var scroller = view.GetComponent<VerticalScrollCamera>();
        if (scroller != null)
        {
            float room = Mathf.Max(0f, HALF_LENGTH - view.orthographicSize * view.aspect);
            scroller.minY = -room;
            scroller.maxY = room;
        }
        var go = new GameObject("[HorizontalView]", typeof(HorizontalView));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void LateUpdate()
    {
        var view = Camera.main;
        if (view == null) return;
        Quaternion turn = view.transform.rotation;
        Vector3 up = view.transform.up;

        foreach (var unit in UnitController.activeUnits)
            if (unit != null && unit.hpSlider != null) Stand(unit.transform, unit.hpSlider.transform, turn, up);

        foreach (var b in BaseController.activeBases)
        {
            if (b == null) continue;
            if (b.hpSlider != null) Stand(b.transform, b.hpSlider.transform, turn, up);
            if (b.constructionSlider != null) Stand(b.transform, b.constructionSlider.transform, turn, up);
            // 아군 이름표는 자원 줄이 있어 두 줄이므로 반 줄만큼 더 내려 건물을 가리지 않게 한다.
            float extra = b.isConstructed && b.CompareTag("Player") ? 0.5f : 0f;
            Tag(b.transform, "NameTag", -((b.isOutpost ? 2.2f : 3.6f) + extra), turn, up);
            Tag(b.transform, "HoldTag", b.isOutpost ? 2.4f : 4f, turn, up);
        }
    }

    // 주인 위쪽(화면 기준)에 같은 거리로 둔다.
    private void Stand(Transform owner, Transform bar, Quaternion turn, Vector3 up)
    {
        var canvas = bar.GetComponentInParent<Canvas>();
        var part = canvas != null && canvas.transform != owner && canvas.transform.IsChildOf(owner) ? canvas.transform : bar;
        if (!heights.TryGetValue(part, out float height))
            heights[part] = height = Vector3.Distance(part.position, owner.position);
        part.SetPositionAndRotation(owner.position + up * height, turn);
    }

    private static void Tag(Transform owner, string name, float height, Quaternion turn, Vector3 up)
    {
        var tag = owner.Find(name);
        if (tag != null) tag.SetPositionAndRotation(owner.position + up * height, turn);
    }
}
