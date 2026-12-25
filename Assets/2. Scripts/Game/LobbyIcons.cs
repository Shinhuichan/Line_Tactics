using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 대기실의 프로필 아이콘. 사람이 있으면 그 사람의 그림, 빈자리는 빈 테두리.
// 새로 들어온 아이콘은 그 자리에서 튀어 오른다.
public static class LobbyIcons
{
    private static readonly Dictionary<string, string> shown = new Dictionary<string, string>(); // 자리 → 보인 아이콘

    public static void Forget() => shown.Clear();

    // place는 자리를 가리키는 이름, id는 아이콘 id. person이 false면 빈 테두리에 words를 적는다.
    public static void Draw(Transform parent, float x, float y, float size, string place, bool person, string id, string words = "")
    {
        Ltk.Box(parent, x, y, size, size, person ? Ltk.Purple : new Color(Ltk.Ink.r, Ltk.Ink.g, Ltk.Ink.b, 0.35f));
        var inner = Ltk.Box(parent, x + 3f, y + 3f, size - 6f, size - 6f, person ? Ltk.Cream : Ltk.Shade);
        if (!person)
        {
            if (words.Length > 0) Ltk.Text(parent, x, y + size * 0.5f - 13f, size, 26f, words, 18f, Ltk.Ink, TMPro.TextAlignmentOptions.Center);
            shown.Remove(place);
            return;
        }
        var picture = new GameObject("Profile", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        picture.transform.SetParent(inner.transform, false);
        var rect = picture.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        picture.texture = Profile.Picture(id);
        picture.raycastTarget = false;
        if (shown.TryGetValue(place, out var before) && before == id) return;
        shown[place] = id;
        picture.gameObject.AddComponent<Pop>();
    }

    private class Pop : MonoBehaviour
    {
        private float age;
        private void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / 0.3f);
            // 0에서 조금 넘쳤다가 제 크기로 돌아온다.
            transform.localScale = Vector3.one * (t < 0.7f ? Mathf.Lerp(0.2f, 1.2f, t / 0.7f) : Mathf.Lerp(1.2f, 1f, (t - 0.7f) / 0.3f));
            if (t >= 1f) Destroy(this);
        }
    }
}
