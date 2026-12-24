// Simple shading for the stand-in rover, lit by the same sun as the ground. Two-sided.
Shader "Shackleton/StandIn"
{
    Properties { _Color ("Color", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float3 _SunDirection;

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float light = saturate(dot(normalize(i.normal), _SunDirection));
                return float4(_Color.rgb * (light * 1.4 + 0.12), 1);
            }
            ENDCG
        }
    }
}
