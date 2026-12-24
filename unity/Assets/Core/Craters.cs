using System;
using System.Collections.Generic;

namespace Shackleton.Core
{
    public readonly struct Crater
    {
        public readonly double X, Y, Radius, Depth, Rim;

        public Crater(double x, double y, double radius, double depthToDiameter)
        {
            X = x;
            Y = y;
            Radius = radius;
            Depth = 2 * radius * depthToDiameter;
            Rim = Craters.FreshRim * radius * depthToDiameter / Craters.FreshDepthToDiameter;
        }

        /// <summary>Height change at a squared distance from the center.</summary>
        public double Height(double distanceSquared)
        {
            double q = distanceSquared / (Radius * Radius);
            if (q >= 4)
                return 0;
            if (q <= 1)
                return Rim - Depth * (1 - q);
            // Ejecta thins with the cube of distance, shifted to reach zero at two radii.
            return Rim * (1 / (q * Math.Sqrt(q)) - 0.125) / 0.875;
        }
    }

    /// <summary>
    /// Synthesized craters 2 to 16 m wide, too small for the NASA data. The same place always has
    /// the same craters. Uses only arithmetic and square roots, which every platform rounds alike.
    /// See docs/design/small-craters.md.
    /// </summary>
    public static class Craters
    {
        // Craters per square meter with radius above r: Density / r^2 (Minton et al. 2019, fit 1).
        public const double Density = 0.0084;
        public const double SmallestRadius = 1, LargestRadius = 8;
        public const double FreshDepthToDiameter = 0.14, FreshRim = 0.04;
        const int Bands = 3;          // Radii 1 to 2 m, 2 to 4 m and 4 to 8 m.
        const double CellRadii = 8;   // Cell width, in units of the band's smallest radius.
        // Mean craters per cell: Density (1 - 1/4) CellRadii^2, the same in every band.
        public const double MeanPerCell = Density * 0.75 * CellRadii * CellRadii;
        const double ChanceOfNone = 0.66817845;   // exp(-MeanPerCell)

        /// <summary>
        /// Total height change at a point. A grid of the given spacing cannot show craters
        /// narrower than a few samples, so those are faded out. Zero spacing keeps them all.
        /// </summary>
        public static double Height(double x, double y, double spacing)
        {
            double sum = 0;
            double low = SmallestRadius;
            for (int band = 0; band < Bands; band++, low *= 2)
            {
                double cell = low * CellRadii, reach = 4 * low;
                long x1 = Floor((x + reach) / cell), y1 = Floor((y + reach) / cell);
                for (long cy = Floor((y - reach) / cell); cy <= y1; cy++)
                    for (long cx = Floor((x - reach) / cell); cx <= x1; cx++)
                    {
                        var random = new CellRandom(band, cx, cy);
                        for (int n = random.Poisson(MeanPerCell, ChanceOfNone); n > 0; n--)
                        {
                            Crater c = Make(ref random, cx, cy, cell, low);
                            double dx = x - c.X, dy = y - c.Y;
                            sum += Visibility(c.Radius, spacing) * c.Height(dx * dx + dy * dy);
                        }
                    }
            }
            return sum;
        }

        /// <summary>Adds every crater to a square grid of heights, south row first.</summary>
        public static void AddTo(double[] grid, int width, double west, double south, double spacing)
        {
            var craters = new List<Crater>();
            double size = (width - 1) * spacing;
            Find(west, south, west + size, south + size, craters);
            foreach (Crater c in craters)
            {
                double weight = Visibility(c.Radius, spacing), reach = 2 * c.Radius;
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

            int Clamp(double index) => (int)Math.Max(0, Math.Min(width - 1, index));
        }

        /// <summary>Lists every crater that can affect a rectangle.</summary>
        public static void Find(double west, double south, double east, double north, List<Crater> found)
        {
            double low = SmallestRadius;
            for (int band = 0; band < Bands; band++, low *= 2)
            {
                double cell = low * CellRadii, reach = 4 * low;
                long x1 = Floor((east + reach) / cell), y1 = Floor((north + reach) / cell);
                for (long cy = Floor((south - reach) / cell); cy <= y1; cy++)
                    for (long cx = Floor((west - reach) / cell); cx <= x1; cx++)
                    {
                        var random = new CellRandom(band, cx, cy);
                        for (int n = random.Poisson(MeanPerCell, ChanceOfNone); n > 0; n--)
                            found.Add(Make(ref random, cx, cy, cell, low));
                    }
            }
        }

        public static double Visibility(double radius, double spacing) =>
            spacing == 0 ? 1 : Math.Max(0, Math.Min(1, radius / spacing - 2));

        static Crater Make(ref CellRandom random, long cx, long cy, double cell, double low)
        {
            double x = (cx + random.Next()) * cell, y = (cy + random.Next()) * cell;
            // Radius from the r^-2 law between low and 2 low.
            double radius = low / Math.Sqrt(1 - 0.75 * random.Next());
            // Age from fresh to nearly erased: d/D = (0.07 / (age + 0.15))^2 (Minton et al. 2019,
            // equation 8), from d/D = 0.14 down to 0.05.
            double age = 0.0371 + random.Next() * (0.1630 - 0.0371);
            double ratio = 0.07 / (age + 0.15);
            return new Crater(x, y, radius, ratio * ratio);
        }

        static long Floor(double value) => (long)Math.Floor(value);
    }

    /// <summary>Repeatable random numbers for one map cell (SplitMix64).</summary>
    struct CellRandom
    {
        ulong state;

        public CellRandom(int band, long x, long y)
        {
            state = 0x5348414B4C45544FUL;
            foreach (long part in new[] { band, x, y })
            {
                state ^= unchecked((ulong)part);
                state = Bits();
            }
        }

        ulong Bits()
        {
            unchecked
            {
                ulong z = state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>A number from 0 up to but not including 1.</summary>
        public double Next() => (Bits() >> 11) * (1.0 / (1UL << 53));

        public int Poisson(double mean, double chanceOfNone)
        {
            double u = Next(), chance = chanceOfNone, total = chance;
            int n = 0;
            while (u >= total && n < 12)
            {
                n++;
                chance *= mean / n;
                total += chance;
            }
            return n;
        }
    }
}
