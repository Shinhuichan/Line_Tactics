using System.Collections.Generic;
using UnityEngine;

namespace LineTacticsArt
{
    public enum Anim { Idle, Walk, Attack, Special, Death, Idle2, Attack2, Death2, Scared, Flee }

    /// <summary>Resources/LTArt 의 스프라이트 시트를 불러와 잘라 쓰는 곳.</summary>
    public static class Library
    {
        public const int Directions = 8;           // S, SE, E, NE, N, NW, W, SW
        public const float Elevation = 38f;        // 굽기에 사용한 카메라 각도
        public static readonly int[] Frames = { 8, 8, 10, 10, 10, 12, 10, 10, 8, 8 };
        public static readonly float[] Fps = { 8f, 12f, 16f, 12f, 12f, 8f, 16f, 12f, 10f, 14f };

        static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

        // 유닛마다 매 프레임 찾으므로 글자를 이어 붙이지 않는 키를 따로 둔다.
        static readonly Dictionary<(string, Anim), Sprite[]> units = new Dictionary<(string, Anim), Sprite[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() { cache.Clear(); units.Clear(); }

        /// <summary>rows x columns 시트를 잘라 [row * columns + column] 배열로 돌려준다. 없으면 null.</summary>
        internal static Sprite[] Sheet(string path, int rows, int columns, float ortho, float centerZ)
        {
            if (cache.TryGetValue(path, out Sprite[] sprites)) return sprites;

            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null)
            {
                float w = (float)tex.width / columns; // 줄여서 가져온 시트는 칸이 정수로 나뉘지 않는다
                float h = (float)tex.height / rows;
                // 발밑(바닥 원점)이 pivot 이 되도록 계산
                Vector2 pivot = new Vector2(0.5f, 0.5f - centerZ * Mathf.Cos(Elevation * Mathf.Deg2Rad) / ortho);
                float pixelsPerUnit = w / ortho;    // 스프라이트 1 유닛 = 모형 1 유닛
                sprites = new Sprite[rows * columns];
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < columns; c++)
                        sprites[r * columns + c] = Sprite.Create(tex, new Rect(c * w, tex.height - (r + 1) * h, w, h),
                            pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            cache[path] = sprites;
            return sprites;
        }

        public static Sprite Unit(UnitSheet sheet, Anim anim, int direction, int frame)
        {
            int n = Frames[(int)anim];
            if (!units.TryGetValue((sheet.name, anim), out Sprite[] s))
                units[(sheet.name, anim)] = s = Sheet($"LTArt/Units/{sheet.name}_{anim.ToString().ToLowerInvariant()}", Directions, n, sheet.ortho, sheet.centerZ);
            return s == null ? null : s[direction * n + Mathf.Clamp(frame, 0, n - 1)];
        }

        /// <summary>두 번째 동작처럼 일부 유닛에만 있는 시트가 있는지 본다.</summary>
        public static bool Has(UnitSheet sheet, Anim anim) => Unit(sheet, anim, 0, 0) != null;

        public const int BuildStages = 4;

        /// <summary>짓는 중인 건물. progress 0~1 을 네 단계 그림(터 닦기, 1/4, 절반, 3/4 높이)으로 고른다. 없으면 null.</summary>
        public static Sprite Construction(string name, float ortho, float centerZ, float progress)
        {
            Sprite[] s = Sheet($"LTArt/Buildings/{name}_build", 1, BuildStages, ortho, centerZ);
            return s == null ? null : s[Mathf.Clamp((int)(progress * BuildStages), 0, BuildStages - 1)];
        }

        public static Sprite Building(PropSheet sheet, int frame)
        {
            Sprite[] s = Sheet($"LTArt/Buildings/{sheet.name}_idle", 1, 8, sheet.ortho, sheet.centerZ);
            return s == null ? null : s[frame % 8];
        }
    }

    public struct UnitSheet
    {
        public string name; public float ortho, centerZ, prefabScale, worldScale;
        public UnitSheet(string n, float o, float z, float prefab, float world = 1f)
        { name = n; ortho = o; centerZ = z; prefabScale = prefab; worldScale = world; }
    }

    public struct PropSheet
    {
        public string name; public float ortho, centerZ;
        public PropSheet(string n, float o, float z) { name = n; ortho = o; centerZ = z; }
    }
}
