using System;

namespace Shackleton.Core
{
    /// <summary>
    /// Whether the Sun reaches one point, worked out by walking toward it over the terrain. The
    /// shadows on screen are spread over many frames, so the simulation cannot use them and still
    /// replay exactly. See docs/design/power.md.
    /// </summary>
    public sealed class Sky
    {
        readonly SunTable table;
        readonly ShadowGrid[] grids;   // Largest first. Only their heights are used.

        /// <param name="shadows">Must be filled with terrain heights already.</param>
        public Sky(SunTable table, Shadows shadows)
        {
            this.table = table;
            grids = shadows.Grids;
        }

        public string Digest => table.Digest;
        public SunState At(long milliseconds) => table.At(milliseconds);

        /// <summary>Visible share of the Sun's disk, 0 to 1, from a map position and height.</summary>
        public double Visible(SunState sun, double x, double y, double height)
        {
            sun.OnMap(x, y, out double towardX, out double towardY, out double slope);
            // Terrain above the Sun's upper edge hides it all.
            double top = slope + sun.Radius, horizon = -1;
            int g = grids.Length - 1;
            for (double d = grids[g].Spacing; ; d += grids[g].Spacing)
            {
                double px = x + towardX * d, py = y + towardY * d, ground;
                while (!TryHeight(grids[g], px, py, out ground))
                    if (--g < 0)
                        return Share(slope - horizon, sun.Radius);
                // The Moon curves away below the level line by d squared over twice its radius.
                double rise = (ground - height) / d - d / (2 * PolarMap.MoonRadius);
                if (rise >= top)
                    return 0;
                horizon = Math.Max(horizon, rise);
            }
        }

        static double Share(double above, double radius) =>
            ShadowGrid.ShareAbove(Math.Max(-1, Math.Min(1, above / radius)));

        static bool TryHeight(ShadowGrid grid, double x, double y, out double height)
        {
            double u = (x - grid.West) / grid.Spacing, v = (y - grid.South) / grid.Spacing;
            int col = (int)Math.Floor(u), row = (int)Math.Floor(v), side = grid.Side;
            height = 0;
            if (col < 0 || row < 0 || col > side - 2 || row > side - 2)
                return false;
            u -= col;
            v -= row;
            float[] h = grid.Heights;
            int i = row * side + col;
            height = ((double)h[i] * (1 - u) + (double)h[i + 1] * u) * (1 - v)
                   + ((double)h[i + side] * (1 - u) + (double)h[i + side + 1] * u) * v;
            return true;
        }
    }
}
