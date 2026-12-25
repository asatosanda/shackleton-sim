// The ground: Hapke soil lit by the Sun and faintly by Earth, with terrain and rover shadows.
Shader "Shackleton/Regolith"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 0.98, 0.95, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        // Patches are drawn nearest first, so where distant depths round to the same value the nearer one stays.
        ZTest Less
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "Soil.cginc"
            #include "Sunlight.cginc"
            #include "SoilMap.cginc"

            float4 _Color;
            float4 _Viewer;   // Scene x and z, then height above the ground squared.
            float4 _Blend;    // Distances where blending to the coarser level starts and ends.

            // The rover as boxes, for its shadow on the ground.
            #define ROVER_BOXES 11
            float4x4 _ToRover;
            float4 _RoverCenters[ROVER_BOXES], _RoverHalfSizes[ROVER_BOXES];

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 map : TEXCOORD2;
            };

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 coarse : TEXCOORD0;   // Normal and height offset of the coarser level.
                float2 map : TEXCOORD1;      // Map position relative to the start.
            };

            v2f vert(appdata v)
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float2 across = world.xz - _Viewer.xy;
                float blend = saturate((sqrt(dot(across, across) + _Viewer.z) - _Blend.x) / (_Blend.y - _Blend.x));
                world.y += v.coarse.w * blend + SoilChange(v.map).x;
                v2f o;
                o.position = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.normal = lerp(v.normal, v.coarse.xyz, blend);
                o.world = world;
                o.map = v.map;
                return o;
            }

            float RoverShadow(float3 world)
            {
                float3 from = mul(_ToRover, float4(world, 1)).xyz;
                float3 ray = mul((float3x3)_ToRover, _SunDirection);
                // Skip ground whose path to the Sun passes far from the rover.
                float3 miss = from - ray * dot(from, ray);
                if (dot(miss, miss) > 9 || dot(from, ray) > 3)
                    return 1;
                float3 inverse = 1 / (abs(ray) < 1e-5 ? 1e-5 : ray);
                for (int k = 0; k < ROVER_BOXES; k++)
                {
                    float3 middle = (_RoverCenters[k].xyz - from) * inverse, half3 = abs(inverse) * _RoverHalfSizes[k].xyz;
                    float3 enter = middle - half3, leave = middle + half3;
                    if (max(enter.x, max(enter.y, enter.z)) < min(leave.x, min(leave.y, leave.z)) && min(leave.x, min(leave.y, leave.z)) > 0)
                        return 0;
                }
                return 1;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float2 slope = SoilChange(i.map).yz;
                normal = normalize(normal - float3(slope.x, 0, slope.y) * normal.y);
                float3 viewer = normalize(_WorldSpaceCameraPos - i.world);
                float light = dot(normal, _SunDirection) > 0 ? SunVisible(i.map) : 0;
                if (light > 0)
                    light *= RoverShadow(i.world) * SoilReflectance(normal, _SunDirection, viewer);
                // Earthshine is ten thousand times fainter, so work it out only when the exposure could show it.
                if (_Earth.w * _Camera.x > 0.002)
                    light += SoilReflectance(normal, _Earth.xyz, viewer) * _Earth.w;
                return Expose(_Color.rgb * light, _Color.rgb, normal.y);
            }
            ENDCG
        }
    }
}
