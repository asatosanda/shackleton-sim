using System;
using System.Collections.Generic;

namespace Shackleton.Core
{
    public readonly struct TileId : IEquatable<TileId>
    {
        public readonly int Level, X, Y;

        public TileId(int level, int x, int y) { Level = level; X = x; Y = y; }

        public bool Equals(TileId other) => Level == other.Level && X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is TileId other && Equals(other);
        public override int GetHashCode() => (Level, X, Y).GetHashCode();
        public override string ToString() => $"{Level}/{X}_{Y}";
    }

    public static class TerrainSelector
    {
        /// <summary>
        /// Chooses tiles that cover the whole area once, finer near the given map position.
        /// A tile is replaced by its four children when the position is closer to it than
        /// <paramref name="detail"/> times its own width.
        /// </summary>
        public static List<TileId> Select(TerrainManifest manifest, double mapX, double mapY, double detail)
        {
            var chosen = new List<TileId>();
            int top = manifest.levels.Length - 1;
            TerrainLevel level = manifest.levels[top];
            for (int y = level.first_y; y < level.first_y + level.tiles_y; y++)
                for (int x = level.first_x; x < level.first_x + level.tiles_x; x++)
                    Visit(new TileId(top, x, y));
            return chosen;

            void Visit(TileId tile)
            {
                double width = manifest.tile_cells * manifest.levels[tile.Level].spacing_m;
                double dx = Outside(mapX, manifest.origin_x_m + tile.X * width, width);
                double dy = Outside(mapY, manifest.origin_y_m + tile.Y * width, width);
                if (tile.Level == 0 || Math.Sqrt(dx * dx + dy * dy) >= detail * width || !HasChildren(tile))
                {
                    chosen.Add(tile);
                    return;
                }
                for (int i = 0; i < 4; i++)
                    Visit(new TileId(tile.Level - 1, tile.X * 2 + i % 2, tile.Y * 2 + i / 2));
            }

            bool HasChildren(TileId tile)
            {
                TerrainLevel finer = manifest.levels[tile.Level - 1];
                return finer.Contains(tile.X * 2, tile.Y * 2) && finer.Contains(tile.X * 2 + 1, tile.Y * 2 + 1);
            }
        }

        static double Outside(double value, double low, double width) =>
            Math.Max(0, Math.Max(low - value, value - low - width));
    }
}
