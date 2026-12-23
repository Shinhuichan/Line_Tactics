using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineTacticsArt
{
    /// <summary>
    /// 전투 중에 뜨는 글자를 그림 효과로 바꾸고, 걸려 있는 상태를 머리 위에 표시한다.
    /// 글자를 띄우는 기존 코드는 그대로 두고, 생긴 글자를 화면에 그리기 전에 치운다.
    /// 안내 문구(명령, 건설, 채집량)는 남긴다. 끄려면 LTEffects.Enabled 를 false 로 둔다.
    /// </summary>
    [DefaultExecutionOrder(10000)] // 그 프레임에 만들어진 글자를 모두 본 뒤에 돈다.
    public sealed class LTEffects : MonoBehaviour
    {
        public static bool Enabled = true;

        enum Move { Pop, Rise, Ground }

        struct Look
        {
            public string sprite; public Move move; public float size; public Color color;
            public Look(string s, Move m, float z, Color c) { sprite = s; move = m; size = z; color = c; }
        }

        static readonly Color White = Color.white;
        static readonly Color Green = new Color(0.55f, 1f, 0.5f);
        static readonly Color Red = new Color(1f, 0.45f, 0.4f);
        static readonly Color Purple = new Color(0.85f, 0.55f, 1f);
        static readonly Color Cyan = new Color(0.45f, 0.95f, 1f);
        static readonly Color Gold = new Color(1f, 0.85f, 0.3f);

        // 빈 이름은 글자만 지운다는 뜻. 상태 표시나 동작이 이미 알려 주는 것들이다.
        static readonly Look None = new Look("", Move.Pop, 0f, Color.white);

        static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>
        {
            { "Dead", None }, { "Zzz...", None }, { "Stunned!", None }, { "Slow!", None }, { "Wake Up!", None },
            { "Poison", None }, { "Burn", None }, { "Shocked!", None },
            { "Zzzt!", new Look("bolt", Move.Pop, 0.8f, White) },
            { "Shock!", new Look("bolt", Move.Pop, 1.3f, White) },
            { "Stone...", new Look("rock", Move.Pop, 1.4f, White) },
            { "Rotting...", new Look("poison", Move.Rise, 1.0f, Purple) },
            { "Stench", new Look("ring", Move.Ground, 2.6f, Green) },
            { "Hot!", new Look("flame", Move.Rise, 0.7f, White) },
            { "Cure!", new Look("heal", Move.Rise, 0.8f, Green) },
            { "Cured!", new Look("heal", Move.Rise, 1.0f, Green) },
            { "HP UP!", new Look("up", Move.Rise, 1.0f, Green) },
            { "Grounding!", new Look("ring", Move.Ground, 1.8f, Green) },
            { "Unhealable!", new Look("skull", Move.Rise, 0.7f, new Color(0.7f, 0.7f, 0.75f)) },
            { "+DMG!", new Look("up", Move.Rise, 0.9f, Red) },
            { "Slaughter!", new Look("swords", Move.Rise, 1.1f, Red) },
            { "FURY!", new Look("flame", Move.Pop, 1.6f, Red) },
            { "+Shield", new Look("ring", Move.Ground, 2.0f, Cyan) },
            { "Absorb", new Look("shield", Move.Pop, 0.7f, Cyan) },
            { "Block!", new Look("shield", Move.Pop, 1.2f, White) },
            { "Iron Wall!", new Look("shield", Move.Pop, 1.6f, White) },
            { "Stance On...", new Look("shield", Move.Rise, 0.9f, White) },
            { "Stance Off...", None },
            { "Break!", new Look("burst", Move.Pop, 1.2f, Cyan) },
            { "Hide!", new Look("puff", Move.Pop, 1.4f, new Color(0.7f, 0.7f, 0.75f, 0.85f)) },
            { "Assassination!", new Look("swords", Move.Pop, 1.8f, Purple) },
            { "Ambush!", new Look("swords", Move.Pop, 1.5f, Red) },
            { "Fire!", new Look("flame", Move.Pop, 1.5f, White) },
            { "Lava Hell!", new Look("ring", Move.Ground, 4.0f, new Color(1f, 0.55f, 0.15f)) },
            { "Siege!!", new Look("burst", Move.Pop, 1.8f, White) },
            { "Mayday!", new Look("puff", Move.Rise, 1.5f, new Color(0.55f, 0.55f, 0.6f)) },
            { "Bomb!", new Look("burst", Move.Pop, 2.4f, White) },
            { "SMASH!", new Look("ring", Move.Ground, 3.6f, Gold) },
            { "Harvest!", new Look("heart", Move.Rise, 1.1f, White) },
            { "Rise!", new Look("skull", Move.Rise, 0.9f, Purple) },
            { "Charge!", new Look("fast", Move.Pop, 1.1f, White) },
            { "Retreat!", new Look("fast", Move.Pop, 0.9f, Cyan) },
            { "Run Away!", new Look("fast", Move.Pop, 0.9f, White) },
            { "I'm Back!", new Look("swords", Move.Rise, 0.9f, White) },
            { "3...", new Look("flame", Move.Pop, 1.2f, Red) },
            { "Hook!", new Look("hook", Move.Pop, 1.2f, White) },
        };

        sealed class Effect { public SpriteRenderer renderer; public Look look; public Vector3 at; public float age, life; }

        sealed class Status
        {
            public UnitSkin skin;
            public readonly List<SpriteRenderer> icons = new List<SpriteRenderer>();
            public bool seen;
        }

        static readonly FieldInfo Burning =
            typeof(UnitController).GetField("isBurning", BindingFlags.NonPublic | BindingFlags.Instance);

        FloatingTextManager manager;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly List<Effect> effects = new List<Effect>();
        readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        readonly Dictionary<UnitController, Status> statuses = new Dictionary<UnitController, Status>();
        readonly List<UnitController> gone = new List<UnitController>();
        readonly List<(string sprite, Color color)> active = new List<(string, Color)>();
        readonly Dictionary<Vector2Int, float> hits = new Dictionary<Vector2Int, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded; // 다시 시작해도 새로 만든다.
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Art.Enabled || !Enabled) return;
            var go = new GameObject("[LineTacticsEffects]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<LTEffects>();
        }

        // 그림 크기는 1 = 월드 1칸.
        Sprite Get(string name)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var t = Resources.Load<Texture2D>("LTArt/Fx/" + name);
            if (t == null) return null;
            return sprites[name] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
        }

        void LateUpdate()
        {
            Intercept();
            Animate();
            Statuses();
        }

        // ───────── 글자 가로채기 ─────────
        void Intercept()
        {
            // FloatingTextManager.I 는 없으면 새로 만들기 때문에 씬에 있는 것을 직접 찾는다.
            if (manager == null) manager = FindFirstObjectByType<FloatingTextManager>();
            if (manager == null || manager.textPrefab == null) return;
            Transform parent = manager.floatingPointTransform != null ? manager.floatingPointTransform : manager.transform;
            string clone = manager.textPrefab.name + "(Clone)";

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (!child.gameObject.activeSelf || child.name != clone) continue;
                var text = child.GetComponentInChildren<TextMeshProUGUI>();
                if (text == null || !Find(text.text, text.color, out Look look)) continue;

                if (look.sprite.Length > 0) Spawn(look, ToWorld(child));
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        static bool Find(string content, Color color, out Look look)
        {
            look = None;
            if (string.IsNullOrEmpty(content)) return false;
            if (looks.TryGetValue(content, out look)) return true;
            if (content.StartsWith("Shatter!")) { look = new Look("burst", Move.Pop, 2.0f, Cyan); return true; }
            if (content.Length < 2 || !char.IsDigit(content[1])) return false;
            if (content[0] == '-')
            {
                look = new Look("spark", Move.Pop, 0.6f, color.g < 0.5f ? Red : White);
                return true;
            }
            // 초록 숫자는 회복. 하늘색(채집량)은 전투가 아니라서 그대로 둔다.
            if (content[0] == '+' && color.g > 0.5f && color.r < 0.5f && color.b < 0.5f)
            {
                look = new Look("heal", Move.Rise, 0.6f, Green);
                return true;
            }
            return false;
        }

        static Vector3 ToWorld(Transform popup)
        {
            Vector3 at = popup.position;
            var canvas = popup.GetComponentInParent<Canvas>();
            if (Camera.main != null && canvas != null && canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                at = Camera.main.ScreenToWorldPoint(new Vector3(at.x, at.y, Mathf.Abs(Camera.main.transform.position.z)));
            at.z = 0f;
            return at;
        }

        SpriteRenderer Rent()
        {
            while (pool.Count > 0)
            {
                var old = pool.Pop();
                if (old != null) { old.gameObject.SetActive(true); return old; }
            }
            var renderer = new GameObject("Fx").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            return renderer;
        }

        void Return(SpriteRenderer renderer)
        {
            if (renderer == null) return;
            renderer.gameObject.SetActive(false);
            pool.Push(renderer);
        }

        void Spawn(Look look, Vector3 at)
        {
            // 효과는 안개 덮개보다 위에 그려지므로, 안 보이는 자리의 것은 만들지 않는다.
            if (effects.Count >= 90 || View.Fogged(at)) return;
            if (look.sprite == "spark")
            {
                // 같은 자리의 타격은 0.12초에 한 번만 보여 준다.
                var cell = new Vector2Int(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y));
                if (hits.TryGetValue(cell, out float last) && Time.time - last < 0.12f) return;
                hits[cell] = Time.time;
                at += (Vector3)(Random.insideUnitCircle * 0.35f);
            }
            Sprite sprite = Get(look.sprite);
            if (sprite == null) return;
            var renderer = Rent();
            renderer.sprite = sprite;
            renderer.sortingOrder = look.move == Move.Ground ? 1 : 80;
            if (look.move != Move.Ground) at += View.Up * 0.4f;
            else at.z = 0.4f; // 유닛보다 뒤
            float life = look.sprite == "spark" ? 0.18f : look.move == Move.Rise ? 0.8f : 0.45f;
            effects.Add(new Effect { renderer = renderer, look = look, at = at, life = life });
        }

        void Animate()
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var e = effects[i];
                e.age += Time.deltaTime;
                if (e.age >= e.life || e.renderer == null)
                {
                    Return(e.renderer);
                    effects.RemoveAt(i);
                    continue;
                }
                float t = e.age / e.life;
                float grow = e.look.move == Move.Ground ? Mathf.Lerp(0.25f, 1f, 1f - (1f - t) * (1f - t))
                    : Mathf.Lerp(0.45f, 1f, Mathf.Min(1f, t * 3.5f));
                float height = e.look.move == Move.Ground ? 0.55f : 1f; // 바닥의 고리는 납작하게
                var transform_ = e.renderer.transform;
                transform_.position = e.at + (e.look.move == Move.Rise ? View.Up * (1.1f * t) : Vector3.zero);
                transform_.rotation = View.Rotation;
                transform_.localScale = new Vector3(e.look.size * grow, e.look.size * grow * height, 1f);
                var color = e.look.color;
                color.a *= Mathf.Clamp01((1f - t) * 2.5f);
                e.renderer.color = color;
            }
        }

        // ───────── 걸려 있는 상태 ─────────
        void Statuses()
        {
            foreach (var status in statuses.Values) status.seen = false;

            var units = UnitController.activeUnits;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.isDead || !unit.isActiveAndEnabled) continue;
                if (unit.isStealthed && !unit.CompareTag("Player")) continue;
                if (View.Fogged(unit.transform.position)) continue;

                active.Clear();
                if (unit.isStunned) { active.Add(("stun", White)); active.Add(("stun", White)); active.Add(("stun", White)); }
                if (unit.isSleeping) active.Add(("zee", White));
                if (unit.isPetrified) active.Add(("rock", White));
                if (unit.isPoisoned) active.Add(("poison", Purple));
                if (Burning != null && (bool)Burning.GetValue(unit)) active.Add(("flame", White));
                if (unit.isShocked) active.Add(("bolt", White));
                if (unit.isSlowed) active.Add(("slow", White));
                if (active.Count == 0) continue;

                if (!statuses.TryGetValue(unit, out var status)) statuses[unit] = status = new Status();
                status.seen = true;
                if (status.skin == null) status.skin = unit.GetComponent<UnitSkin>();
                Draw(status, status.skin != null ? status.skin.Head : unit.transform.position + View.Up * 1.2f);
            }

            gone.Clear();
            foreach (var pair in statuses)
                if (!pair.Value.seen) gone.Add(pair.Key);
            foreach (var unit in gone)
            {
                foreach (var icon in statuses[unit].icons) Return(icon);
                statuses.Remove(unit);
            }
        }

        // 기절의 별은 머리 주위를 돌고, 나머지는 옆으로 나란히 놓는다.
        void Draw(Status status, Vector3 head)
        {
            while (status.icons.Count < active.Count) status.icons.Add(Rent());
            while (status.icons.Count > active.Count)
            {
                Return(status.icons[status.icons.Count - 1]);
                status.icons.RemoveAt(status.icons.Count - 1);
            }

            int stars = 0, row = 0, inRow = 0, star = 0;
            foreach (var item in active)
                if (item.sprite == "stun") stars++; else inRow++;

            for (int i = 0; i < active.Count; i++)
            {
                var renderer = status.icons[i];
                if (renderer == null) continue;
                renderer.sprite = Get(active[i].sprite);
                renderer.color = active[i].color;
                renderer.sortingOrder = 70;
                Vector3 at;
                float size;
                if (active[i].sprite == "stun")
                {
                    float a = Time.time * 5f + star++ * Mathf.PI * 2f / Mathf.Max(1, stars);
                    at = head + View.Right * (Mathf.Cos(a) * 0.55f) + View.Up * (Mathf.Sin(a) * 0.2f);
                    size = 0.42f;
                }
                else
                {
                    at = head + View.Right * ((row - (inRow - 1) * 0.5f) * 0.6f)
                        + View.Up * ((stars > 0 ? 0.55f : 0.15f) + Mathf.Sin(Time.time * 3f + row) * 0.08f);
                    size = 0.6f;
                    row++;
                }
                renderer.transform.SetPositionAndRotation(at, View.Rotation);
                renderer.transform.localScale = new Vector3(size, size, 1f);
            }
        }
    }
}
