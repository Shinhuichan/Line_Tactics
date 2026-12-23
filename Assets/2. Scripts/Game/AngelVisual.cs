using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 엔젤릭의 보호막, 빛날개, 고치를 눈에 보이게 그린다.
public class AngelVisual : MonoBehaviour
{
    private class Look { public SpriteRenderer bubble; public readonly List<SpriteRenderer> wings = new List<SpriteRenderer>(); }

    private readonly Dictionary<UnitController, Look> looks = new Dictionary<UnitController, Look>();
    private Sprite bubble, dot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode) =>
        SceneManager.MoveGameObjectToScene(new GameObject("[AngelVisual]", typeof(AngelVisual)), scene);

    private void Awake()
    {
        bubble = Circle(0.12f);
        dot = Circle(1f);
    }

    // 가장자리가 진한 둥근 빛. fill이 1이면 속까지 찬다.
    private static Sprite Circle(float fill)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                float a = d > 1f ? 0f : Mathf.Max(fill, Mathf.InverseLerp(0.7f, 1f, d));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static SpriteRenderer Make(Transform parent, Sprite sprite, int order)
    {
        var renderer = new GameObject("LtkAngel").AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(parent, false);
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    private void LateUpdate()
    {
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit == null || unit.unitRace != UnitRace.Angelic) continue;
            if (!looks.TryGetValue(unit, out var look)) looks[unit] = look = new Look { bubble = Make(unit.transform, bubble, 3) };

            var ball = look.bubble;
            float ratio = unit.maxShield > 0f ? unit.currentShield / unit.maxShield : 0f;
            ball.enabled = unit.Cocooned || ratio > 0.02f;
            ball.transform.localScale = Vector3.one * (unit.unitType == UnitType.Seraph ? 1.8f : 1.1f);
            ball.color = unit.Cocooned ? new Color(1f, 0.85f, 0.35f, 0.95f)
                       : unit.isDecoy ? new Color(0.8f, 0.6f, 1f, 0.6f)
                       : new Color(0.45f, 0.8f, 1f, 0.55f * ratio);

            if (unit.unitType != UnitType.Ark) continue;
            while (look.wings.Count < unit.wings) look.wings.Add(Make(unit.transform, dot, 4));
            for (int i = 0; i < look.wings.Count; i++)
            {
                var wing = look.wings[i];
                wing.enabled = i < unit.wings;
                float angle = Time.time * 2f + i * Mathf.PI * 2f / Mathf.Max(1, unit.wings);
                wing.transform.position = unit.transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 1.1f;
                wing.transform.localScale = Vector3.one * 0.22f;
                wing.color = new Color(1f, 0.92f, 0.55f, 1f);
            }
        }
    }
}
