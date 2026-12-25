using System;

namespace Shackleton.Core
{
    /// <summary>
    /// How much of the Sun is visible at each point of a square height grid. The grid is swept line
    /// by line, starting from the side nearest the Sun and carrying the height of the shadow along.
    /// Work can be spread over many calls. See docs/design/sun-and-shadows.md.
    /// </summary>
    public sealed class ShadowGrid
    {
        public readonly int Side;
        public readonly double Spacing;
        public double West { get; private set; }
        public double South { get; private set; }
        /// <summary>Heights, south row first. Fill these before sweeping.</summary>
        public readonly float[] Heights;
        /// <summary>Visible share of the Sun's disk, 0 to 255, from the last finished sweep.</summary>
        public byte[] Lit { get; private set; }
        public bool Sweeping => line < Side;

        // For rays from the Sun's lower and upper edges, the height below which the ray is blocked,
        // or the ground itself where that is higher. "reach" is the distance to what blocks the low ray.
        readonly float[] low, high, reach;
        readonly ShadowGrid outer;
        byte[] next;
        int line;

        // Walking away from the Sun: "along" is the main axis and "across" the other.
        int along0, alongStep, acrossStep, sign;
        double drift, stride, slope0, slopeAlong, slopeAcross, radius;
        static readonly byte[] DiskShare = MakeDiskShare();

        /// <param name="outer">A larger, coarser grid that supplies shadows entering this one.</param>
        public ShadowGrid(int side, double spacing, ShadowGrid outer)
        {
            Side = line = side;
            Spacing = spacing;
            this.outer = outer;
            Heights = new float[side * side];
            low = new float[side * side];
            high = new float[side * side];
            reach = new float[side * side];
            Lit = new byte[side * side];
            next = new byte[side * side];
        }

        public void MoveTo(double west, double south)
        {
            West = west;
            South = south;
        }

        public void Begin(SunState sun)
        {
            // Close to the pole, the map direction toward the Sun is the same everywhere.
            double towardX = sun.Sun.Y, towardY = sun.Sun.X;
            double level = Math.Sqrt(towardX * towardX + towardY * towardY);
            towardX /= level;
            towardY /= level;
            bool alongX = Math.Abs(towardX) >= Math.Abs(towardY);
            double main = alongX ? towardX : towardY, side = alongX ? towardY : towardX;
            sign = main > 0 ? -1 : 1;
            along0 = main > 0 ? Side - 1 : 0;
            alongStep = alongX ? 1 : Side;
            acrossStep = alongX ? Side : 1;
            drift = side / Math.Abs(main);
            stride = Spacing * Math.Sqrt(1 + drift * drift);

            // Tangent of the Sun's elevation. Up tips toward the Sun by distance / Moon radius.
            double scale = 1 / PolarMap.MoonRadius;
            slope0 = -sun.Sun.Z / level + (West * towardX + South * towardY) * scale;
            slopeAlong = main * Spacing * scale;
            slopeAcross = side * Spacing * scale;
            radius = sun.Radius;
            line = 0;
        }

        /// <summary>Sweeps some lines. Returns true when the whole grid is done.</summary>
        public bool Advance(int lines)
        {
            for (int end = Math.Min(Side, line + lines); line < end; line++)
                SweepLine(along0 + sign * line);
            if (line < Side)
                return false;
            (Lit, next) = (next, Lit);
            return true;
        }

        void SweepLine(int along)
        {
            int whole = (int)Math.Floor(drift);
            float part = (float)(drift - whole);
            float drop = (float)stride;
            int here = along * alongStep, before = (along - sign) * alongStep;
            float slope = (float)(slope0 + slopeAlong * along), slopeStep = (float)slopeAcross;
            float sunRadius = (float)radius;
            bool first = line == 0;
            for (int across = 0; across < Side; across++, here += acrossStep, slope += slopeStep)
            {
                float lowRay, highRay, distance;
                int from = across + whole;
                if (!first && from >= 0 && from + 1 < Side)
                {
                    int i = before + from * acrossStep;
                    lowRay = low[i] + (low[i + acrossStep] - low[i]) * part;
                    highRay = high[i] + (high[i + acrossStep] - high[i]) * part;
                    distance = reach[i] + (reach[i + acrossStep] - reach[i]) * part;
                }
                else
                    Enter(along - sign, across + drift, out lowRay, out highRay, out distance);
                lowRay -= drop * (slope - sunRadius);
                highRay -= drop * (slope + sunRadius);
                distance += drop;

                float ground = Heights[here];
                // The Sun's disk is 2 * radius * distance tall where it meets the blocking ridge.
                float hidden = (lowRay - ground) / (2 * sunRadius * distance);
                next[here] = hidden <= 0 ? (byte)255
                    : hidden >= 1 || ground <= highRay ? (byte)0
                    : DiskShare[(int)((1 - hidden) * 255)];
                low[here] = Math.Max(ground, lowRay);
                high[here] = Math.Max(ground, highRay);
                reach[here] = ground >= lowRay ? 0 : distance;
            }
        }

        /// <summary>Ray heights where the path comes in from outside this grid.</summary>
        void Enter(int along, double across, out float lowRay, out float highRay, out float distance)
        {
            lowRay = highRay = -1e6f;
            distance = 0;
            if (outer == null)
                return;
            double a = along * Spacing, b = across * Spacing;
            double x = West + (alongStep == 1 ? a : b), y = South + (alongStep == 1 ? b : a);
            double u = (x - outer.West) / outer.Spacing, v = (y - outer.South) / outer.Spacing;
            int col = (int)Math.Floor(u), row = (int)Math.Floor(v);
            if (col < 0 || row < 0 || col > outer.Side - 2 || row > outer.Side - 2)
                return;
            float s = (float)(u - col), t = (float)(v - row);
            int i = row * outer.Side + col;
            lowRay = Mix(outer.low, i, outer.Side, s, t);
            highRay = Mix(outer.high, i, outer.Side, s, t);
            distance = Mix(outer.reach, i, outer.Side, s, t);
        }

        static float Mix(float[] v, int i, int side, float s, float t) =>
            (v[i] * (1 - s) + v[i + 1] * s) * (1 - t) + (v[i + side] * (1 - s) + v[i + side + 1] * s) * t;

        /// <summary>Visible share at a map position, 0 to 1.</summary>
        public double Sample(double x, double y)
        {
            double u = (x - West) / Spacing, v = (y - South) / Spacing;
            int col = (int)Math.Max(0, Math.Min(Side - 2, u)), row = (int)Math.Max(0, Math.Min(Side - 2, v));
            double s = Math.Max(0, Math.Min(1, u - col)), t = Math.Max(0, Math.Min(1, v - row));
            int i = row * Side + col;
            return ((Lit[i] * (1 - s) + Lit[i + 1] * s) * (1 - t)
                    + (Lit[i + Side] * (1 - s) + Lit[i + Side + 1] * s) * t) / 255;
        }

        /// <summary>Area of a disk above a straight horizon, by how far the horizon has dropped across it.</summary>
        static byte[] MakeDiskShare()
        {
            var table = new byte[256];
            for (int i = 0; i < 256; i++)
                table[i] = (byte)Math.Round(255 * ShareAbove(i / 127.5 - 1));
            return table;
        }

        /// <summary>Share of a disk above a horizon that lies h radii below its center.</summary>
        public static double ShareAbove(double h) => 0.5 + (h * Math.Sqrt(1 - h * h) + ExactMath.Asin(h)) / Math.PI;
    }
}
