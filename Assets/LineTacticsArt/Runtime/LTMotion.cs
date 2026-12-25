using System.Collections.Generic;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>건물 하나의 닳은 상태를 기억한다. 맞으면 흔들리고, 반쯤 부서지면 연기, 수리하면 반짝인다.</summary>
    public struct Wear
    {
        float lastHP, hurtAt, smokeAt, mendAt;
        bool known;

        public bool Hurting => known && LTMotion.Now - hurtAt < 0.1f;

        /// <summary>좌우로 흔들릴 폭을 돌려준다.</summary>
        public float Update(Vector3 ground, float world, float hp, float max, bool built)
        {
            float now = LTMotion.Now;
            if (!known) { known = true; lastHP = hp; hurtAt = -10f; }
            if (hp < lastHP - 1f && now - hurtAt > 0.25f)
            {
                hurtAt = now;
                Vector3 hit = ground + View.Right * (Random.Range(-1.2f, 1.2f) * world) + View.Up * (Random.Range(0.6f, 1.8f) * world);
                LTMotion.Chips(hit, 0.5f, 4, new Color(0.8f, 0.75f, 0.65f));
            }
            else if (built && hp > lastHP + 0.01f && now >= mendAt)
            {
                mendAt = now + 0.35f;
                LTMotion.Sparkle(ground + View.Up * world, 1.1f * world, 4, new Color(0.55f, 1f, 0.5f));
            }
            if (hp < lastHP - 1f || hp > lastHP) lastHP = hp;

            float health = max > 0f ? hp / max : 1f;
            if (built && health < 0.5f && hp > 0f && now >= smokeAt)
            {
                smokeAt = now + (health < 0.25f ? 0.09f : 0.3f);
                Vector3 from = ground + View.Right * ((Random.value < 0.5f ? -0.9f : 0.8f) * world) + View.Up * (1.5f * world);
                LTMotion.Smoke(from, 0.55f * world, false);
                if (health < 0.25f) LTMotion.Smoke(from, 0.5f * world, true);
            }

            float shake = (now - hurtAt) / 0.15f;
            return shake >= 0f && shake < 1f ? Mathf.Sin(shake * 20f) * 0.05f * world * (1f - shake) : 0f;
        }
    }

    /// <summary>부서진 건물이 흔들리며 주저앉는다. 그림만 남겼다가 사라진다.</summary>
    public sealed class Ruin : MonoBehaviour
    {
        SpriteRenderer body;
        Vector3 start, size;
        float age, world, next;

        public static void Leave(SpriteRenderer from, float world)
        {
            if (!LTMotion.Enabled || from == null || from.sprite == null || View.Fogged(from.transform.position)) return;
            var go = new GameObject("LTRuin");
            go.transform.SetPositionAndRotation(from.transform.position, from.transform.rotation);
            go.transform.localScale = from.transform.lossyScale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = from.sprite;
            renderer.sortingOrder = from.sortingOrder;
            var ruin = go.AddComponent<Ruin>();
            ruin.body = renderer; ruin.world = world;
            ruin.start = go.transform.position; ruin.size = go.transform.localScale;
            for (int i = 0; i < 3; i++)
                LTMotion.Chips(ruin.start + View.Up * (world * (0.6f + 0.5f * i)), 0.8f, 8, new Color(0.7f, 0.65f, 0.55f));
        }

        void Update()
        {
            age += LTMotion.Delta;
            float k = Mathf.Clamp01(age / 1.6f);
            transform.position = start + View.Right * (Mathf.Sin(age * 60f) * 0.08f * world * (1f - k));
            transform.localScale = new Vector3(size.x * (1f + 0.15f * k), size.y * (1f - 0.75f * k * k), size.z);
            float shade = 1f - 0.5f * k;
            body.color = new Color(shade, shade, shade, age < 1.6f ? 1f : 1f - (age - 1.6f) / 0.8f);
            if (age < 1.5f && age >= next)
            {
                next = age + 0.12f;
                Vector3 at = start + View.Right * (Random.Range(-2f, 2f) * world);
                LTMotion.Dust(at, 1.1f * world, 3);
                LTMotion.Smoke(at + View.Up * world, 0.7f * world, Random.value < 0.35f);
            }
            if (age > 2.4f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// 그림에 덧입히는 실행 중 동작. 먼지, 조각, 연기 같은 작은 입자를 만든다.
    /// 게임 상태는 바꾸지 않는다. 끄려면 LTMotion.Enabled 를 false 로 둔다.
    /// </summary>
    public sealed class LTMotion : MonoBehaviour
    {
        public static bool Enabled = true;
        const int Limit = 600; // 대규모 전투에서도 늘어나지 않게 하는 상한

        sealed class Puff
        {
            public SpriteRenderer renderer; public Vector3 at, velocity; public Color color;
            public float age, life, from, to, fall;
            // 날아가는 것: start 에서 end 까지 가고, 도착하면 조각이 튄다. 길쭉한 것은 wide x 배율을 준다.
            public Vector3 start, end; public bool travel; public float arc, angle, wide = 1f, fade = 1f;
            public bool soft; // 서서히 나타났다가 사라진다.
            public float spin; // 초당 도는 각도. 휘두른 자국에 쓴다.
        }

        static LTMotion instance;
        static Sprite dot, arrow;
        static bool quitting;
        readonly List<Puff> live = new List<Puff>();
        readonly Stack<Puff> pool = new Stack<Puff>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            instance = null; quitting = false;
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }

        static void OnQuit() { quitting = true; }

        /// <summary>at 에서 velocity 로 떠가며 크기가 from 에서 to 로 변하고 사라지는 점.</summary>
        static Puff Emit(Vector3 at, Vector3 velocity, float from, float to, float life, Color color, float fall = 0f, Sprite sprite = null)
        {
            if (!Enabled || quitting || (!Over && View.Fogged(at))) return null; // 끝난 뒤의 색종이는 화면 전체에
            // 화면 밖의 것은 만들지 않는다. 큰 싸움에서 보이는 효과가 밀려나지 않게.
            if (!OnScreen(at)) return null;
            if (instance == null) instance = new GameObject("[LineTacticsMotion]").AddComponent<LTMotion>();
            var m = instance;
            if (m.live.Count >= Limit) return null;
            Puff p = m.pool.Count > 0 ? m.pool.Pop() : null;
            if (p == null || p.renderer == null)
            {
                var go = new GameObject("puff");
                go.transform.SetParent(m.transform, false);
                p = new Puff { renderer = go.AddComponent<SpriteRenderer>() };
            }
            p.renderer.sprite = sprite != null ? sprite : Dot();
            p.renderer.sortingOrder = 1;
            p.travel = false; p.arc = 0f; p.angle = 0f; p.wide = 1f; p.fade = 1f; p.soft = false; p.spin = 0f;
            p.at = at; p.velocity = velocity; p.from = from; p.to = to; p.life = life; p.age = 0f; p.color = color; p.fall = fall;
            p.renderer.enabled = true;
            m.live.Add(p);
            Apply(p);
            return p;
        }

        /// <summary>게임이 끝나면 시간이 멈추므로 그때는 실제 시간으로 움직인다.</summary>
        internal static bool Over => GameManager.I != null && GameManager.I.IsGameOver;
        internal static float Now => Over ? Time.unscaledTime : Time.time;
        internal static float Delta => Over ? Time.unscaledDeltaTime : Time.deltaTime;

        /// <summary>퍼져 나가며 튀는 별빛. 완공, 수리, 마무리 일격에 쓴다.</summary>
        public static void Sparkle(Vector3 at, float size, int count, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = View.Right * (Random.Range(-1f, 1f) * size) + View.Up * (Random.Range(-0.3f, 1f) * size);
                Emit(at + offset + Vector3.back * 0.5f, View.Up * (size * Random.Range(0.6f, 1.4f)),
                     size * 0.22f, size * 0.04f, Random.Range(0.4f, 0.8f), color);
            }
        }

        static void Fly(Vector3 from, Vector3 to, Sprite sprite, float length, float thick, Color color, float speed, float arc = 0f)
        {
            float distance = Vector2.Distance(from, to);
            Puff p = Emit(from + Vector3.back * 0.5f, Vector3.zero, thick, thick, Mathf.Clamp(distance / speed, 0.08f, 0.45f), color, 0f, sprite);
            if (p == null) return;
            Vector3 d = to - from;
            p.travel = true; p.start = p.at; p.end = to + Vector3.back * 0.5f; p.arc = arc * distance; p.wide = length / thick;
            if (sprite != null) p.from = p.to = thick * 3f;
            if (sprite != null) p.wide = length / (thick * 3f); p.fade = 0f;
            p.angle = Mathf.Atan2(Vector3.Dot(d, View.Up), Vector3.Dot(d, View.Right)) * Mathf.Rad2Deg;
            Apply(p);
        }

        static void Beam(Vector3 from, Vector3 to, float thick, Color color, float life)
        {
            Vector3 d = to - from;
            Puff p = Emit((from + to) * 0.5f + Vector3.back * 0.5f, Vector3.zero, thick, thick * 0.2f, life, color);
            if (p == null) return;
            p.wide = new Vector2(Vector3.Dot(d, View.Right), Vector3.Dot(d, View.Up)).magnitude / thick;
            p.angle = Mathf.Atan2(Vector3.Dot(d, View.Up), Vector3.Dot(d, View.Right)) * Mathf.Rad2Deg;
            Apply(p);
        }

        /// <summary>바닥에 퍼지는 둥근 테. 강타, 폭발, 등장에 쓴다. from, to 는 가로 지름.</summary>
        public static void Shockwave(Vector3 at, float from, float to, float life, Color color)
        {
            // 링 그림의 지름은 1.1 이다.
            Puff p = Emit(at + Vector3.forward * 0.4f, Vector3.zero, from * 0.55f, to * 0.55f, life, color, 0f, UnitSkin.Ring());
            if (p == null) return;
            p.wide = 1f / 0.6f; // 바닥에 누운 타원
            Apply(p);
        }

        /// <summary>번쩍. 무언가 맞은 자리.</summary>
        public static void Flash(Vector3 at, float size, Color color)
        {
            Emit(at + Vector3.back * 0.55f, Vector3.zero, size * 0.4f, size, 0.12f, color);
        }

        /// <summary>타격: 번쩍이는 별 모양과 사방으로 뻗는 선. power 1 = 보통 병사, 2 = 거대한 것.</summary>
        public static void Impact(Vector3 at, float power, Color color)
        {
            float turn = Random.Range(0f, 45f);
            Puff p = Emit(at + Vector3.back * 0.58f, Vector3.zero, 0.55f * power, 1.35f * power, 0.13f, color, 0f, Star());
            if (p == null) return;
            p.angle = turn; Apply(p);
            p = Emit(at + Vector3.back * 0.6f, Vector3.zero, 0.3f * power, 0.75f * power, 0.1f, Color.white, 0f, Star());
            if (p != null) { p.angle = turn + 22.5f; Apply(p); }
            if (Busy) return;
            int lines = power >= 1.5f ? 8 : 5;
            for (int i = 0; i < lines; i++)
            {
                float a = turn + 360f / lines * i + Random.Range(-12f, 12f);
                Vector3 d = View.Right * Mathf.Cos(a * Mathf.Deg2Rad) + View.Up * Mathf.Sin(a * Mathf.Deg2Rad);
                p = Emit(at + d * (0.3f * power) + Vector3.back * 0.57f, d * (5.5f * power), 0.09f * power, 0.02f, 0.16f,
                    Color.Lerp(color, Color.white, i % 2 == 0 ? 0.7f : 0.1f));
                if (p == null) continue;
                p.wide = 5f; p.angle = a; Apply(p);
            }
            if (power >= 1.5f)
            {
                Shockwave(at - View.Up * 0.35f, 0.4f, 1.7f * power, 0.24f, new Color(color.r, color.g, color.b, 0.8f));
                Chips(at, 0.3f * power, 5, color);
            }
        }

        static Sprite star;

        static Sprite Star()
        {
            if (star != null) return star;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // 긴 가시 넷과 짧은 가시 넷.
                    float a = Mathf.Atan2(dy, dx);
                    float tip = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4f)), 6f) * (Mathf.Cos(a * 2f) * Mathf.Cos(a * 2f) > 0.5f ? 1f : 0.62f);
                    float edge = 0.24f + 0.76f * tip;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((edge - d) * 14f)));
                }
            tex.Apply();
            star = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size); // 지름 1
            return star;
        }

        static float Power(UnitController unit) =>
            unit.unitType == UnitType.Giant || unit.unitType == UnitType.Gluttony || unit.monarch ? 1.9f
            : unit.unitType == UnitType.Cavalry || unit.maxHP >= 300f ? 1.5f : 1f;

        static Color HitColor(UnitRace race) =>
            race == UnitRace.Angelic ? new Color(1f, 0.85f, 0.3f) : race == UnitRace.Demonic ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.8f, 0.25f);

        /// <summary>폭발이나 불이 남기는 그을음.</summary>
        public static void Scorch(Vector3 at, float size)
        {
            Puff p = Emit(at + Vector3.forward * 0.6f, Vector3.zero, size * 0.6f, size * 0.62f, 6f, new Color(0.12f, 0.08f, 0.06f, 0.35f));
            if (p == null) return;
            p.wide = 1.6f;
            Apply(p);
        }

        /// <summary>쓰러진 자리에서 종족마다 다른 빛이 떠오른다.</summary>
        public static void Soul(Vector3 at, UnitRace race, float size)
        {
            Color color = race == UnitRace.Angelic ? new Color(1f, 0.9f, 0.5f, 0.9f)
                        : race == UnitRace.Demonic ? new Color(0.65f, 0.35f, 0.95f, 0.8f)
                        : new Color(0.92f, 0.95f, 1f, 0.7f);
            for (int i = 0; i < 5; i++)
                Emit(at + View.Right * (Random.Range(-0.4f, 0.4f) * size) + View.Up * (i * 0.12f * size) + Vector3.back * 0.5f,
                     View.Up * (size * Random.Range(0.7f, 1.3f)) + View.Right * (size * Random.Range(-0.25f, 0.25f)),
                     size * (i == 0 ? 0.36f : 0.18f), size * 0.04f, Random.Range(0.6f, 1.1f), color);
        }

        /// <summary>지나간 자리에 남는 흐린 몸. 순간 이동과 빠른 질주에 쓴다.</summary>
        public static void Ghost(SpriteRenderer body, Vector3 at, Color color, float life)
        {
            if (body == null || body.sprite == null) return;
            float scale = body.transform.lossyScale.x;
            Emit(at + Vector3.forward * 0.02f, Vector3.zero, scale, scale, life, color, 0f, body.sprite);
        }

        /// <summary>상태에 따라 몸에서 올라오는 것. 독은 거품, 화상은 불티, 기절은 별.</summary>
        public static void Ailment(Vector3 at, float size, Color color, bool circle)
        {
            Vector3 offset = circle
                ? View.Right * (Mathf.Sin(Time.time * 9f) * size * 0.45f) + View.Up * (size * 1.5f + Mathf.Cos(Time.time * 9f) * size * 0.12f)
                : View.Right * (Random.Range(-0.4f, 0.4f) * size) + View.Up * (size * Random.Range(0.2f, 0.9f));
            Emit(at + offset + Vector3.back * 0.5f, circle ? Vector3.zero : View.Up * (size * Random.Range(0.8f, 1.5f)),
                 size * 0.22f, size * 0.06f, circle ? 0.25f : 0.6f, color);
        }

        static Sprite chunk;

        /// <summary>일꾼이 지고 가는 덩어리. 테두리를 두른 육각 돌.</summary>
        public static Sprite Chunk()
        {
            if (chunk != null) return chunk;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / size * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                    float d = Mathf.Max(dx, dy * 0.87f + dx * 0.5f);
                    bool shine = x < 14 && y > 18;
                    tex.SetPixel(x, y, d > 0.98f ? Color.clear : d > 0.76f ? new Color(0.08f, 0.07f, 0.1f, 1f)
                                       : shine ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f));
                }
            tex.Apply();
            chunk = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return chunk;
        }

        static float confettiAt;

        /// <summary>이기면 색종이가, 지면 재가 내린다.</summary>
        static void Ending(Camera camera)
        {
            float now = Time.unscaledTime;
            if (now < confettiAt && confettiAt - now < 1f) return;
            confettiAt = now + 0.04f;
            float h = camera.orthographicSize, w = h * camera.aspect;
            Vector3 center = camera.transform.position;
            center.z = -1f;
            bool won = GameManager.I.PlayerWon;
            for (int i = 0; i < (won ? 3 : 1); i++)
            {
                Vector3 at = center + View.Right * Random.Range(-w, w) + View.Up * Random.Range(0.2f * h, h * 1.1f);
                Color c = won ? Color.HSVToRGB(Random.value, 0.65f, 1f) : new Color(0.25f, 0.23f, 0.26f, 0.75f);
                Puff p = Emit(at, View.Right * Random.Range(-1f, 1f) - View.Up * Random.Range(2f, won ? 5f : 3f), 0.22f, 0.2f, 2.6f, c);
                if (p == null) continue;
                p.wide = won ? 1.8f : 1f;
                p.angle = Random.Range(0f, 180f);
                Apply(p);
            }
        }

        /// <summary>
        /// 버티기로 들어간 병력의 상태 이상이 풀렸을 때 건물에서 부른다. at 은 건물의 위치.
        /// </summary>
        public static void Recover(Vector3 at)
        {
            Color clear = new Color(0.75f, 0.97f, 1f);
            Shockwave(at - View.Up * 0.3f, 0.8f, 4f, 0.5f, clear);
            Sparkle(at + View.Up * 0.8f, 1.4f, 10, clear);
        }

        /// <summary>안에서 체력과 보호막이 차오르는 동안 피어오르는 십자 표시.</summary>
        public static void Mend(Vector3 at, Color color)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = View.Right * ((i - 1) * 0.8f + Random.Range(-0.25f, 0.25f)) + View.Up * Random.Range(0.4f, 1.3f);
                Puff p = Emit(at + offset + Vector3.back * 0.5f, View.Up * Random.Range(0.8f, 1.3f), 0.55f, 0.4f, Random.Range(0.8f, 1.1f), color, 0f, Plus());
                if (p != null) { p.soft = true; Apply(p); }
            }
        }

        static Sprite plus;

        static Sprite Plus()
        {
            if (plus != null) return plus;
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - size / 2f), dy = Mathf.Abs(y + 0.5f - size / 2f);
                    bool inside = (dx < 4f && dy < 10f) || (dy < 4f && dx < 10f);
                    bool edge = (dx < 6f && dy < 12f) || (dy < 6f && dx < 12f);
                    tex.SetPixel(x, y, inside ? Color.white : edge ? new Color(0.08f, 0.2f, 0.12f, 1f) : Color.clear);
                }
            tex.Apply();
            plus = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return plus;
        }

        static float cloudAt, leafAt;
        static int towerOwner = Watchtower.NONE;

        /// <summary>감시탑의 주인이 바뀌면 그 색의 빛이 퍼진다. 안개 속에서는 보이지 않는다.</summary>
        static void Tower()
        {
            int owner = Watchtower.Owner[0];
            if (owner == towerOwner) return;
            towerOwner = owner;
            if (owner == Watchtower.NONE) return;
            Vector3 at = Watchtower.At(0);
            Color color = owner == 0 ? new Color(0.35f, 0.65f, 1f) : new Color(1f, 0.4f, 0.3f);
            Shockwave(at, 1f, 8f, 0.7f, color);
            Shockwave(at, 0.5f, 5f, 0.45f, Color.white);
            Sparkle(at + View.Up * 2f, 1.6f, 20, color);
        }

        /// <summary>풀밭 위로 구름 그늘이 지나가고 가끔 잎이 날린다. 화면이 살아 있게 하는 정도로만 옅게.</summary>
        public static void Ambient()
        {
            var camera = Camera.main;
            if (!Enabled || camera == null || !camera.orthographic || GameManager.I == null || !GameManager.I.isGameStarted) return;
            if (Over) { Ending(camera); return; }
            Tower();
            float now = Time.time, h = camera.orthographicSize, w = h * camera.aspect;
            Vector3 center = camera.transform.position;
            center.z = 0f;
            if (now >= cloudAt || cloudAt - now > 30f)
            {
                cloudAt = now + Random.Range(5f, 9f);
                Vector3 at = center + View.Right * Random.Range(-w, w * 0.5f) + View.Up * Random.Range(-h, h) + Vector3.forward * 0.7f;
                float size = Random.Range(7f, 13f);
                Puff p = Emit(at, View.Right * 0.7f - View.Up * 0.15f, size, size, 22f, new Color(0.05f, 0.1f, 0.15f, 0.09f));
                if (p != null) { p.soft = true; p.wide = 1.8f; Apply(p); }
            }
            if (now >= leafAt || leafAt - now > 10f)
            {
                leafAt = now + Random.Range(1.2f, 2.8f);
                Vector3 at = center + View.Right * Random.Range(-w, w) + View.Up * Random.Range(-h * 0.6f, h) + Vector3.back;
                Color c = Random.value < 0.6f ? new Color(0.45f, 0.62f, 0.25f, 0.85f) : new Color(0.9f, 0.72f, 0.3f, 0.85f);
                Puff p = Emit(at, View.Right * Random.Range(0.5f, 1.3f) - View.Up * Random.Range(0.3f, 0.8f), 0.16f, 0.14f, 3.5f, c);
                if (p != null) { p.soft = true; p.wide = 1.7f; p.angle = Random.Range(-40f, 40f); Apply(p); }
            }
        }

        /// <summary>바라보는 쪽에서 가장 가까운 적. 게임 코드가 대상을 공개하지 않아 방향으로 고른다.</summary>
        static bool FindTarget(UnitController unit, out Vector3 at)
        {
            Vector3 from = unit.transform.position, forward = unit.transform.up;
            forward.z = 0f;
            bool anyWay = UnitKinds.IsWork(unit.unitType); // 길목 건물은 돌지 않는다.
            float best = unit.attackRange + 2.5f, reach = best;
            at = from;
            bool found = false;
            var units = UnitController.activeUnits;
            for (int i = 0; i < units.Count; i++)
            {
                UnitController other = units[i];
                if (other == null || other.isDead || other.CompareTag(unit.gameObject.tag)) continue;
                Vector3 d = other.transform.position - from; d.z = 0f;
                float length = d.magnitude;
                if (length >= best || (!anyWay && Vector3.Dot(d.normalized, forward.normalized) < 0.9f)) continue;
                best = length; at = other.transform.position; found = true;
            }
            foreach (var b in BaseController.activeBases)
            {
                if (b == null || b.CompareTag(unit.gameObject.tag)) continue;
                Vector3 d = b.transform.position - from; d.z = 0f;
                float length = d.magnitude - 1f;
                if (length >= Mathf.Min(best, reach) || (!anyWay && Vector3.Dot(d.normalized, forward.normalized) < 0.85f)) continue;
                best = length; at = b.transform.position; found = true;
            }
            return found;
        }

        /// <summary>공격 순간: 원거리는 유닛에 맞는 것을 날려 보내고, 근접은 맞은 자리에 불꽃을 튀긴다.</summary>
        public static void Strike(UnitController unit, Vector3 muzzle)
        {
            if (!Enabled || unit == null || !FindTarget(unit, out Vector3 target)) return;
            Vector3 hit = target + View.Up * 0.35f;
            string type = unit.unitType.ToString();
            if (!unit.isRangedUnit && !Busy && Melee(type, unit, muzzle, hit)) { Impact(hit, Power(unit), HitColor(unit.unitRace)); return; }
            Color wood = new Color(0.45f, 0.3f, 0.16f), light = new Color(1f, 0.95f, 0.65f);
            switch (type)
            {
                case "Skeleton" when unit.isRangedUnit:
                case "Archer": case "BaseArcher": Fly(muzzle, hit, Arrow(), 0.85f, 0.75f, wood, 26f, 0.08f); break;
                case "Ballista": case "Turret": Fly(muzzle, hit, Arrow(), 1.6f, 1.15f, wood, 30f); break;
                case "Harpooner": Fly(muzzle, hit, Arrow(), 1.4f, 1.0f, new Color(0.28f, 0.2f, 0.3f), 24f, 0.05f); break;
                case "Mage": Fly(muzzle, hit, null, 0.75f, 0.5f, new Color(1f, 0.55f, 0.15f), 14f, 0.18f); break;
                case "Medusa": Fly(muzzle, hit, null, 0.55f, 0.36f, new Color(0.45f, 0.9f, 0.35f), 18f); break;
                case "Necromancer": Fly(muzzle, hit, null, 0.55f, 0.4f, new Color(0.62f, 0.3f, 0.95f), 15f, 0.1f); break;
                case "Succubus": Fly(muzzle, hit, null, 0.5f, 0.34f, new Color(1f, 0.4f, 0.65f), 16f, 0.06f); break;
                case "Gargoyle": Fly(muzzle, hit, null, 0.42f, 0.42f, new Color(0.55f, 0.52f, 0.5f), 18f, 0.2f); break;
                case "Trumpeter": Fly(muzzle, hit, null, 0.3f, 0.6f, new Color(0.85f, 0.7f, 1f, 0.7f), 16f); break;
                case "Radiant": case "Seraph": case "Sentinel": Fly(muzzle, hit, null, 0.9f, 0.24f, light, 30f); break;
                case "Luminar": Beam(muzzle, hit, 0.4f, light, 0.3f); Sparkle(hit, 0.6f, 6, light); Flash(hit, 1.6f, light); Shockwave(target, 0.6f, 3f, 0.35f, light); Scorch(target, 1.2f); break;
                case "Arbiter": Beam(hit + View.Up * 4.5f, hit, 0.7f, new Color(1f, 0.95f, 0.7f, 0.85f), 0.35f); Sparkle(hit, 0.9f, 8, light); Flash(hit, 2.2f, light); Shockwave(target, 1f, 4.2f, 0.45f, light); break;
                case "Giant": case "Cavalry": case "Gluttony":
                    Flash(hit, 1.1f, Color.white); Shockwave(target, 0.5f, 2.6f, 0.3f, new Color(1f, 0.95f, 0.8f, 0.8f)); Dust(target, 0.6f, 4); break;
                default:
                    if (unit.isRangedUnit) Fly(muzzle, hit, null, 0.4f, 0.24f, light, 22f);
                    else Impact(hit, Power(unit), HitColor(unit.unitRace));
                    break;
            }
            if (type == "Giant" || type == "Cavalry" || type == "Gluttony") Impact(hit, Power(unit), HitColor(unit.unitRace));
        }

        /// <summary>근접 공격은 무기마다 다른 자국을 남긴다. 따로 정한 것이 없으면 false.</summary>
        static bool Melee(string type, UnitController unit, Vector3 muzzle, Vector3 hit)
        {
            Vector3 forward = unit.transform.up;
            float angle = Mathf.Atan2(Vector3.Dot(forward, View.Up), Vector3.Dot(forward, View.Right)) * Mathf.Rad2Deg;
            Color steel = new Color(1f, 1f, 1f, 0.95f);
            Color blade = unit.unitRace == UnitRace.Angelic ? new Color(1f, 0.9f, 0.45f, 0.95f)
                        : unit.unitRace == UnitRace.Demonic ? new Color(1f, 0.45f, 0.4f, 0.95f) : steel;
            switch (type)
            {
                case "Swordsman": case "Skeleton": case "Warden": case "Guardian": case "SkyBlade":
                    // 좌우로 번갈아 벤다.
                    int side = (Time.frameCount & 1) == 0 ? 1 : -1;
                    Slash(hit, angle + 40f * side, 1.3f, blade, -500f * side);
                    Flash(hit, 0.45f, steel);
                    return true;
                case "Assassin": case "Phantom":
                    Color shade = type == "Assassin" ? new Color(0.75f, 0.5f, 1f, 0.95f) : blade;
                    Slash(hit, angle + 55f, 1.1f, shade, -350f);
                    Slash(hit, angle - 55f, 1.1f, shade, 350f);
                    return true;
                case "Spearman":
                    Beam(muzzle, hit + forward.normalized * 0.45f, 0.16f, steel, 0.14f);
                    Flash(hit, 0.55f, steel);
                    return true;
                case "Shielder": case "Bulwark":
                    Shockwave(hit, 0.3f, 1.6f, 0.2f, blade);
                    Chips(hit, 0.22f, 3, new Color(1f, 0.85f, 0.45f));
                    return true;
                case "Corpse": case "BaseCorpse": case "Skirmisher":
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 at = hit + View.Right * (i * 0.26f) + View.Up * (i * 0.05f);
                        Puff p = Emit(at + Vector3.back * 0.5f, View.Up * -1.2f, 0.12f, 0.06f, 0.2f, new Color(0.95f, 0.25f, 0.25f, 0.95f));
                        if (p == null) continue;
                        p.wide = 7f; p.angle = 62f;
                        Apply(p);
                    }
                    return true;
                default: return false;
            }
        }

        static void Slash(Vector3 at, float angle, float size, Color color, float spin)
        {
            Puff p = Emit(at + Vector3.back * 0.5f, Vector3.zero, size * 0.85f, size * 1.15f, 0.17f, color, 0f, Crescent());
            if (p == null) return;
            p.angle = angle - spin * 0.085f; p.spin = spin; // 휘두르는 가운데에서 공격 방향을 본다.
            Apply(p);
        }

        static Sprite crescent;

        static Sprite Crescent()
        {
            if (crescent != null) return crescent;
            const int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    bool inside = dx * dx + dy * dy <= 0.96f && (dx + 0.4f) * (dx + 0.4f) + dy * dy > 0.96f;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            tex.Apply();
            crescent = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return crescent;
        }

        static int viewFrame = -1;
        static Vector3 viewCenter, viewRight, viewUp;
        static float halfWidth, halfHeight;

        static bool OnScreen(Vector3 at)
        {
            if (viewFrame != Time.frameCount)
            {
                viewFrame = Time.frameCount;
                var camera = Camera.main;
                bool flat = camera != null && camera.orthographic;
                halfHeight = flat ? camera.orthographicSize : 10000f;
                halfWidth = flat ? halfHeight * camera.aspect : 10000f;
                viewCenter = flat ? camera.transform.position : Vector3.zero;
                viewRight = View.Right;
                viewUp = View.Up;
            }
            Vector3 d = at - viewCenter;
            return Mathf.Abs(Vector3.Dot(d, viewRight)) < halfWidth + 5f && Mathf.Abs(Vector3.Dot(d, viewUp)) < halfHeight + 5f;
        }

        /// <summary>효과가 많이 쌓였거나 멀리서 볼 때. 이럴 때는 꾸밈 효과를 건너뛴다.</summary>
        public static bool Busy => (instance != null && instance.live.Count > 250) || halfHeight > 24f && halfHeight < 10000f;

        /// <summary>발밑에서 좌우로 퍼지는 먼지.</summary>
        public static void Dust(Vector3 feet, float size, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float side = count == 1 ? Random.Range(-1f, 1f) : (i % 2 == 0 ? -1f : 1f) * Random.Range(0.4f, 1f);
                Vector3 v = View.Right * (side * size * 1.6f) + View.Up * (Random.Range(0.1f, 0.6f) * size);
                Emit(feet + View.Right * (side * size * 0.25f) + Vector3.back * 0.05f, v,
                     size * 0.25f, size * 0.7f, Random.Range(0.3f, 0.5f), new Color(0.86f, 0.8f, 0.66f, 0.75f));
            }
        }

        /// <summary>맞은 자리에서 튀는 조각. 떨어지며 사라진다.</summary>
        public static void Chips(Vector3 at, float size, int count, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 v = View.Right * (Random.Range(-1f, 1f) * size * 3f) + View.Up * (Random.Range(0.8f, 2.6f) * size);
                Emit(at + Vector3.back * 0.5f, v, size * 0.2f, size * 0.08f, Random.Range(0.25f, 0.45f), color, size * 9f);
            }
        }

        /// <summary>천천히 올라가는 연기.</summary>
        public static void Smoke(Vector3 at, float size, bool fire)
        {
            Vector3 v = View.Up * (size * Random.Range(1.0f, 1.6f)) + View.Right * (size * Random.Range(-0.2f, 0.4f));
            Color c = fire ? new Color(1f, Random.Range(0.45f, 0.75f), 0.15f, 0.9f) : new Color(0.3f, 0.29f, 0.32f, 0.65f);
            Emit(at + Vector3.back * 0.5f, v, size * (fire ? 0.6f : 0.45f), size * (fire ? 0.15f : 1.2f), fire ? 0.5f : 1.3f, c);
        }

        static void Apply(Puff p)
        {
            float k = p.age / p.life;
            float scale = Mathf.Lerp(p.from, p.to, k);
            float angle = p.angle + p.spin * p.age;
            if (p.travel)
            {
                p.at = Vector3.Lerp(p.start, p.end, k) + View.Up * (p.arc * 4f * k * (1f - k));
                // 포물선을 따라 앞머리를 기울인다.
                angle += Mathf.Atan(p.arc * 4f * (1f - 2f * k) / Mathf.Max(0.5f, Vector2.Distance(p.start, p.end))) * Mathf.Rad2Deg * Mathf.Cos(p.angle * Mathf.Deg2Rad);
            }
            Transform t = p.renderer.transform;
            t.SetPositionAndRotation(p.at, View.Rotation * Quaternion.Euler(0f, 0f, angle));
            t.localScale = new Vector3(scale * p.wide, scale, 1f);
            Color c = p.color;
            c.a *= p.soft ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) : 1f - k * k * p.fade;
            p.renderer.color = c;
        }

        void Update()
        {
            float dt = Delta;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Puff p = live[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    p.renderer.enabled = false;
                    live.RemoveAt(i);
                    bool arrived = p.travel;
                    Vector3 end = p.end;
                    Color color = p.color;
                    pool.Push(p);
                    if (arrived)
                    {
                        Chips(end, 0.28f, 3, Color.Lerp(color, Color.white, 0.5f));
                        Impact(end, 0.8f, Color.Lerp(color, new Color(1f, 0.85f, 0.3f), 0.6f));
                        // 불덩이는 터지며 자국을 남긴다.
                        if (color.r > 0.95f && color.g < 0.6f && color.b < 0.3f) { Shockwave(end, 0.5f, 2.4f, 0.3f, color); Scorch(end - View.Up * 0.3f, 1.1f); }
                    }
                    continue;
                }
                p.velocity -= View.Up * (p.fall * dt);
                p.at += p.velocity * dt;
                Apply(p);
            }
        }

        static Sprite Arrow()
        {
            if (arrow != null) return arrow;
            const int w = 48, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float off = Mathf.Abs(y + 0.5f - h * 0.5f);
                    bool shaft = off < 2.2f && x < 38;
                    bool head = x >= 34 && off < (w - x) * 0.55f;
                    bool feather = x < 10 && off < 6f - x * 0.3f;
                    tex.SetPixel(x, y, head ? new Color(0.6f, 0.62f, 0.7f, 1f) : shaft || feather ? Color.white : Color.clear);
                }
            tex.Apply();
            arrow = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w); // 길이 1, 높이 1/3
            return arrow;
        }

        internal static Sprite Dot()
        {
            if (dot != null) return dot;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 5f)));
                }
            tex.Apply();
            dot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size); // 지름 1
            return dot;
        }
    }
}
