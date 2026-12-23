using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LineTacticsArt
{
    /// <summary>
    /// 건물 프로필, 명령·종족 단추의 그림, 자원 표시, 깃발과 화살표. 씬과 기존 코드는 고치지 않는다.
    /// </summary>
    public sealed class LTSymbols : MonoBehaviour
    {
        const string ChildName = "LTSymbol";

        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
        ConstructionManager construction;
        bool marksDone;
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
            var go = new GameObject("[LineTacticsSymbols]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<LTSymbols>();
        }

        Sprite Symbol(string name, Vector2 pivot, float pixelsPerUnit)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var t = Resources.Load<Texture2D>("LTArt/Symbols/" + name);
            if (t == null) return null;
            return sprites[name] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, pixelsPerUnit);
        }

        Sprite Symbol(string name) => Symbol(name, new Vector2(0.5f, 0.5f), 100f);

        // 단추는 실행 중에 만들어지기도 해서 주기적으로 확인한다.
        void LateUpdate()
        {
            if (!marksDone) ReplaceMarks();
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            Buildings();
            Upgrades();
            BuildingData();
            foreach (var rect in FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Decorate(rect);
        }

        void Buildings()
        {
            foreach (var building in BaseController.activeBases)
            {
                if (building == null) continue;
                string race = building.buildingRace == UnitRace.Demonic ? "Demonic"
                    : building.buildingRace == UnitRace.Angelic ? "Angelic" : "Humanic";
                string name = $"Building_{(building.isOutpost ? "Hut" : "Castle")}_{race}";
                if (!portraits.TryGetValue(name, out var portrait))
                    portraits[name] = portrait = Resources.Load<Sprite>("LTArt/Icons/" + name);
                if (portrait != null) building.icon = portrait;
            }
        }

        // 코드로 만든 업그레이드(id 가 lt. 로 시작)는 데이터 파일이 없어서 실행 중에 아이콘을 넣는다.
        void Upgrades()
        {
            var manager = UpgradeManager.I;
            if (manager == null || manager.allUpgrades == null) return;
            foreach (var data in manager.allUpgrades)
            {
                if (data == null || data.id == null || !data.id.StartsWith("lt.")) continue;
                string name = "Upgrade_" + data.specialAbilityKey;
                if (!portraits.TryGetValue(name, out var icon))
                    portraits[name] = icon = Resources.Load<Sprite>("LTArt/Icons/" + name);
                if (icon != null) data.icon = icon;
            }
        }

        // 백과사전처럼 건물 데이터의 아이콘을 읽는 곳. 엔젤릭 건물 데이터는 실행 중에 만들어진다.
        void BuildingData()
        {
            if (construction == null) construction = FindFirstObjectByType<ConstructionManager>();
            if (construction == null) return;
            SetIcon(construction.humanicMainBaseData, "Castle_Humanic");
            SetIcon(construction.demonicMainBaseData, "Castle_Demonic");
            SetIcon(construction.angelicMainBaseData, "Castle_Angelic");
            SetIcon(construction.humanicOutpostData, "Hut_Humanic");
            SetIcon(construction.demonicOutpostData, "Hut_Demonic");
            SetIcon(construction.angelicOutpostData, "Hut_Angelic");
        }

        void SetIcon(UnitData data, string building)
        {
            if (data == null) return;
            string name = "Building_" + building;
            if (!portraits.TryGetValue(name, out var portrait))
                portraits[name] = portrait = Resources.Load<Sprite>("LTArt/Icons/" + name);
            if (portrait != null) data.icon = portrait;
        }

        void Decorate(RectTransform rect)
        {
            switch (rect.name)
            {
                case "Btn_Attack": OnButton(rect, "swords"); break;
                case "LtkRoadWork": if (GameManager.I != null && GameManager.I.isGameStarted) OnButton(rect, "work"); break;
                case "Btn_Advance": OnButton(rect, "advance"); break;
                case "Btn_Retreat": OnButton(rect, "retreat"); break;
                case "Btn_Siege": OnButton(rect, "lane"); break;
                case "Btn_Humanic": OnButton(rect, "emb_h"); break;
                case "Btn_Demonic": OnButton(rect, "emb_d"); break;
                case "Btn_Angelic": OnButton(rect, "emb_a"); break;
                case "Btn_Randomize": OnButton(rect, "emb_r"); break;
                // 업그레이드 창 안에도 같은 이름이 있어서 화면 아래 단추만 고른다.
                case "Btn_Outpost": if (BesideBar(rect)) OnButton(rect, "hut"); break;
                case "Btn_Upgrade": if (BesideBar(rect)) OnButton(rect, "upgrade"); break;
                case "Area_Iron": OnResource(rect.Find("Iron"), "iron"); break;
                case "Area_Oil": OnResource(rect.Find("Oil"), "oil"); break;
            }
        }

        static bool BesideBar(Transform t) => t.parent != null && t.parent.Find("MasterUI") != null;

        Image AddImage(Transform parent, Sprite sprite)
        {
            var go = new GameObject(ChildName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static void LeftMiddle(RectTransform rect, float x, float size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(size, size);
        }

        static Sprite WorkPortrait()
        {
            var race = GameManager.I.playerRace;
            return Resources.Load<Sprite>("LTArt/Icons/Building_" +
                (race == UnitRace.Demonic ? "Turret" : race == UnitRace.Angelic ? "Shrine" : "Palisade"));
        }

        // 왼쪽에 그림을 두고 글자는 남은 자리에서 크기를 맞춘다.
        void OnButton(RectTransform button, string symbol)
        {
            if (button.Find(ChildName) != null || button.rect.width < 60f) return;
            var sprite = symbol == "hut"
                ? Resources.Load<Sprite>("LTArt/Icons/Building_Hut_Humanic")
                : symbol == "work" ? WorkPortrait()
                : Symbol(symbol);
            if (sprite == null) return;

            float size = Mathf.Min(button.rect.height - 14f, button.rect.width * 0.24f, 44f);
            var image = AddImage(button, sprite);
            LeftMiddle(image.rectTransform, 7f, size);
            // 내 종족이 정해지면 움막 그림을 그 종족 것으로 바꾼다.
            if (symbol == "hut") image.gameObject.AddComponent<HutPortrait>();

            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            var area = label.rectTransform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(size + 10f, 2f);
            area.offsetMax = new Vector2(-4f, -2f);
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = 9f;
            label.enableAutoSizing = true;
        }

        // "철재 :" 글자 자리에 그림을 놓는다. 글자는 투명하게만 해서 배치는 그대로 둔다.
        void OnResource(Transform caption, string symbol)
        {
            if (caption == null) return;
            var text = caption.GetComponent<TMP_Text>();
            var sprite = Symbol(symbol);
            if (sprite == null) return;
            if (caption.Find(ChildName) == null)
                LeftMiddle(AddImage(caption, sprite).rectTransform, 8f, 40f);
            if (text != null) text.alpha = 0f;
        }

        // 명령 깃발과 화살표는 Feedback 이 코드로 만든 그림이라 그 칸만 바꿔 끼운다.
        void ReplaceMarks()
        {
            var feedback = FindFirstObjectByType<Feedback>();
            if (feedback == null) return;
            marksDone = true;
            Swap(feedback, "flag", Symbol("flag", new Vector2(0.22f, 0f), 64f));
            Swap(feedback, "chevron", Symbol("chevron", new Vector2(0.5f, 0.5f), 64f));
        }

        static void Swap(Feedback feedback, string field, Sprite sprite)
        {
            var info = typeof(Feedback).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            if (info != null && sprite != null) info.SetValue(feedback, sprite);
        }
    }

    /// <summary>움막 짓기 단추의 그림을 내 종족의 움막으로 맞춘다.</summary>
    public sealed class HutPortrait : MonoBehaviour
    {
        float next;

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            foreach (var building in BaseController.activeBases)
            {
                if (building == null || !building.CompareTag("Player")) continue;
                string race = building.buildingRace == UnitRace.Demonic ? "Demonic"
                    : building.buildingRace == UnitRace.Angelic ? "Angelic" : "Humanic";
                var sprite = Resources.Load<Sprite>("LTArt/Icons/Building_Hut_" + race);
                if (sprite != null) GetComponent<Image>().sprite = sprite;
                return;
            }
        }
    }
}
