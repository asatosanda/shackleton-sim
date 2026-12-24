using System;
using System.Collections.Generic;

namespace Shackleton.Core
{
    /// <summary>
    /// One drawn square of ground: 64 x 64 cells at any level. Levels 0 to 3 have the spacing of the
    /// NASA tiles, higher levels skip samples, and negative levels add small craters.
    /// </summary>
    public sealed class Patch
    {
        public const int Cells = 64, Side = Cells + 1;
        public const int FinestLevel = -4, CoarsestLevel = 5;

        public readonly TileId Id;
        /// <summary>Center in the local frame. Positions are relative to it.</summary>
        public readonly Vec3 Center;
        // x, y, z for each vertex, south row first, in the local frame (z is up).
        public readonly float[] Positions = new float[Side * Side * 3];
        public readonly float[] Normals = new float[Side * Side * 3];
        // What the next coarser level shows at the same place, for blending between levels.
        public readonly float[] CoarseOffsets = new float[Side * Side];
        public readonly float[] CoarseNormals = new float[Side * Side * 3];

        /// <summary>The NASA tile that holds a patch's heights.</summary>
        public static TileId Source(TileId patch)
        {
            int level = Math.Max(0, Math.Min(3, patch.Level));
            // A NASA tile is 256 cells wide, so it holds 4 patches a side at its own level.
            int shift = level + 2 - patch.Level;
            return new TileId(level, patch.X >> shift, patch.Y >> shift);
        }

        public static double Spacing(TerrainManifest manifest, int level) =>
            level >= 0 ? manifest.levels[0].spacing_m * (1 << level) : manifest.levels[0].spacing_m / (1 << -level);

        /// <summary>Builds a patch, or returns null if a tile it needs is not loaded.</summary>
        public static Patch Build(TerrainStore store, LocalFrame frame, TileId id)
        {
            TerrainTile own = store.Get(Source(id)), coarse = null;
            var parent = new TileId(id.Level + 1, id.X >> 1, id.Y >> 1);
            bool hasParent = id.Level < CoarsestLevel;
            if (hasParent)
                coarse = store.Get(Source(parent));
            return own == null || (hasParent && coarse == null) ? null : new Patch(store.Manifest, frame, id, own, coarse);
        }

        Patch(TerrainManifest manifest, LocalFrame frame, TileId id, TerrainTile own, TerrainTile coarse)
        {
            Id = id;
            double spacing = Spacing(manifest, id.Level);
            double west = manifest.origin_x_m + id.X * (double)Cells * spacing;
            double south = manifest.origin_y_m + id.Y * (double)Cells * spacing;
            var fine = new Surface(own, id.Level, west, south, spacing, Side);
            var under = coarse == null ? null : new Surface(coarse, id.Level + 1, west, south, spacing * 2, Cells / 2 + 1);

            double midX = west + Cells / 2 * spacing, midY = south + Cells / 2 * spacing;
            Center = frame.ToLocal(midX, midY, 0);
            // Directions of map x, map y and up at the center. Away from it, up tips with the Moon's curve.
            Vec3 east = Unit(frame.ToLocal(midX + 1, midY, 0) - Center);
            Vec3 north = Unit(frame.ToLocal(midX, midY + 1, 0) - Center);
            Vec3 up = Unit(frame.ToLocal(midX, midY, 1) - Center);

            for (int row = 0, i = 0; row < Side; row++)
                for (int col = 0; col < Side; col++, i++)
                {
                    double height = fine.Height(row, col);
                    Put(Positions, i, frame.ToLocal(west + col * spacing, south + row * spacing, height) - Center);
                    double tipX = (col - Cells / 2) * spacing / PolarMap.MoonRadius, tipY = (row - Cells / 2) * spacing / PolarMap.MoonRadius;
                    Vec3 normal = Normal(fine.SlopeX(row, col) - tipX, fine.SlopeY(row, col) - tipY);
                    Put(Normals, i, normal);
                    if (under == null)
                    {
                        Put(CoarseNormals, i, normal);
                        continue;
                    }
                    // Between coarse vertices, follow the coarse triangles' edges and diagonal.
                    int r = row / 2, c = col / 2, r2 = r + row % 2, c2 = c + col % 2;
                    CoarseOffsets[i] = (float)((under.Height(r, c) + under.Height(r2, c2)) / 2 - height);
                    Put(CoarseNormals, i, Normal((under.SlopeX(r, c) + under.SlopeX(r2, c2)) / 2 - tipX,
                                                 (under.SlopeY(r, c) + under.SlopeY(r2, c2)) / 2 - tipY));
                }

            Vec3 Normal(double slopeX, double slopeY) => Unit(up - east * slopeX - north * slopeY);
        }

