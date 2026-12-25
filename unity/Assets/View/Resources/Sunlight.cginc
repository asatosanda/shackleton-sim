// Which places the Sun reaches, and the camera's exposure. View/Sunlight.cs sets these.
#ifndef SHACKLETON_SUNLIGHT
#define SHACKLETON_SUNLIGHT

float3 _SunDirection;
float4 _Earth;    // Direction, then brightness relative to the Sun.
float4 _Camera;   // Exposure multiplier, then the unphysical helper light.

sampler2D _ShadowFar, _ShadowMid, _ShadowRim, _ShadowNear, _ShadowClose;
float4 _ShadowFarPlace, _ShadowMidPlace, _ShadowRimPlace, _ShadowNearPlace, _ShadowClosePlace;

// 1 inside a shadow map, falling to 0 over the last few percent before its edge.
float Inside(float2 uv, float fade)
{
    float2 edge = min(uv, 1 - uv);
    return saturate(min(edge.x, edge.y) / fade);
}

// Visible share of the Sun at a map position relative to the start.
float SunVisible(float2 map)
{
    float2 far = (map - _ShadowFarPlace.xy) * _ShadowFarPlace.z, mid = (map - _ShadowMidPlace.xy) * _ShadowMidPlace.z;
    float2 rim = (map - _ShadowRimPlace.xy) * _ShadowRimPlace.z, near = (map - _ShadowNearPlace.xy) * _ShadowNearPlace.z;
    float lit = tex2Dlod(_ShadowFar, float4(far, 0, 0)).r;
    lit = lerp(lit, tex2Dlod(_ShadowMid, float4(mid, 0, 0)).r, Inside(mid, 0.02));
    lit = lerp(lit, tex2Dlod(_ShadowRim, float4(rim, 0, 0)).r, Inside(rim, 0.02));
    lit = lerp(lit, tex2Dlod(_ShadowNear, float4(near, 0, 0)).r, Inside(near, 0.08) * step(1e-9, _ShadowNearPlace.z));
    float2 close = (map - _ShadowClosePlace.xy) * _ShadowClosePlace.z;
    return lerp(lit, tex2Dlod(_ShadowClose, float4(close, 0, 0)).r, Inside(close, 0.08) * step(1e-9, _ShadowClosePlace.z));
}

float4 Expose(float3 radiance, float3 color, float up)
{
    return float4(radiance * _Camera.x + color * _Camera.y * (0.6 + 0.4 * up), 1);
}

#endif
