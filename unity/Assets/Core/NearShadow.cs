using System;

namespace Shackleton.Core
{
    /// <summary>
    /// A fine shadow grid that moves with the viewer or the rover. It includes small craters and
    /// changed soil, and takes the shadows of the wider terrain from a larger grid.
    /// </summary>
    public sealed class NearShadow
    {
        public const int Side = 512;
        const double SnapCells = 16;

        public readonly ShadowGrid Grid;
        public readonly double Spacing, Width;
        readonly double[] heights = new double[Side * Side];
        int row = Side;

        public NearShadow(double spacing, ShadowGrid outer)
        {
            Spacing = spacing;
            Width = (Side - 1) * spacing;
            Grid = new ShadowGrid(Side, spacing, outer);
        }

        /// <summary>True when the terrain tiles under a window centered here are loaded.</summary>
        public bool CanCover(TerrainStore store, double x, double y) =>
            store.StateAround(x, y, Width / 2 + SnapCells * Spacing) == GroundState.Ready;

        /// <summary>How far a place is from the center, as a share of the window's width.</summary>
        public double OffCenter(double x, double y) =>
            Math.Max(Math.Abs(x - Grid.West - Width / 2), Math.Abs(y - Grid.South - Width / 2)) / Width;

        public void CenterOn(double x, double y)
        {
            double snap = SnapCells * Spacing;
            Grid.MoveTo(Math.Floor(x / snap) * snap - Width / 2, Math.Floor(y / snap) * snap - Width / 2);
            row = 0;
        }

        /// <summary>Reads some rows of heights. Returns true when all are in.</summary>
        public bool Fill(TerrainStore store, int rows)
        {
            for (int end = Math.Min(Side, row + rows); row < end; row++)
                for (int col = 0; col < Side; col++)
                {
                    double x = Grid.West + col * Spacing, y = Grid.South + row * Spacing;
                    heights[row * Side + col] = store.Get(store.TileAt(0, x, y)).Smooth(x, y);
                }
            if (row < Side)
                return false;
            Craters.AddTo(heights, Side, Grid.West, Grid.South, Spacing);
            return true;
        }

        /// <summary>Prepares the heights for a sweep, with the soil as it is now.</summary>
        public void AddSoil(SoilLayer soil)
        {
            for (int i = 0; i < heights.Length; i++)
                Grid.Heights[i] = (float)heights[i];
            if (soil == null)
                return;
            foreach (var (col, row, moved, rut) in soil.Changes(Grid.West, Grid.South, Grid.West + Width, Grid.South + Width))
            {
                // Grid points between soil points are skipped, so each takes the nearest one.
                double u = (col * SoilLayer.Cell - Grid.West) / Spacing, v = (row * SoilLayer.Cell - Grid.South) / Spacing;
                int c = (int)Math.Floor(u + 0.5), r = (int)Math.Floor(v + 0.5);
                if (c < 0 || r < 0 || c >= Side || r >= Side
                    || Math.Abs(u - c) * Spacing > SoilLayer.Cell / 2 || Math.Abs(v - r) * Spacing > SoilLayer.Cell / 2)
                    continue;
                Grid.Heights[r * Side + c] = (float)(heights[r * Side + c] + (moved - rut) / (double)SoilLayer.PerMeter);
            }
        }
    }
}
