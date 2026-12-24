using System;

namespace Shackleton.Core
{
    // Field names match manifest.json so that Unity's JsonUtility can fill these directly.
    [Serializable]
    public sealed class TerrainManifest
    {
        public double origin_x_m, origin_y_m, moon_radius_m;
        public int tile_cells;
        public TerrainLevel[] levels;
    }

    [Serializable]
    public sealed class TerrainLevel
    {
        public double spacing_m, height_min_m, height_step_m;
        public int first_x, first_y, tiles_x, tiles_y;

        public bool Contains(int x, int y) =>
            x >= first_x && x < first_x + tiles_x && y >= first_y && y < first_y + tiles_y;
    }

    /// <summary>
    /// One square of terrain heights, in meters above the 1737.4 km sphere. The file has a
    /// one-sample border, so rows and columns run from -1 to Cells + 1.
    /// </summary>
    public sealed class TerrainTile
    {
        public readonly int Level, X, Y;
        public readonly double West, South, Spacing;
        public readonly int Cells;
        readonly int samples;
        readonly double min, step;
        readonly ushort[] codes;

        public TerrainTile(TerrainManifest manifest, int level, int x, int y, byte[] data)
        {
            TerrainLevel info = manifest.levels[level];
            if (!info.Contains(x, y))
                throw new ArgumentException($"Level {level} has no tile {x}, {y}.");
            Cells = manifest.tile_cells;
            samples = Cells + 3;
            if (data.Length != samples * samples * 2)
                throw new ArgumentException($"Tile {level}/{x}_{y} has {data.Length} bytes, expected {samples * samples * 2}.");

            (Level, X, Y, Spacing) = (level, x, y, info.spacing_m);
            (min, step) = (info.height_min_m, info.height_step_m);
            West = manifest.origin_x_m + x * Cells * Spacing;
            South = manifest.origin_y_m + y * Cells * Spacing;
            codes = new ushort[samples * samples];
            for (int i = 0; i < codes.Length; i++)
                codes[i] = (ushort)(data[2 * i] | data[2 * i + 1] << 8);
        }

        /// <summary>Height at a grid point. Row 0 is the south edge and column 0 the west edge.</summary>
        public double HeightAt(int row, int column) => min + step * codes[(row + 1) * samples + column + 1];

        /// <summary>Bilinear height at a map position inside this tile.</summary>
        public double Sample(double mapX, double mapY)
        {
            double u = (mapX - West) / Spacing, v = (mapY - South) / Spacing;
            if (!(u >= 0 && v >= 0 && u <= Cells && v <= Cells))
                throw new ArgumentOutOfRangeException(nameof(mapX), $"({mapX}, {mapY}) is outside tile {Level}/{X}_{Y}.");
            int column = Math.Min((int)u, Cells - 1), row = Math.Min((int)v, Cells - 1);
            u -= column;
            v -= row;
            double south = HeightAt(row, column) * (1 - u) + HeightAt(row, column + 1) * u;
            double north = HeightAt(row + 1, column) * (1 - u) + HeightAt(row + 1, column + 1) * u;
            return south * (1 - v) + north * v;
        }
    }
}
