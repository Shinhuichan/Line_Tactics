using System.Collections.Generic;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 그림에 덧입히는 실행 중 동작. 먼지, 조각, 연기 같은 작은 입자를 만든다.
    /// 게임 상태는 바꾸지 않는다. 끄려면 LTMotion.Enabled 를 false 로 둔다.
    /// </summary>
    public sealed class LTMotion : MonoBehaviour
    {
        public static bool Enabled = true;
        const int Limit = 400; // 대규모 전투에서도 늘어나지 않게 하는 상한

        sealed class Puff
        {
            public SpriteRenderer renderer; public Vector3 at, velocity; public Color color;
            public float age, life, from, to, fall;
        }

        static LTMotion instance;
        static Sprite dot;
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
        static void Emit(Vector3 at, Vector3 velocity, float from, float to, float life, Color color, float fall = 0f)
        {
            if (!Enabled || quitting || View.Fogged(at)) return;
            if (instance == null) instance = new GameObject("[LineTacticsMotion]").AddComponent<LTMotion>();
            var m = instance;
            if (m.live.Count >= Limit) return;
            Puff p = m.pool.Count > 0 ? m.pool.Pop() : null;
            if (p == null || p.renderer == null)
            {
                var go = new GameObject("puff");
                go.transform.SetParent(m.transform, false);
                p = new Puff { renderer = go.AddComponent<SpriteRenderer>() };
                p.renderer.sprite = Dot();
                p.renderer.sortingOrder = 1;
            }
            p.at = at; p.velocity = velocity; p.from = from; p.to = to; p.life = life; p.age = 0f; p.color = color; p.fall = fall;
            p.renderer.enabled = true;
            m.live.Add(p);
            Apply(p);
        }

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
            Transform t = p.renderer.transform;
            t.SetPositionAndRotation(p.at, View.Rotation);
            t.localScale = new Vector3(scale, scale, 1f);
            Color c = p.color;
            c.a *= 1f - k * k;
            p.renderer.color = c;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Puff p = live[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    p.renderer.enabled = false;
                    pool.Push(p);
                    live.RemoveAt(i);
                    continue;
                }
                p.velocity -= View.Up * (p.fall * dt);
                p.at += p.velocity * dt;
                Apply(p);
            }
        }

        static Sprite Dot()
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
