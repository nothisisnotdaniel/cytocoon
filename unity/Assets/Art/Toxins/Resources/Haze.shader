// Haze (job 070): a soft, scrolling noise band in the haze colour with a dark ink-like edge, drawn on a flat ring
// round a cell wall. uv.x runs around the ring, uv.y from the wall (0) to the outer edge (1).
// Properties set by ToxinView: _Color (haze colour), _Alpha (hazeAlpha x thickness), _Clock (fixed-step seconds).
Shader "Cytocoon/Haze"
{
    Properties
    {
        _Color ("Haze", Color) = (0.435, 0.478, 0.369, 1)
        _Alpha ("Alpha", Range(0, 1)) = 0.45
        _Clock ("Clock (game seconds)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Alpha, _Clock;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x * 3.0 + _Clock * 0.15, i.uv.y * 2.5 - _Clock * 0.1);
                float n = vnoise(p) * 0.6 + vnoise(p * 2.1 + 7.3) * 0.4;
                float fade = smoothstep(1.0, 0.25, i.uv.y) * smoothstep(0.0, 0.08, i.uv.y);
                float edge = smoothstep(0.35, 0.8, i.uv.y) * (1.0 - smoothstep(0.8, 1.0, i.uv.y));
                float3 col = lerp(_Color.rgb * (0.75 + 0.5 * n), float3(0.09, 0.08, 0.1), edge * 0.7);
                float a = saturate(_Alpha * fade * (0.45 + 0.9 * n));
                return fixed4(col, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
