// Draws soil brightness for every incidence (across) and emission (up) angle. See View/SoilCheck.cs.
Shader "Shackleton/SoilCheck"
{
    SubShader
    {
        ZTest Always
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Soil.cginc"

            float _Azimuth;

            float4 frag(v2f_img v) : SV_Target
            {
                float2 angle = v.uv * Pi / 2;
                float3 light = float3(sin(angle.x), cos(angle.x), 0);
                float3 viewer = float3(sin(angle.y) * cos(_Azimuth), cos(angle.y), sin(angle.y) * sin(_Azimuth));
                return SoilReflectance(float3(0, 1, 0), light, viewer);
            }
            ENDCG
        }
    }
}
