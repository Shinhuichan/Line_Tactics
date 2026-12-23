using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LineTacticsArt
{
    /// <summary>
    /// 씬과 기존 코드를 고치지 않고 화면 UI의 겉모습만 카툰 화풍으로 바꾼다.
    /// 색을 바꿔 상태를 표시하는 코드(일꾼 관리, 마우스 올림)는 그대로 동작한다.
    /// 끄려면 LTUITheme.Enabled 를 false 로 둔다.
    /// </summary>
    [DefaultExecutionOrder(-10000)] // GameHUD 의 OnGUI 보다 먼저 스킨을 바꾼다.
    public sealed class LTUITheme : MonoBehaviour
    {
        public static bool Enabled = true;

        static readonly Color Ink = new Color32(36, 34, 44, 255);
        readonly HashSet<Image> done = new HashSet<Image>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<Material, Material> flat = new Dictionary<Material, Material>();
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!Enabled) return;
            var go = new GameObject("[LineTacticsUI]");
            DontDestroyOnLoad(go);
            go.AddComponent<LTUITheme>();
        }

        Texture2D Tex(string name)
        {
            if (!textures.TryGetValue(name, out var t)) textures[name] = t = Resources.Load<Texture2D>("LTArt/UI/" + name);
            return t;
        }

        Sprite Slice(string name)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var t = Tex(name);
            if (t == null) return null;
            float b = t.width / 3f;
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return sprites[name] = s;
        }

        // ───────── 씬의 UI (uGUI) ─────────
        void LateUpdate()
        {
            // 팝업과 슬롯은 실행 중에 생기므로 주기적으로 다시 찾는다.
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            done.RemoveWhere(i => i == null);

            var images = FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var image in images)
                if (!done.Contains(image) && OnScreen(image)) { Skin(image); done.Add(image); }

            foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Recolor(text);
        }

        // 유닛 위의 체력바처럼 월드에 있는 캔버스는 건드리지 않는다.
        static bool OnScreen(Component c)
        {
            var canvas = c.GetComponentInParent<Canvas>(true);
            return canvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace;
        }

        static bool Plain(Sprite s)
        {
            if (s == null) return true;
            string n = s.name;
            return n == "UISprite" || n == "Background" || n == "InputFieldBackground";
        }

        static bool IsTitle(Transform t) => t.name.Contains("Title") || t.name == "Header";

        void Skin(Image image)
        {
            string name = image.name;
            if (name.Contains("Potrait") || name.Contains("Portrait") || name.Contains("Icon") || name.Contains("Fill")) return;
            if (image.type == Image.Type.Filled || !Plain(image.sprite)) return;
            Color color = image.color;
            if (color.a < 0.1f) return; // 클릭 막는 투명 판
            Rect r = image.rectTransform.rect;
            if ((r.width > 0 && r.width < 18) || (r.height > 0 && r.height < 18)) return; // 막대, 선

            string kind;
            var button = image.GetComponent<Button>();
            if (button != null)
            {
                // 일꾼 관리 버튼은 코드가 색으로 상태를 알려 주므로 색을 그대로 둔다.
                bool logicColor = image.GetComponentInParent<WorkerSlotUI>(true) != null;
                // 씬에 있는 회색 버튼은 새 그림을 탁하게 만들어서 흰색으로 되돌린다.
                if (!logicColor && Grey(color)) Whiten(image, color.a);
                bool plain = logicColor || image.GetComponent<UniversalHover>() != null ||
                             image.GetComponent<UnitSpawnButton>() != null || !White(image.color);
                kind = plain ? "button_plain" : "button";
                // 버튼의 transition 은 바꾸지 않는다. 비활성 상태에서 바꾸면 흐린 색이 남는다.
            }
            else
            {
                if (IsTitle(image.transform)) kind = "title";
                else kind = image.transform.parent != null && image.transform.parent.GetComponentInParent<Image>(true) != null ? "inset" : "panel";
                image.color = new Color(1f, 1f, 1f, Mathf.Max(color.a, 0.92f));
            }

            Sprite sprite = Slice(kind);
            if (sprite == null) return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }

        static bool Grey(Color c) =>
            c.r > 0.4f && c.r < 0.95f && Mathf.Abs(c.r - c.g) < 0.02f && Mathf.Abs(c.g - c.b) < 0.02f;

        static void Whiten(Image image, float alpha)
        {
            var white = new Color(1f, 1f, 1f, alpha);
            image.color = white;
            // 마우스를 뗄 때 예전 회색으로 돌아가지 않게 한다.
            var hover = image.GetComponent<UniversalHover>();
            if (hover != null && HoverColor != null) HoverColor.SetValue(hover, white);
        }

        static readonly FieldInfo HoverColor =
            typeof(UniversalHover).GetField("originalColor", BindingFlags.NonPublic | BindingFlags.Instance);

        static bool White(Color c) => c.r > 0.95f && c.g > 0.95f && c.b > 0.95f;

        // 제목 띠 위의 글자는 흰색, 밝은 판 위의 흰 글자는 먹색으로. 다른 색은 뜻이 있으니 둔다.
        void Recolor(TMP_Text text)
        {
            if (!OnScreen(text)) return;
            RecolorGrey(text);
            Color now = text.color;
            if (now.r * 0.3f + now.g * 0.59f + now.b * 0.11f < 0.6f) Flatten(text);
        }

        void Flatten(TMP_Text text)
        {
            var source = text.fontSharedMaterial;
            if (source == null || !source.HasProperty("_OutlineWidth") || source.GetFloat("_OutlineWidth") <= 0f) return;
            if (!flat.TryGetValue(source, out var material))
            {
                material = new Material(source);
                material.SetFloat("_OutlineWidth", 0f);
                material.DisableKeyword("OUTLINE_ON");
                flat[source] = material;
            }
            text.fontSharedMaterial = material;
        }

        static void RecolorGrey(TMP_Text text)
        {
            bool onTitle = false;
            for (Transform t = text.transform.parent; t != null; t = t.parent)
            {
                if (t.GetComponent<Button>() != null) break;
                if (IsTitle(t)) { onTitle = true; break; }
            }
            Color c = text.color;
            bool grey = Mathf.Abs(c.r - c.g) < 0.05f && Mathf.Abs(c.g - c.b) < 0.05f;
            if (!grey) return;
            if (onTitle && c.r < 0.9f) text.color = new Color(1f, 1f, 1f, c.a);
            else if (!onTitle && c.r > 0.9f && text.GetComponentInParent<Image>(true) != null)
                text.color = new Color(Ink.r, Ink.g, Ink.b, c.a);
        }

        // ───────── GameHUD (IMGUI) ─────────
        void OnGUI()
        {
            var skin = GUI.skin;
            Style(skin.button, "button_gui", "button_gui", "button_down_gui", 10);
            Style(skin.box, "panel_gui", "panel_gui", "panel_gui", 10);
            skin.box.padding = new RectOffset(10, 10, 8, 10);
            Ink4(skin.label);
        }

        void Style(GUIStyle style, string normal, string hover, string active, int border)
        {
            Texture2D n = Tex(normal), h = Tex(hover), a = Tex(active);
            if (n == null || h == null || a == null) return;
            style.normal.background = n;
            style.hover.background = h;
            style.focused.background = n;
            style.active.background = a;
            // 고해상도 화면에서 엔진이 기본 배경으로 바꿔 그리지 않게 한다.
#if UNITY_EDITOR
            style.normal.scaledBackgrounds = new Texture2D[0];
            style.hover.scaledBackgrounds = new Texture2D[0];
            style.focused.scaledBackgrounds = new Texture2D[0];
            style.active.scaledBackgrounds = new Texture2D[0];
#endif
            style.border = new RectOffset(border, border, border, border);
            Ink4(style);
        }

        static void Ink4(GUIStyle style)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = Ink;
        }
    }
}
