// Ghost (job 067): translucent cream fill with a fresnel rim, and an optional hatch for refused spots.
// Used for the hover preview, construction ghosts and the ghost track. Properties set by CytoskeletonView:
//   _Color (cream), _Alpha (tuning ghostAlpha), _Hatch (1 on a refused spot).
Shader "Cytocoon/Ghost"
{
    Properties
    {
        _Color ("Cream", Color) = (0.96, 0.9, 0.76, 1)
        _Alpha ("Fill alpha", Range(0, 1)) = 0.4
        _Hatch ("Hatch (refused)", Range(0, 1)) = 0
        _RimPower ("Rim power", Range(0.5, 6)) = 2.5
        _HatchScale ("Hatch lines per screen height", Float) = 60
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Alpha, _Hatch, _RimPower, _HatchScale;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 view : TEXCOORD1; float4 sp : TEXCOORD2; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                o.sp = ComputeScreenPos(o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float rim = pow(1.0 - saturate(dot(normalize(i.n), normalize(i.view))), _RimPower);
                float3 col = lerp(_Color.rgb, float3(1, 0.97, 0.88), rim);
                float a = saturate(_Alpha + rim * 0.5);
                if (_Hatch > 0.5)
                {
                    float2 uv = i.sp.xy / i.sp.w * _ScreenParams.xy / _ScreenParams.y;
                    float stripe = step(0.5, frac((uv.x + uv.y) * _HatchScale * 0.5));
                    a *= lerp(0.35, 1.0, stripe);
                }
                return fixed4(col, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
