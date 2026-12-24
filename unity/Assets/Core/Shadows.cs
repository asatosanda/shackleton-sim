using System;

namespace Shackleton.Core
{
    /// <summary>
    /// Three nested shadow grids around the start site. Each takes the shadows that enter it from
    /// the next larger one, so mountains 160 km away still shade the rim.
    /// </summary>
    public sealed class Shadows
    {
        // Level of the NASA tiles, and the block of tiles each grid covers.
        static readonly int[] Levels = { 5, 3, 1 }, FirstTile = { -4, -2, 0 }, Tiles = { 8, 4, 6 };

        /// <summary>Largest first.</summary>
        public readonly ShadowGrid[] Grids = new ShadowGrid[3];
        int current = 3;

        public Shadows(TerrainManifest manifest)
        {
            for (int g = 0; g < 3; g++)
            {
                double spacing = manifest.levels[Levels[g]].spacing_m, tile = manifest.tile_cells * spacing;
                Grids[g] = new ShadowGrid(Tiles[g] * manifest.tile_cells + 1, spacing, g == 0 ? null : Grids[g - 1]);
                Grids[g].MoveTo(manifest.origin_x_m + FirstTile[g] * tile, manifest.origin_y_m + FirstTile[g] * tile);
            }
        }

        public int TileCount(int grid) => Tiles[grid] * Tiles[grid];

        public TileId Tile(int grid, int index) =>
            new TileId(Levels[grid], FirstTile[grid] + index % Tiles[grid], FirstTile[grid] + index / Tiles[grid]);

        public void Fill(int grid, int index, TerrainTile tile)
        {
            ShadowGrid g = Grids[grid];
            int row0 = index / Tiles[grid] * tile.Cells, col0 = index % Tiles[grid] * tile.Cells;
            for (int row = 0; row <= tile.Cells; row++)
                for (int col = 0; col <= tile.Cells; col++)
                    g.Heights[(row0 + row) * g.Side + col0 + col] = (float)tile.HeightAt(row, col);
        }

        /// <summary>Fills every grid, for tools that can load tiles at once.</summary>
        public void FillAll(TerrainStore store)
        {
            for (int g = 0; g < 3; g++)
                for (int i = 0; i < TileCount(g); i++)
                    Fill(g, i, store.Get(Tile(g, i)));
        }

        public bool Working => current < 3;

        public void Begin(SunState sun)
        {
            foreach (ShadowGrid grid in Grids)
                grid.Begin(sun);
            current = 0;
        }

        /// <summary>Does part of the work. Returns the grid just finished, or -1.</summary>
        public int Advance(int lines)
        {
            if (!Working || !Grids[current].Advance(lines))
                return -1;
            return current++;
        }

        public void Finish()
        {
            while (Working)
                Advance(int.MaxValue / 2);
        }
    }
}
