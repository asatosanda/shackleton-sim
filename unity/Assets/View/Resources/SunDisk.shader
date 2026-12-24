// The Sun: a plain white disk behind all terrain.
Shader "Shackleton/SunDisk"
{
    SubShader
    {
        Tags { "Queue" = "Background" }
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 across : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.position = UnityObjectToClipPos(vertex);
                o.across = vertex.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                clip(1 - dot(i.across, i.across));
                return 1;
            }
            ENDCG
        }
    }
}
