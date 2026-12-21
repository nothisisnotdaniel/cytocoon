// Painted mitochondrion (job 049): the owner's painting, projected from the fixed game camera onto the proxy mesh.
// The property names are the contract in unity/Assets/Cytocoon/Look/MitoShader.cs (a unit test checks them).
// Per renderer (MitoProjector, a MaterialPropertyBlock):
//   _PaintU, _PaintV  painting uv = (dot(objectPos, _PaintU.xyz) + _PaintU.w, dot(objectPos, _PaintV.xyz) + _PaintV.w)
//   _Glow             glow brightness (MitoLook.Glow)
//   _PaintFromUv      1: the painting point is the mesh's first uv channel (x, y, z) instead of the vertex position,
//                     so a mesh whose vertices move (a cell's wall during a birth, job 068) keeps its paint
// Vertex colour: r glow fold, g pipe, b chimney mouth (drawn in ink).
// Body material (submesh 0, _GlowPass 0): ink outline, then the painting with up to 2 cel tones; background clipped.
// Glow material (submesh 1, _GlowPass 1, One One, no depth writes, queue 3000): _GlowColor * _Glow, additive, where
// the painting is not background.
Shader "Cytocoon/MitoPainted"
{
    Properties
    {
        _MainTex ("Painting (bled)", 2D) = "black" {}
        _PaintU ("Painting u plane (object space)", Vector) = (0, 0, 0, 0)
        _PaintV ("Painting v plane (object space)", Vector) = (0, 0, 0, 0)
        _Glow ("Glow brightness", Float) = 0.55
        _KeyColor ("Background key", Color) = (0.1647, 0.1020, 0.1137, 1)
        _KeyTolerance ("Background key tolerance (per channel)", Range(0, 0.3)) = 0.08
        _Shade ("Cel tone amount", Range(0, 1)) = 0.3
        _LightDir ("Light direction (world, towards the light)", Vector) = (-0.5, 0.8, -0.35, 0)
        _OutlinePx ("Ink outline (screen px)", Float) = 1.5
        _InkColor ("Ink", Color) = (0.0706, 0.0275, 0.0431, 1)
        _GlowColor ("Glow", Color) = (1, 0.667, 0.235, 1)
        _GlowPass ("Glow pass (0 body, 1 glow fold)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
        _ZWrite ("Depth writes", Float) = 1
        _PaintFromUv ("Paint point from uv0 (0 position, 1 uv)", Float) = 0
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _PaintU, _PaintV, _KeyColor, _LightDir, _InkColor, _GlowColor;
    float _Glow, _KeyTolerance, _Shade, _OutlinePx, _GlowPass, _PaintFromUv;

    // The point the painting is projected from: the vertex, or where it was before it moved (uv0).
    float3 PaintPoint(float3 vertex, float3 rest)
    {
        return lerp(vertex, rest, _PaintFromUv);
    }

    float2 PaintUv(float3 objectPos)
    {
        return float2(dot(objectPos, _PaintU.xyz) + _PaintU.w, dot(objectPos, _PaintV.xyz) + _PaintV.w);
    }

    // 1 when the sample differs from the background key in some channel by more than the tolerance.
    float Painted(float3 c)
    {
        float3 d = abs(c - _KeyColor.rgb);
        return step(_KeyTolerance + 0.5 / 255.0, max(d.r, max(d.g, d.b)));
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }

        Pass
        {
            Name "Ink"
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float3 rest : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 opos : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                float4 p = UnityObjectToClipPos(v.vertex);
                float3 n = mul((float3x3)UNITY_MATRIX_VP, UnityObjectToWorldNormal(v.normal));
                float2 d = normalize(n.xy + 1e-5);
                p.xy += d * _OutlinePx * 2.0 / _ScreenParams.xy * p.w;
                o.pos = p;
                o.opos = PaintPoint(v.vertex.xyz, v.rest);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(0.5 - _GlowPass);       // the glow fold has no outline
                clip(_OutlinePx - 0.001);
                // where the painting is background, the back faces must not show as ink either
                clip(Painted(tex2D(_MainTex, PaintUv(i.opos)).rgb) - 0.5);
                return fixed4(_InkColor.rgb, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "Paint"
            Tags { "LightMode" = "ForwardBase" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float3 rest : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 opos : TEXCOORD1; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.opos = PaintPoint(v.vertex.xyz, v.rest);
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                if (i.color.b > 0.5 && _GlowPass < 0.5) return fixed4(_InkColor.rgb, 1);   // the dark chimney mouths
                float3 paint = tex2D(_MainTex, PaintUv(i.opos)).rgb;
                clip(Painted(paint) - 0.5);   // background left after the bleed (body and glow): show the scene behind
                if (_GlowPass > 0.5) return fixed4(_GlowColor.rgb * _Glow, 1);   // additive amber at the glow's brightness
                float ndl = dot(normalize(i.n), normalize(_LightDir.xyz));
                float tone = ndl > 0.0 ? 1.0 : 0.72;   // two cel tones from the painting's light
                float3 maroon = float3(0.29, 0.165, 0.18);
                float3 col = paint * lerp(1.0, tone, _Shade);
                col = lerp(col, col * 0.6 + maroon * 0.4, (1.0 - tone) * _Shade);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
