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
                return float4(_Color.rgb * (light * 2.5 + _Fill), 1);
            }
            ENDCG
        }
    }
}
