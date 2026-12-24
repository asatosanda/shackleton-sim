using System;

namespace Shackleton.Core
{
    /// <summary>
    /// A fine shadow grid around the viewer that includes the small craters. It takes the shadows
    /// of the wider terrain from the rim grid.
    /// </summary>
    public sealed class NearShadow
    {
        public const int Side = 512;
        public const double Spacing = 0.5, Width = (Side - 1) * Spacing;
        const double Snap = 8;

        public readonly ShadowGrid Grid;
        readonly double[] heights = new double[Side * Side];
        int row = Side;

        public NearShadow(ShadowGrid rim) => Grid = new ShadowGrid(Side, Spacing, rim);

        public bool Filled => row == Side;

        /// <summary>True when the terrain tiles under a window centered here are loaded.</summary>
        public static bool CanCover(TerrainStore store, double x, double y) =>
            store.StateAround(x, y, Width / 2 + Snap) == GroundState.Ready;

        public void CenterOn(double x, double y)
        {
            Grid.MoveTo(Math.Floor(x / Snap) * Snap - Width / 2, Math.Floor(y / Snap) * Snap - Width / 2);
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
            for (int i = 0; i < heights.Length; i++)
                Grid.Heights[i] = (float)heights[i];
            return true;
        }
    }
}
