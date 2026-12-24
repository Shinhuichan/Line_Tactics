using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LineTacticsArt
{
    /// <summary>로비 그림, 거점 구역 표시, 자원 정보창 그림. 씬과 기존 코드는 고치지 않는다.</summary>
    public sealed class LTWorld : MonoBehaviour
    {
        const float ZoneDiameter = 15f;

        sealed class Zone { public Vector2 center; public SpriteRenderer ring; }

        readonly List<Zone> zones = new List<Zone>();
        Sprite zoneSprite, ringSprite, ironIcon, oilIcon, bigIronIcon, bigOilIcon;
        GameObject lobby;
        RaceSelectionUI race;
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded; // 다시 시작해도 새로 만든다.
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Art.Enabled) return;
            var go = new GameObject("[LineTacticsWorld]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<LTWorld>();
        }

        static Sprite Load(string path, float worldWidth)
        {
            var t = Resources.Load<Texture2D>("LTArt/" + path);
            if (t == null) return null;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width / worldWidth);
        }

        void Start()
        {
            zoneSprite = Load("Zone/zone", ZoneDiameter);
            ringSprite = Load("Zone/ring", ZoneDiameter);
            ironIcon = Load("World/Resource_Iron", 2.56f);
            oilIcon = Load("World/Resource_Oil", 2.56f);
            bigIronIcon = Load("World/Resource_Iron_Big", 2.56f);
            bigOilIcon = Load("World/Resource_Oil_Big", 2.56f);
            BuildLobby();
        }

        void Update()
        {
            if (lobby != null)
                lobby.SetActive(LobbyUI.Backdrop && race.panelRoot.activeInHierarchy && (GameManager.I == null || !GameManager.I.isGameStarted));

            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            ResourceIcons();
            FindZones();
            ColorZones();
        }

        // ───────── 로비 ─────────
        void BuildLobby()
        {
            race = FindFirstObjectByType<RaceSelectionUI>(FindObjectsInactive.Include);
            var texture = Resources.Load<Texture2D>("LTArt/World/lobby");
            if (race == null || race.panelRoot == null || texture == null) return;

            Transform panel = race.panelRoot.transform;
            lobby = new GameObject("LTLobby", typeof(RectTransform));
            lobby.transform.SetParent(panel.parent, false);
            lobby.transform.SetSiblingIndex(panel.GetSiblingIndex()); // 종족 선택 창 바로 뒤
            var image = lobby.AddComponent<RawImage>();
            image.texture = texture;
            var rect = (RectTransform)lobby.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var fit = lobby.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = (float)texture.width / texture.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // 화면 비율이 달라도 빈틈 없이
        }

        // ───────── 자원 정보창 ─────────
        void ResourceIcons()
        {
            foreach (var node in FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
            {
                bool big = PropSkin.IsBig(node);
                Sprite icon = node.resourceType == ResourceType.Iron ? (big ? bigIronIcon : ironIcon) : (big ? bigOilIcon : oilIcon);
                if (icon != null) node.icon = icon;
            }
        }

        // ───────── 거점 구역 ─────────
        void FindZones()
        {
            foreach (var spot in FindObjectsByType<ConstructionSpot>(FindObjectsSortMode.None))
                AddZone(spot.transform.position);
            foreach (var b in BaseController.activeBases)
                if (b != null && !b.isOutpost) AddZone(b.transform.position);
        }

        void AddZone(Vector2 center)
        {
            if (zoneSprite == null || ringSprite == null) return;
            foreach (var z in zones)
                if ((z.center - center).sqrMagnitude < 4f) return;

            var field = GameObject.Find("Field");
            var ground = field != null ? field.GetComponent<SpriteRenderer>() : null;
            var root = new GameObject("Zone");
            root.transform.SetParent(transform, false);
            // 풀밭, 길보다 앞이고 건물과 유닛보다는 뒤.
            root.transform.position = new Vector3(center.x, center.y, (field != null ? field.transform.position.z : 0f) - 0.02f);
            Make(root.transform, zoneSprite, ground, 0f);
            zones.Add(new Zone { center = center, ring = Make(root.transform, ringSprite, ground, -0.001f) });
        }

        static SpriteRenderer Make(Transform parent, Sprite sprite, SpriteRenderer ground, float z)
        {
            var go = new GameObject(sprite.texture.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (ground != null) renderer.sharedMaterial = ground.sharedMaterial;
            renderer.sortingOrder = ground != null ? ground.sortingOrder : -1;
            return renderer;
        }

        // 테두리 색: 빈 곳은 흰색, 아군 거점은 파랑, 적 거점은 빨강.
        void ColorZones()
        {
            foreach (var zone in zones)
            {
                Color color = new Color(1f, 1f, 1f, 0.75f);
                foreach (var b in BaseController.activeBases)
                {
                    if (b == null || (FogView.Active && !FogOfWar.Knows(0, b)) || ((Vector2)b.transform.position - zone.center).sqrMagnitude > 4f) continue;
                    color = b.CompareTag("Player") ? new Color(0.15f, 0.55f, 1f, 0.95f) : TeamColors.Enemy(new Color(1f, 0.22f, 0.18f, 0.95f));
                }
                zone.ring.color = color;
            }
        }
    }
}
