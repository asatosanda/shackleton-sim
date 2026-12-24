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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Sunlight.cginc"

            float4 _Color;
            float4 _MapShift;   // Turns scene x and z near the rover into a map position.

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 map : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.map = mul(unity_ObjectToWorld, v.vertex).xz + _MapShift.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float light = saturate(dot(normal, _SunDirection)) * SunVisible(i.map) + saturate(dot(normal, _Earth.xyz)) * _Earth.w;
                return Expose(_Color.rgb * light, _Color.rgb, normal.y);
            }
            ENDCG
        }
    }
}
