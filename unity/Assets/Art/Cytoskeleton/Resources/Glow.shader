// Glow (job 067): unlit amber (#FFAA3C) with soft edges, for molecules on the move.
// _Glow is the brightness (tuning glow); the edge falls off with the view angle.
Shader "Cytocoon/Glow"
{
    Properties
    {
        _Color ("Amber", Color) = (1, 0.667, 0.235, 1)
        _Glow ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Glow;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 view : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float f = saturate(dot(normalize(i.n), normalize(i.view)));
                float soft = smoothstep(0.0, 0.6, f);   // soft edges
                return fixed4(_Color.rgb * _Glow, soft * saturate(_Glow));
            }
            ENDCG
        }
    }
    Fallback Off
}
