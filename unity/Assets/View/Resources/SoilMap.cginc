// Height changes from wheels and digging around the rover. View/SoilView.cs fills the map.
#ifndef SHACKLETON_SOIL_MAP
#define SHACKLETON_SOIL_MAP

Texture2D<float> _SoilMap, _SoilBlocks;   // Heights, and which 16-point blocks have any change.
float4 _SoilMapPlace;   // Map position of the first point relative to the start, points per meter, points across.

// Finds the cell at a map position. False where the ground is unchanged.
bool FindSoil(float2 map, out int2 cell, out float2 f)
{
    float2 at = (map - _SoilMapPlace.xy) * _SoilMapPlace.z;
    cell = (int2)floor(at);
    f = at - cell;
    if (any(at < 1) || any(at > _SoilMapPlace.w - 3))
        return false;
    return _SoilBlocks.Load(int3(cell / 16, 0)) > 0;
}

// Height change in meters.
float SoilHeight(float2 map)
{
    int2 cell;
    float2 f;
    if (!FindSoil(map, cell, f))
        return 0;
    return lerp(lerp(_SoilMap.Load(int3(cell, 0)), _SoilMap.Load(int3(cell + int2(1, 0), 0)), f.x),
                lerp(_SoilMap.Load(int3(cell + int2(0, 1), 0)), _SoilMap.Load(int3(cell + int2(1, 1), 0)), f.x), f.y);
}

// Slope of the height change along map x and y.
float2 SoilSlope(float2 map)
{
    int2 cell;
    float2 f;
    if (!FindSoil(map, cell, f))
        return 0;
    // Two rows and columns more than the cell itself, for smooth slopes.
    float h[4][4];
    for (int r = 0; r < 4; r++)
        for (int c = 0; c < 4; c++)
            h[r][c] = _SoilMap.Load(int3(cell + int2(c - 1, r - 1), 0));
    float2 slope = 0;
    for (int j = 0; j < 2; j++)
        for (int i = 0; i < 2; i++)
        {
            float weight = (i ? f.x : 1 - f.x) * (j ? f.y : 1 - f.y);
            slope += weight * float2(h[j + 1][i + 2] - h[j + 1][i], h[j + 2][i + 1] - h[j][i + 1]);
        }
    return slope * _SoilMapPlace.z / 2;
}

#endif
