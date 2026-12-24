// Placeholder soil: Lambert shading from one sun, plus a little fill so slopes facing away
// stay readable. The published lunar soil model replaces this in milestone 3.
Shader "Shackleton/Regolith"
{
    Properties
    {
        _Color ("Color", Color) = (0.42, 0.41, 0.40, 1)
        _Fill ("Fill light", Range(0, 0.2)) = 0.03
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float _Fill;
            float3 _SunDirection;
            float4 _Viewer;   // Scene x and z, then height above the ground squared.
            float4 _Blend;    // Distances where blending to the coarser level starts and ends.

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
            };

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 coarse : TEXCOORD0;   // Normal and height offset of the coarser level.
            };

            v2f vert(appdata v)
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float2 across = world.xz - _Viewer.xy;
                float blend = saturate((sqrt(dot(across, across) + _Viewer.z) - _Blend.x) / (_Blend.y - _Blend.x));
                world.y += v.coarse.w * blend;
                v2f o;
                o.position = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.normal = lerp(v.normal, v.coarse.xyz, blend);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float light = saturate(dot(normalize(i.normal), _SunDirection));
                return float4(_Color.rgb * (light * 2.5 + _Fill), 1);
            }
            ENDCG
        }
    }
}
