using System.Collections.Generic;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 용암, 폭발, 검기, 보호막처럼 도형으로만 보이던 효과를 그림으로 바꾼다(Resources/LTArt/Area, ArtSource/areafx.py).
    /// 그림은 칸 끝까지가 효과 범위이므로, 부르는 쪽은 판정에 쓰는 반지름과 크기를 그대로 넘긴다.
    /// </summary>
    public static class AreaFx
    {
        static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();
        const float Round = 1.022f; // 원 그림의 가장자리가 칸 끝에서 살짝 안쪽이라 그만큼 키운다

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() => sheets.Clear();

        /// <summary>가로 한 줄 시트를 자른 그림. 한 장의 너비가 1 이다. 없으면 null.</summary>
        public static Sprite[] Frames(string name, int count)
        {
            if (sheets.TryGetValue(name, out Sprite[] frames) && (frames == null || frames[0] != null)) return frames;
            Texture2D tex = Resources.Load<Texture2D>("LTArt/Area/" + name);
            frames = null;
            if (tex != null)
            {
                float w = (float)tex.width / count;
                frames = new Sprite[count];
                for (int i = 0; i < count; i++)
                    frames[i] = Sprite.Create(tex, new Rect(i * w, 0, w, tex.height), new Vector2(0.5f, 0.5f), w, 0, SpriteMeshType.FullRect);
            }
            sheets[name] = frames;
            return frames;
        }

        /// <summary>마법(magic) 또는 폭탄 폭발. radius 는 피해 반지름.</summary>
        public static bool Blast(Vector3 at, float radius, bool magic) =>
            Once(magic ? "magic" : "bomb", 10, 18f, at, 0f, Vector2.one * (radius * 2f * Round), 2);

        public static bool Stench(Vector3 at, float radius) => Once("stench", 8, 10f, at, 0f, Vector2.one * (radius * 2f * Round), 2);

        public static bool Shatter(Vector3 at, float radius) => Once("shatter", 8, 16f, at, 0f, Vector2.one * (radius * 2f * Round), 2);

        /// <summary>내려찍기의 직사각형. angle 은 위쪽이 치는 방향이 되는 각도.</summary>
        public static bool Smash(Vector3 at, float angle, float width, float length) =>
            Once("smash", 8, 14f, at, angle, new Vector2(width, length * 0.5f), 0);

        static bool Once(string name, int count, float fps, Vector3 at, float angle, Vector2 size, int order)
        {
            Sprite[] frames = Art.Enabled ? Frames(name, count) : null;
            if (frames == null) return false;
            if (FogView.Active && !FogOfWar.Sees(0, at)) return true; // 안개 속의 일은 보이지 않는다
            var go = new GameObject("LTArea_" + name);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, angle));
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            go.AddComponent<AreaAnim>().Play(renderer, frames, fps, false);
            return true;
        }

        /// <summary>용암 장판. 장판 오브젝트의 1x1 상자(배율로 크기를 정한다)를 그림이 그대로 덮는다.</summary>
        public static void Lava(GameObject zone)
        {
            Sprite[] frames = Art.Enabled ? Frames("lava", 8) : null;
            if (frames == null) return;
            var old = zone.GetComponent<SpriteRenderer>();
            var renderer = Child(zone.transform, old != null ? old.sortingOrder : 0);
            var rect = frames[0].rect;
            renderer.transform.localScale = new Vector3(1f, rect.width / rect.height, 1f);
            if (old != null) old.enabled = false;
            renderer.gameObject.AddComponent<AreaAnim>().Play(renderer, frames, 9f, true);
        }

        /// <summary>창병의 검기. 원래 그림의 가로 폭을 지킨다.</summary>
        public static void Wave(GameObject projectile)
        {
            Sprite[] frames = Art.Enabled ? Frames("wave", 4) : null;
            var old = projectile.GetComponent<SpriteRenderer>();
            if (frames == null || old == null || old.sprite == null) return;
            float width = old.sprite.bounds.size.x * Mathf.Abs(projectile.transform.localScale.x);
            var renderer = Child(projectile.transform, 2);
            old.enabled = false;
            var anim = renderer.gameObject.AddComponent<AreaAnim>();
            anim.worldWidth = width;
            anim.Play(renderer, frames, 14f, true);
        }

        /// <summary>보호막 틀의 원을 방울 그림으로 바꾼다. 크기와 색은 그대로 둔다.</summary>
        public static void Bubble(GameObject shield)
        {
            Sprite[] frames = Art.Enabled ? Frames("bubble", 6) : null;
            var old = shield.GetComponent<SpriteRenderer>();
            if (frames == null || old == null || old.sprite == null) return;
            var renderer = Child(shield.transform, 2);
            renderer.transform.localScale = Vector3.one * (old.sprite.bounds.size.x * Round);
            renderer.color = new Color(old.color.r, old.color.g, old.color.b, Mathf.Clamp(old.color.a * 2.4f, 0.6f, 1f));
            old.enabled = false;
            renderer.gameObject.AddComponent<AreaAnim>().Play(renderer, frames, 6f, true);
        }

        static SpriteRenderer Child(Transform parent, int order)
        {
            var renderer = new GameObject("LTArea").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sortingOrder = order;
            return renderer;
        }

        /// <summary>범위 선을 점선으로 바꾼다. 재질을 따로 쓰는 선에만 부른다.</summary>
        public static void Dashed(LineRenderer line)
        {
            Texture2D tex = Art.Enabled ? Resources.Load<Texture2D>("LTArt/Area/dash") : null;
            if (tex == null) return;
            tex.wrapMode = TextureWrapMode.Repeat;
            line.material.mainTexture = tex;
            line.textureMode = LineTextureMode.Tile;
            line.material.mainTextureScale = new Vector2(1.6f, 1f);
        }

        /// <summary>지름 1 의 점선 범위 원(SpriteRenderer 용). 없으면 null.</summary>
        public static Sprite Range(float radius)
        {
            Sprite[] frames = Art.Enabled ? Frames(radius > 7f ? "range_l" : "range_s", 1) : null;
            return frames?[0];
        }
    }

    /// <summary>범위 효과의 장면 넘기기.</summary>
    public sealed class AreaAnim : MonoBehaviour
    {
        public float worldWidth; // 0 보다 크면 부모 배율과 상관없이 이 너비를 지킨다(뒤집힌 부모도 바로 세운다)
        SpriteRenderer body;
        Sprite[] frames;
        float fps, age;
        bool loop;

        public void Play(SpriteRenderer renderer, Sprite[] sheet, float speed, bool repeat)
        {
            body = renderer;
            frames = sheet;
            fps = speed;
            loop = repeat;
            body.sprite = sheet[0];
        }

        void LateUpdate()
        {
            if (frames == null) return;
            age += Time.deltaTime;
            int i = (int)(age * fps);
            if (!loop && i >= frames.Length) { Destroy(gameObject); return; }
            body.sprite = frames[i % frames.Length];
            if (worldWidth <= 0f) return;
            Vector3 parent = transform.parent.localScale;
            if (Mathf.Abs(parent.x) > 0.001f && Mathf.Abs(parent.y) > 0.001f)
                transform.localScale = new Vector3(worldWidth / parent.x, worldWidth / parent.y, 1f);
        }
    }
}
