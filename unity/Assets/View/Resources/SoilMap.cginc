// Height changes from wheels and digging around the rover. View/SoilView.cs fills the map.
#ifndef SHACKLETON_SOIL_MAP
#define SHACKLETON_SOIL_MAP

Texture2D<float> _SoilMap;
float4 _SoilMapPlace;   // Map position of the first point relative to the start, points per meter, points across.

// Height change in meters, then its slope along map x and y.
float3 SoilChange(float2 map)
{
    float2 at = (map - _SoilMapPlace.xy) * _SoilMapPlace.z;
    if (any(at < 1) || any(at > _SoilMapPlace.w - 3))
        return 0;
    int2 cell = (int2)floor(at);
    float2 f = at - cell;
    // Two rows and columns more than the cell itself, for smooth slopes.
    float h[4][4];
    for (int r = 0; r < 4; r++)
        for (int c = 0; c < 4; c++)
            h[r][c] = _SoilMap.Load(int3(cell + int2(c - 1, r - 1), 0));
    float2 slope = 0;
    float height = 0;
    for (int j = 0; j < 2; j++)
        for (int i = 0; i < 2; i++)
        {
            float weight = (i ? f.x : 1 - f.x) * (j ? f.y : 1 - f.y);
            height += weight * h[j + 1][i + 1];
            slope += weight * float2(h[j + 1][i + 2] - h[j + 1][i], h[j + 2][i + 1] - h[j][i + 1]);
        }
    return float3(height, slope * _SoilMapPlace.z / 2);
}

#endif
