// Painted mitochondrion (job 049). The painting is projected from the fixed game camera onto the proxy mesh.
// Per-renderer properties (set by MitoProjector, a MaterialPropertyBlock):
//   _CamRight, _CamUp  world axes of the camera (xyz)
//   _Fit               (scaleU, scaleV, offsetU, offsetV): painting uv = (dot(worldPos, right), dot(worldPos, up)) * scale + offset
// Material properties: _MainTex (bled painting), _Mode (0 hull and pipes, 1 glow fold), _Shade, _OutlinePx,
//   _KeyTol (clip distance to the background colour), _Glow (0..1 brightness, set per instance from the helper),
//   _CytoLight (world light direction).
// Pass Ink: inverted hull outline. Pass Toon: painting with up to 2 cel tones. Pass Glow: additive amber, mode 1 only.
Shader "Cytocoon/MitoPainted"
{
    Properties
    {
        _MainTex ("Painting (bled)", 2D) = "white" {}
        _Mode ("0 hull, 1 glow fold", Float) = 0
        _Shade ("Toon shading amount", Range(0, 1)) = 0.3
        _OutlinePx ("Outline width in pixels", Float) = 1.5
        _KeyTol ("Background clip distance", Float) = 0.12
        _Glow ("Glow brightness", Float) = 0.55
        _CytoLight ("Light direction", Vector) = (-0.5, 0.8, -0.35, 0)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _CamRight, _CamUp, _Fit, _CytoLight;
    float _Mode, _Shade, _OutlinePx, _KeyTol, _Glow;
    static const float3 BG = float3(0.1647, 0.1020, 0.1137);   // #2A1A1D
    static const float3 INK = float3(0.0706, 0.0275, 0.0431);   // #12070B
    static const float3 MAROON = float3(0.29, 0.165, 0.18);
    static const float3 AMBER = float3(1.0, 0.667, 0.235);      // #FFAA3C

    float2 PaintUv(float3 wpos)
    {
        return float2(dot(wpos, _CamRight.xyz), dot(wpos, _CamUp.xyz)) * _Fit.xy + _Fit.zw;
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Ink"
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                float4 p = UnityObjectToClipPos(v.vertex);
                float3 n = mul((float3x3)UNITY_MATRIX_VP, mul((float3x3)unity_ObjectToWorld, v.normal));
                float2 d = normalize(n.xy + 1e-5);
                p.xy += d * _OutlinePx * 2.0 / _ScreenParams.xy * p.w;
                o.pos = p;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(0.5 - _Mode);   // the glow fold has no outline
                clip(_OutlinePx - 0.001);
                // where the painting is background, the back faces must not show as ink either
                clip(distance(tex2D(_MainTex, PaintUv(i.wpos)).rgb, BG) - _KeyTol);
                return fixed4(INK, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wpos : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 paint = tex2D(_MainTex, PaintUv(i.wpos)).rgb;
                clip(distance(paint, BG) - _KeyTol);   // background after the bleed: show the scene behind
                float ndl = dot(normalize(i.n), normalize(_CytoLight.xyz));
                float tone = ndl > 0.0 ? 1.0 : 0.72;   // two cel tones
                float3 col = paint * lerp(1.0, tone, _Shade);
                col = lerp(col, col * 0.6 + MAROON * 0.4, (1.0 - tone) * _Shade);
                return fixed4(col, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "ForwardBase" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(_Mode - 0.5);   // only the glow fold material draws here
                float3 paint = tex2D(_MainTex, PaintUv(i.wpos)).rgb;
                // add amber where the painted tear is bright, so the glow follows the painting
                float lum = dot(paint, float3(0.3, 0.59, 0.11));
                float m = smoothstep(0.35, 0.8, lum);
                return fixed4(AMBER * _Glow * m * 0.6, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
