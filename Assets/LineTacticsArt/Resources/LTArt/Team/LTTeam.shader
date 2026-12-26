// 팀 색: 그림에서 정해 둔 색상(A, B)의 부분만 팀의 색상으로 돌린다. 명암은 그대로 둔다.
Shader "LineTactics/TeamColor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _A ("Source A (hue, width)", Vector) = (0.667, 0.028, 0, 0)
        _B ("Source B (hue, width)", Vector) = (0.667, 0.028, 0, 0)
        _To ("Team hue", Float) = 0.995
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #include "UnitySprites.cginc"

            float4 _A, _B;
            float _To;

            float3 ToHsv(float3 c)
            {
                float4 p = c.g < c.b ? float4(c.bg, -1.0, 2.0/3.0) : float4(c.gb, 0.0, -1.0/3.0);
                float4 q = c.r < p.x ? float4(p.xyw, c.r) : float4(c.r, p.yzx);
                float d = q.x - min(q.w, q.y);
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-5)), d / (q.x + 1e-5), q.x);
            }

            float3 ToRgb(float3 c)
            {
                float3 p = abs(frac(c.xxx + float3(1.0, 2.0/3.0, 1.0/3.0)) * 6.0 - 3.0);
                return c.z * lerp(float3(1,1,1), saturate(p - 1.0), c.y);
            }

            float Near(float hue, float4 source)
            {
                float d = abs(frac(hue - source.x + 0.5) - 0.5);
                return 1.0 - smoothstep(source.y, source.y * 1.2, d);
            }

            fixed4 Frag(v2f IN) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(IN.texcoord);
                float3 g = c.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                g = LinearToGammaSpace(g);
                #endif
                float3 hsv = ToHsv(g);
                float w = max(Near(hsv.x, _A), Near(hsv.x, _B)) * smoothstep(0.3, 0.45, hsv.y) * step(0.18, hsv.z);
                float3 team = ToRgb(float3(_To, saturate(hsv.y * 1.08), hsv.z));
                #ifndef UNITY_COLORSPACE_GAMMA
                team = GammaToLinearSpace(team);
                #endif
                c.rgb = lerp(c.rgb, team, w);
                c *= IN.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
