using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using LineTacticsArt;

// 길목 건물의 그림. 목책은 길을 가로지르는 방향으로 말뚝을 하나씩 세워서 길의 기울기를 따르고,
// 포탑과 신전은 화면에 똑바로 세운다. 그림은 Resources/LTArt/Buildings/Work_* (ArtSource/works.py).
public class RoadWorkVisual : MonoBehaviour
{
    private const int POSTS = 13;
    private const int SITE = 4;
    private const float SPACING = 0.6f;

    private class Look
    {
        public GameObject root;
        public SpriteRenderer[] body;   // 목책은 말뚝마다 하나, 나머지는 하나
        public SpriteRenderer aura, ring;
        public Canvas bar;
        public bool seen;
        public Wear wear;               // 피격 흔들림, 연기, 수리 반짝임
        public float attacked;          // 마지막으로 그린 공격 시각
    }

    private static readonly System.Reflection.FieldInfo LastAttack =
        typeof(UnitController).GetField("lastAttackTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    private static Sprite ring;
    private readonly Dictionary<UnitController, Look> looks = new Dictionary<UnitController, Look>();
    private readonly List<UnitController> gone = new List<UnitController>();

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

    private static bool NoWorker() => GameManager.I != null && GameManager.I.isGameStarted && RoadWorks.Worker("Player", Vector3.zero) == null;

    private void DimButton()
    {
        if (button == null) button = GameObject.Find("LtkRoadWork");
        if (button == null) return;
        // 관전 중이거나 U 키로 숨긴 동안에는 UILayout이 꺼 둔 상태를 덮어쓰지 않는다.
        if (Spectator.Active || GameHUD.Clean || GameManager.I == null || !GameManager.I.isGameStarted) return;
        // 버튼은 종족을 고르기 전에 만들어지므로 이름은 여기서 맞춘다.
        // 이름과 가격만 두 줄로 적는다. 길면 줄을 바꾸지 않고 글자를 줄인다.
        var label = button.GetComponentInChildren<TMPro.TMP_Text>();
        if (label != null && GameManager.I != null)
        {
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            label.text = $"{RoadWorks.NameOf(GameManager.I.playerRace)}\n철 {RoadWorks.Price}";
        }
        var group = button.GetComponent<CanvasGroup>();
        if (group == null) group = button.AddComponent<CanvasGroup>();
        group.alpha = RoadWorks.Affordable("Player") && !NoWorker() ? 1f : 0.5f;
    }

    private void LateUpdate()
    {
        DimButton();
        foreach (var look in looks.Values) look.seen = false;
        foreach (var unit in UnitController.activeUnits)
        {
            if (unit == null || unit.isDead || !UnitKinds.IsWork(unit.unitType) || unit.roadWork == null) continue;
            if (!looks.TryGetValue(unit, out var look)) looks[unit] = look = Create(unit);
            look.seen = true;
            Draw(unit, look);
        }

        gone.Clear();
        foreach (var pair in looks)
            if (!pair.Value.seen) gone.Add(pair.Key);
        foreach (var unit in gone)
        {
            // 부서진 길목 건물은 조각과 먼지를 남긴다.
            var last = looks[unit];
            if (unit != null && unit.isDead && last.body.Length > 0 && last.body[0].enabled)
            {
                Vector3 at = last.body[last.body.Length / 2].transform.position;
                foreach (var part in last.body)
                    if (part.enabled) { LineTacticsArt.LTMotion.Chips(part.transform.position + View.Up, 0.6f, 3, new Color(0.62f, 0.45f, 0.28f)); }
                LineTacticsArt.LTMotion.Dust(at, 1.6f, 8);
                if (last.body.Length == SITE + 1) LineTacticsArt.Ruin.Leave(last.body[0], 0.6f);
            }
            if (looks[unit].root != null) Destroy(looks[unit].root);
            looks.Remove(unit);
        }
    }

    private Look Create(UnitController unit)
    {
        var look = new Look { root = new GameObject("LtkWork") };
        look.root.transform.SetParent(transform, false);
        look.body = new SpriteRenderer[unit.unitType == UnitType.Palisade ? POSTS : SITE + 1]; // 첫 칸은 건물, 나머지는 공사 터 말뚝
        for (int i = 0; i < look.body.Length; i++) look.body[i] = Make(look.root.transform, null, 1);
        look.aura = Make(look.root.transform, Ring(), 1);
        look.ring = Make(look.root.transform, null, 1);
        look.bar = unit.GetComponentInChildren<Canvas>(true);
        // 정보창에 건물 그림이 나오게 한다.
        if (unit.LinkedData != null)
            unit.LinkedData.icon = Resources.Load<Sprite>("LTArt/Icons/Building_" + unit.unitType);
        return look;
    }

    // 움막 그림의 바닥 너비. 움막 틀의 원래 그림 너비의 1.5배다(LTPropSkin과 같은 기준).
    private static float outpostSize;

    private static float OutpostSize()
    {
        if (outpostSize > 0f) return outpostSize;
        var manager = ConstructionManager.I;
        var renderer = manager != null && manager.outpostPrefab != null ? manager.outpostPrefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (renderer == null || renderer.sprite == null) return 3f;
        return outpostSize = renderer.sprite.bounds.size.x * renderer.transform.lossyScale.x * 1.5f;
    }

    // 스킨을 입은 편의 길목 건물은 Work_* 대신 스킨 폴더(Xmas/, Seol/)의 Work_* 를 쓴다. Draw 가 건물마다 정해 둔다.
    private static string dressed = "";

    private static Sprite Picture(string name, int frames, float ortho, float centerZ, int frame)
    {
        if (dressed.Length > 0)
        {
            var skin = Library.Sheet($"LTArt/Buildings/{Skins.Folder(dressed)}Work_{name}_idle", 1, frames, ortho * Skins.BuildingMargin, centerZ);
            if (skin != null) return skin[frame % frames];
        }
        var sheet = Library.Sheet($"LTArt/Buildings/Work_{name}_idle", 1, frames, ortho, centerZ);
        return sheet == null ? null : sheet[frame % frames];
    }

    private void Draw(UnitController unit, Look look)
    {
        // 예전 임시 그림과 유닛 틀의 그림은 감춘다.
        foreach (var r in unit.GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;

        bool player = unit.CompareTag("Player");
        dressed = Skins.Worn(unit.tag, unit.unitType == UnitType.Palisade ? UnitRace.Humanic
            : unit.unitType == UnitType.Turret ? UnitRace.Demonic : UnitRace.Angelic);
        bool seen = !FogView.Active || player || FogOfWar.Sees(0, unit.transform.position);
        var camera = Camera.main;
        Quaternion upright = camera != null ? camera.transform.rotation : Quaternion.identity;
        Vector3 up = upright * Vector3.up;
        Vector3 at = unit.roadWork.at;
        float health = unit.maxHP > 0f ? unit.currentHP / unit.maxHP : 1f;
        // 짓는 동안 체력은 30%에서 100%까지 오른다.
        float built = unit.UnderConstruction ? Mathf.Clamp01((health - 0.3f) / 0.7f) : 1f;
        Color team = player ? new Color(0.15f, 0.55f, 1f, 0.9f) : new Color(1f, 0.2f, 0.15f, 0.9f);

        if (unit.unitType == UnitType.Palisade)
        {
            // 길에 수직인 방향으로 말뚝을 늘어놓는다. 비스듬한 길이면 목책도 함께 기운다.
            Vector3 across = new Vector3(-unit.roadWork.along.y, unit.roadWork.along.x, 0f);
            bool site = unit.UnderConstruction && built <= 0f; // 일꾼이 오기 전에는 양 끝 말뚝으로 자리만 표시한다
            int shown = Mathf.CeilToInt(built * POSTS);
            for (int i = 0; i < POSTS; i++)
            {
                var post = look.body[i];
                Vector3 p = at + across * ((i - (POSTS - 1) * 0.5f) * SPACING) - up * 0.3f;
                bool broken = !unit.UnderConstruction &&
                              (health < 0.25f && i % 2 == 1 || health < 0.55f && i % 4 == 2);
                string kind = broken ? "PostBroken" : i == 0 || i == POSTS - 1 ? (player ? "PostBlue" : "PostRed") : "Post";
                post.sprite = Picture(kind, 1, 3.2f, 1.05f, 0);
                post.enabled = seen && (site ? i == 0 || i == POSTS - 1 : i < shown);
                post.color = new Color(1f, 1f, 1f, unit.UnderConstruction ? 0.45f : 1f); // 아직 막지 못하는 것이 눈에 띄게
                p.z = unit.transform.position.z + Vector3.Dot(p, up) * 0.002f;
                post.transform.SetPositionAndRotation(p, upright);
            }
            look.ring.enabled = false;
        }
        else
        {
            var body = look.body[0];
            bool turret = unit.unitType == UnitType.Turret;
            body.sprite = Picture(turret ? "Turret" : "Shrine", 8, 6.2f, 2f, Mathf.FloorToInt(Time.time * 8f));
            bool site = unit.UnderConstruction && built <= 0f; // 일꾼이 오기 전에는 건물이 보이지 않는다
            body.enabled = seen && !site;
            body.color = new Color(1f, 1f, 1f, 0.45f + 0.55f * built);
            // 포탑과 신전은 거점(움막) 그림의 0.75배쯤으로 보이게 한다.
            float size = (turret ? 0.55f : 0.5f) * OutpostSize() / 3f;
            body.transform.localScale = new Vector3(size, size * (0.25f + 0.75f * built), 1f); // 짓는 만큼 솟는다
            Vector3 p = at - up * 0.35f;
            p.z = unit.transform.position.z + Vector3.Dot(p, up) * 0.002f;
            body.transform.SetPositionAndRotation(p, upright);

            look.ring.sprite = Ring();
            look.ring.enabled = seen;
            look.ring.color = team;
            look.ring.transform.SetPositionAndRotation(new Vector3(p.x, p.y, unit.transform.position.z + 0.5f), upright);
            look.ring.transform.localScale = new Vector3((turret ? 3.8f : 4.6f) * size, (turret ? 2.3f : 2.8f) * size, 1f);

            for (int i = 1; i <= SITE; i++)
            {
                var stake = look.body[i];
                stake.enabled = seen && unit.UnderConstruction && built < 0.5f;
                if (!stake.enabled) continue;
                stake.sprite = Picture("Post", 1, 3.2f, 1.05f, 0);
                Vector3 corner = at + right(upright) * ((i % 2 == 0 ? 1f : -1f) * 1.3f) + up * (i <= 2 ? -0.9f : 0.2f);
                corner.z = unit.transform.position.z + Vector3.Dot(corner, up) * 0.002f;
                stake.transform.localScale = new Vector3(0.6f, 0.45f, 1f);
                stake.transform.SetPositionAndRotation(corner, upright);
            }
        }

        if (LTMotion.Enabled && seen)
        {
            Vector3 shake = right(upright) * look.wear.Update(at, 0.9f, unit.currentHP, unit.maxHP, !unit.UnderConstruction);
            foreach (var part in look.body)
            {
                part.transform.position += shake;
                if (look.wear.Hurting) part.color *= new Color(1f, 0.78f, 0.74f);
            }
            float time = unit.unitType == UnitType.Turret && LastAttack != null ? (float)LastAttack.GetValue(unit) : 0f;
            if (time > look.attacked)
            {
                look.attacked = time;
                LTMotion.Strike(unit, at + up * 2.2f);
            }
        }

        // 포탑의 사거리와 신전의 회복 범위를 옅은 원으로 보여 준다.
        float radius = unit.unitType == UnitType.Turret ? unit.attackRange : unit.unitType == UnitType.Shrine ? RoadWorks.SHRINE_RADIUS : 0f;
        look.aura.enabled = seen && radius > 0f && !unit.UnderConstruction;
        look.aura.transform.position = new Vector3(at.x, at.y, unit.transform.position.z + 0.6f);
        look.aura.transform.localScale = Vector3.one * (radius * 2f);
        look.aura.color = new Color(team.r, team.g, team.b, 0.35f);

        // 체력 막대는 그림 위로 올린다.
        if (look.bar != null)
        {
            Vector3 top = at + up * (unit.unitType == UnitType.Palisade ? 4.6f : 2.9f);
            top.z = look.bar.transform.position.z;
            look.bar.transform.SetPositionAndRotation(top, upright);
            look.bar.sortingOrder = 2;
        }
    }

    private static Vector3 right(Quaternion upright) => upright * Vector3.right;

    private static SpriteRenderer Make(Transform parent, Sprite sprite, int order)
    {
        var renderer = new GameObject("Part").AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(parent, false);
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    // 지름 1의 얇은 원
    private static Sprite Ring()
    {
        if (ring != null) return ring;
        var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float d = new Vector2(x - 63.5f, y - 63.5f).magnitude;
                texture.SetPixel(x, y, d > 61f && d < 63.5f ? Color.white : Color.clear);
            }
        texture.Apply();
        return ring = Sprite.Create(texture, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 128f);
    }
}
