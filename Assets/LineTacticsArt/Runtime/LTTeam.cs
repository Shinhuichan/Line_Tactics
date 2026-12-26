using System.Collections.Generic;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 팀 구분: 내 편은 파랑, 상대는 빨강(색약 모드는 주황). 그림을 두 벌 두지 않고,
    /// 종족의 대표 색이 있는 부분과 굽을 때 칠해 둔 팀 색 부분만 셰이더(LTArt/Team)로 바꾼다.
    /// </summary>
    public static class TeamLook
    {
        static readonly Vector4 Marker = new Vector4(0.667f, 0.028f, 0f, 0f);   // ArtSource 의 'team' 색
        const float Blue = 0.62f, Red = 0.995f, Orange = 0.09f;
        static readonly Dictionary<int, Material> cache = new Dictionary<int, Material>();
        // 그림(텍스처)이 다른 곳끼리 재질을 같이 쓰면 성채에 병사 시트가 통째로 그려지는 일이 있어, 그림마다 재질을 따로 둔다.
        static readonly Dictionary<Material, Material> looks = new Dictionary<Material, Material>();             // 팀 색 재질 -> 원본
        static readonly Dictionary<(Material, Texture), Material> painted = new Dictionary<(Material, Texture), Material>();
        static Shader shader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { cache.Clear(); looks.Clear(); painted.Clear(); shader = null; }

        /// <summary>바꿀 것이 없거나 셰이더를 쓸 수 없으면 null(원래 재질을 쓴다).</summary>
        public static Material For(UnitRace race, bool skinned, bool enemy)
        {
            // 휴머닉의 원래 모습과 스킨의 팀 색은 처음부터 파랑이다.
            if (!enemy && (skinned || race == UnitRace.Humanic)) return null;
            float to = !enemy ? Blue : TeamColors.ColorBlind ? Orange : Red;
            int key = ((int)race * 2 + (skinned ? 1 : 0)) * 4 + (!enemy ? 0 : TeamColors.ColorBlind ? 2 : 1);
            if (cache.TryGetValue(key, out Material material) && material != null) return material;
            if (shader == null) shader = Resources.Load<Shader>("LTArt/Team/LTTeam");
            if (shader == null || !shader.isSupported) return null;

            Vector4 own = skinned ? Marker
                : race == UnitRace.Humanic ? new Vector4(0.6f, 0.06f, 0f, 0f)      // 파란 옷과 지붕
                : race == UnitRace.Angelic ? new Vector4(0.5f, 0.055f, 0f, 0f)     // 하늘빛 장식
                : new Vector4(0.008f, 0.03f, 0f, 0f);                             // 마족의 붉은 장식
            material = new Material(shader) { name = "LTTeam" };
            material.SetVector("_A", own);
            material.SetVector("_B", Marker);
            material.SetFloat("_To", to);
            cache[key] = material;
            looks[material] = material;
            return material;
        }

        /// <summary>팀 색 재질이면 이 그림 전용 재질로 바꿔 준다. 다른 재질은 그대로. 그림(sprite)을 바꿀 때마다 거쳐야 한다.</summary>
        public static Material With(Material material, Sprite sprite)
        {
            if (material == null || sprite == null || !looks.TryGetValue(material, out Material look)) return material;
            var key = (look, (Texture)sprite.texture);
            if (!painted.TryGetValue(key, out Material own) || own == null)
            {
                own = new Material(look) { name = "LTTeam", mainTexture = sprite.texture };
                painted[key] = own;
                looks[own] = look;
            }
            return own;
        }
    }
}
