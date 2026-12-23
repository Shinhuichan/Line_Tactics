using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 길목 건물의 그림: 씬을 고치지 않고 코드로 그린다.
public class RoadWorkVisual : MonoBehaviour
{
    private static readonly Dictionary<UnitType, Sprite> art = new Dictionary<UnitType, Sprite>();
    private static Sprite ring;
    private readonly Dictionary<UnitController, SpriteRenderer[]> looks = new Dictionary<UnitController, SpriteRenderer[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[RoadWorkVisual]", typeof(RoadWorkVisual));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private GameObject button;

    private static int Mine()
    {
        int count = 0;
        foreach (var seg in RoadWorks.Segments)
            if (seg.Occupied && seg.work.CompareTag("Player")) count++;
        return count;
    }

    private void DimButton()
    {
        if (button == null) button = GameObject.Find("LtkRoadWork");
        if (button == null) return;
        // 버튼은 종족을 고르기 전에 만들어지므로 이름은 여기서 맞춘다.
        var label = button.GetComponentInChildren<TMPro.TMP_Text>();
        if (label != null && GameManager.I != null) label.text = $"{RoadWorks.NameOf(GameManager.I.playerRace)} (R)\n철 {RoadWorks.PRICE}" + (Mine() > 0 ? $" · {Mine()}채" : "");
        var group = button.GetComponent<CanvasGroup>();
        if (group == null) group = button.AddComponent<CanvasGroup>();
        group.alpha = RoadWorks.Affordable("Player") ? 1f : 0.5f;
    }

    private void LateUpdate()
    {
        DimButton();
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit == null || !UnitKinds.IsWork(unit.unitType)) continue;
            if (!looks.TryGetValue(unit, out var look) || look[0] == null)
            {
                look = looks[unit] = new[] { Make(unit.transform, Art(unit.unitType), 5), Make(unit.transform, Ring(), 1) };
            }
            var body = look[0];
            var aura = look[1];
            foreach (var r in unit.GetComponentsInChildren<SpriteRenderer>())
                if (r != body && r != aura) r.enabled = false;

            bool seen = !FogView.Active || unit.CompareTag("Player") || FogOfWar.Sees(0, unit.transform.position);
            bool player = unit.CompareTag("Player");
            body.enabled = seen;
            // 화면이 돌아가 있으므로 카메라를 따라 세운다.
            if (Camera.main != null) body.transform.rotation = Camera.main.transform.rotation;
            Color team = player ? new Color(0.55f, 0.75f, 1f) : new Color(1f, 0.6f, 0.55f);
            team.a = unit.UnderConstruction ? 0.5f : 1f; // 짓는 중에는 반투명
            body.color = team;

            // 포탑의 사거리와 신전의 회복 범위를 옅은 원으로 보여 준다.
            float radius = unit.unitType == UnitType.Turret ? unit.attackRange : unit.unitType == UnitType.Shrine ? RoadWorks.SHRINE_RADIUS : 0f;
            aura.enabled = seen && radius > 0f && !unit.UnderConstruction;
            float scale = Mathf.Max(0.01f, unit.transform.lossyScale.x);
            aura.transform.localScale = Vector3.one * (radius * 2f / scale);
            aura.color = player ? new Color(0.3f, 0.6f, 1f, 0.35f) : new Color(1f, 0.35f, 0.3f, 0.35f);
        }
    }

    private static SpriteRenderer Make(Transform parent, Sprite sprite, int order)
    {
        var renderer = new GameObject("LtkWork").AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(parent, false);
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    private static Sprite Draw(int w, int h, float perUnit, System.Func<int, int, Color> paint)
    {
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) texture.SetPixel(x, y, paint(x, y));
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), perUnit);
    }

    private static readonly Color Ink = new Color(0.14f, 0.13f, 0.17f, 1f);

    private static Sprite Art(UnitType type)
    {
        if (art.TryGetValue(type, out var sprite)) return sprite;
        if (type == UnitType.Palisade) // 길을 가로막는 통나무 울타리(화면에서 세로)
            sprite = Draw(24, 96, 17f, (x, y) =>
            {
                int k = y % 16;
                if (k >= 13) return Color.clear;
                if (k == 0 || k == 12 || x < 2 || x > 21) return Ink;
                return x > 14 ? new Color(0.62f, 0.42f, 0.22f) : new Color(0.82f, 0.6f, 0.34f);
            });
        else if (type == UnitType.Turret) // 성벽 탑
            sprite = Draw(48, 64, 20f, (x, y) =>
            {
                bool top = y >= 44 && y < 62 && x >= 6 && x < 42 && (y < 54 || (x - 6) % 12 < 8);
                bool body = y >= 2 && y < 44 && x >= 12 && x < 36;
                if (!top && !body) return Color.clear;
                if (y < 4 || y == 44 || x == 12 || x == 35 || (top && (x == 6 || x == 41 || y >= 60))) return Ink;
                return y > 26 && y < 38 && x > 20 && x < 28 ? Ink : new Color(0.86f, 0.84f, 0.9f);
            });
        else // 빛의 신전
            sprite = Draw(64, 64, 22f, (x, y) =>
            {
                bool floor = y >= 4 && y < 14 && x >= 4 && x < 60;
                bool pillar = y >= 14 && y < 40 && x >= 8 && x < 56 && (x - 8) % 18 < 10;
                bool roof = y >= 40 && y < 62 && Mathf.Abs(x - 32) <= (62 - y) * 30 / 22;
                if (!floor && !pillar && !roof) return Color.clear;
                if (y == 4 || y == 13 || y == 40 || (pillar && ((x - 8) % 18 == 0 || (x - 8) % 18 == 9))) return Ink;
                return roof ? new Color(1f, 0.85f, 0.35f) : new Color(0.97f, 0.95f, 0.88f);
            });
        return art[type] = sprite;
    }

    private static Sprite Ring() =>
        ring != null ? ring : ring = Draw(128, 128, 128f, (x, y) =>
        {
            float d = new Vector2(x - 63.5f, y - 63.5f).magnitude;
            return d > 61f && d < 63.5f ? Color.white : Color.clear;
        });
}
