// Hapke's reflectance model for lunar soil. The same model as Core/Hapke.cs, which explains it.
#ifndef SHACKLETON_SOIL
#define SHACKLETON_SOIL

static const float Pi = 3.14159265;

float4 _Soil;          // Single-scattering albedo, phase shape b, phase balance c, surge strength.
float4 _SoilSurface;   // Surge width, tangent of the roughness angle, and Hapke's chi.

float SoilH(float x)
{
    float gamma = sqrt(1 - _Soil.x), r0 = (1 - gamma) / (1 + gamma);
    return 1 / (1 - _Soil.x * x * (r0 + (1 - 2 * r0 * x) / 2 * log((1 + x) / x)));
}

// Brightness relative to a white matte surface facing the light (radiance factor, I/F).
float SoilReflectance(float3 normal, float3 light, float3 viewer)
{
    float mu0 = dot(normal, light), mu = dot(normal, viewer), cosPhase = dot(light, viewer);
    if (mu0 <= 0)
        return 0;
    mu0 = clamp(mu0, 1e-5, 1);
    mu = clamp(mu, 1e-3, 1);   // Interpolated normals can face slightly away from the viewer.

    // Unresolved roughness, Hapke (1984).
    float tanRough = _SoilSurface.y, chi = _SoilSurface.z;
    float2 c = float2(mu0, mu), s = max(sqrt(1 - c * c), 1e-4), slope = c / (s * tanRough);
    float2 e1 = exp(-2 / Pi * slope), e2 = exp(-slope * slope / Pi);
    float2 eta = chi * (c + s * tanRough * e2 / (2 - e1));
    // Angle between the light and viewer as seen along the normal, from their flattened directions.
    float3 flatLight = light - dot(normal, light) * normal, flatViewer = viewer - dot(normal, viewer) * normal;
    float lengths = length(flatLight) * length(flatViewer);
    float cosPsi = lengths < 1e-9 ? 1 : clamp(dot(flatLight, flatViewer) / lengths, -1, 1), sin2Half = (1 - cosPsi) / 2;
    float psi = acos(cosPsi), f = exp(-2 * sqrt(sin2Half / max(1e-6, 1 - sin2Half)));
    float2 effective;
    float ratio;
    if (mu0 >= mu)
    {
        float under = 2 - e1.y - psi / Pi * e1.x;
        effective = chi * (c + s * tanRough * float2(cosPsi * e2.y + sin2Half * e2.x, e2.y - sin2Half * e2.x) / under);
        ratio = mu0 / eta.x;
    }
    else
    {
        float under = 2 - e1.x - psi / Pi * e1.y;
        effective = chi * (c + s * tanRough * float2(e2.x - sin2Half * e2.y, cosPsi * e2.x + sin2Half * e2.y) / under);
        ratio = mu / eta.y;
    }
    float shade = effective.y / eta.y * (mu0 / eta.x) * chi / (1 - f + f * chi * ratio);

    // Grain scattering with the opposition surge.
    float b = _Soil.y, b2 = b * b;
    float grain = (1 + _Soil.z) / 2 * (1 - b2) / pow(1 - 2 * b * cosPhase + b2, 1.5)
                + (1 - _Soil.z) / 2 * (1 - b2) / pow(1 + 2 * b * cosPhase + b2, 1.5);
    // Half the distance between two unit vectors is the sine of half the angle, exact even near zero.
    float sinHalf = length(light - viewer) / 2;
    float tanHalf = sinHalf / sqrt(max(1e-9, 1 - sinHalf * sinHalf));
    float surge = _Soil.w / (1 + tanHalf / _SoilSurface.x);

    return _Soil.x / 4 * effective.x / (effective.x + effective.y)
         * (grain * (1 + surge) + SoilH(effective.x) * SoilH(effective.y) - 1) * shade;
}

#endif