        static Vec3 Unit(Vec3 v) => v * (1 / v.Length);

        static void Put(float[] target, int index, Vec3 v)
        {
            target[index * 3] = (float)v.X;
            target[index * 3 + 1] = (float)v.Y;
            target[index * 3 + 2] = (float)v.Z;
        }

        /// <summary>Heights and slopes on a square grid that starts at a patch corner.</summary>
        sealed class Surface
        {
            readonly TerrainTile tile;
            readonly int row0, col0, stride, width;
            readonly double[] grid;   // Only for levels finer than the data, with a one-sample border.
            readonly double spacing;

            public Surface(TerrainTile tile, int level, double west, double south, double spacing, int side)
            {
                this.tile = tile;
                this.spacing = spacing;
                if (level >= 0)
                {
                    stride = (int)Math.Round(spacing / tile.Spacing);
                    col0 = (int)Math.Round((west - tile.West) / tile.Spacing);
                    row0 = (int)Math.Round((south - tile.South) / tile.Spacing);
                    return;
                }
                width = side + 2;
                grid = new double[width * width];
                west -= spacing;
                south -= spacing;
                for (int row = 0, i = 0; row < width; row++)
                    for (int col = 0; col < width; col++, i++)
                        grid[i] = tile.Smooth(west + col * spacing, south + row * spacing);
                AddCraters(west, south);
            }

            void AddCraters(double west, double south)
            {
                var craters = new List<Crater>();
                double size = (width - 1) * spacing;
                Craters.Find(west, south, west + size, south + size, craters);
                foreach (Crater c in craters)
                {
                    double weight = Craters.Visibility(c.Radius, spacing), reach = 2 * c.Radius;
                    if (weight == 0)
                        continue;
                    int firstRow = Clamp((c.Y - reach - south) / spacing), lastRow = Clamp((c.Y + reach - south) / spacing + 1);
                    int firstCol = Clamp((c.X - reach - west) / spacing), lastCol = Clamp((c.X + reach - west) / spacing + 1);
                    for (int row = firstRow; row <= lastRow; row++)
                        for (int col = firstCol; col <= lastCol; col++)
                        {
                            double dx = west + col * spacing - c.X, dy = south + row * spacing - c.Y;
                            grid[row * width + col] += weight * c.Height(dx * dx + dy * dy);
                        }
                }
            }

            int Clamp(double index) => (int)Math.Max(0, Math.Min(width - 1, index));

            double At(int row, int col) => grid[(row + 1) * width + col + 1];

            public double Height(int row, int col) =>
                grid != null ? At(row, col) : tile.HeightAt(row0 + row * stride, col0 + col * stride);

            public double SlopeX(int row, int col)
            {
                if (grid != null)
                    return (At(row, col + 1) - At(row, col - 1)) / (2 * spacing);
                int r = row0 + row * stride, c = col0 + col * stride;
                return (tile.HeightAt(r, c + 1) - tile.HeightAt(r, c - 1)) / (2 * tile.Spacing);
            }

            public double SlopeY(int row, int col)
            {
                if (grid != null)
                    return (At(row + 1, col) - At(row - 1, col)) / (2 * spacing);
                int r = row0 + row * stride, c = col0 + col * stride;
                return (tile.HeightAt(r + 1, c) - tile.HeightAt(r - 1, c)) / (2 * tile.Spacing);
            }
        }
    }
}
