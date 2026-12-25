using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Shackleton.Core;

/// <summary>
/// Averages sunlight over many moments and writes the grids for tools.validate.illumination.
/// Usage: Illumination average OUTPUT [samples] | month OUTPUT YYYY-MM-DD | rays
/// A fourth grid holds one point for each 60 m pixel of NASA's map, to show what finer terrain changes.
/// </summary>
static class Program
{
    static readonly string Assets = Path.Combine(DiskTerrain.Root, "unity/Assets/StreamingAssets");
    static TerrainStore store;
    static SunTable sun;

    static int Main(string[] args)
    {
        store = DiskTerrain.Open(Path.Combine(Assets, "terrain"));
        sun = new SunTable(File.ReadAllBytes(Path.Combine(Assets, "sun.bytes")));
        switch (args.FirstOrDefault())
        {
            case "average":
                // One 18.6-year cycle, which covers every tilt of the Moon toward the Sun.
                Average(args[1], sun.First, TimeSpan.FromDays(6798.4), args.Length > 2 ? int.Parse(args[2]) : 2500);
                return 0;
            case "month":
                Average(args[1], DateTime.Parse(args[2] + "Z").ToUniversalTime(), TimeSpan.FromDays(29.5306), 709);
                return 0;
            case "rays":
                return CompareWithRays();
        }
        Console.Error.WriteLine("Usage: average OUTPUT [samples] | month OUTPUT YYYY-MM-DD | rays");
        return 2;
    }

    static Shadows NewShadows()
    {
        var shadows = new Shadows(store.Manifest);
        shadows.FillAll(store);
        return shadows;
    }

    static void Average(string folder, DateTime start, TimeSpan span, int samples)
    {
        var clock = Stopwatch.StartNew();
        const int Coarse = 3, CoarseSide = 255;
        int workers = Environment.ProcessorCount;
        var shadows = new Shadows[workers];
        var grids = new ShadowGrid[workers][];
        for (int w = 0; w < workers; w++)
        {
            shadows[w] = NewShadows();
            // NASA's pixel centers are at 30 m plus whole multiples of 60 m.
            var coarse = new ShadowGrid(CoarseSide, 60, shadows[w].Grids[1]);
            coarse.MoveTo(-8670, -14670);
            for (int i = 0; i < coarse.Heights.Length; i++)
                coarse.Heights[i] = (float)Height(shadows[w], coarse.West + i % CoarseSide * 60, coarse.South + i / CoarseSide * 60);
            grids[w] = shadows[w].Grids.Append(coarse).ToArray();
        }
        var totals = grids[0].Select(g => new long[g.Side * g.Side]).ToArray();
        int next = -1;
        Parallel.For(0, workers, w =>
        {
            uint[][] sums = grids[w].Select(g => new uint[g.Side * g.Side]).ToArray();
            for (int i; (i = System.Threading.Interlocked.Increment(ref next)) < samples;)
            {
                SunState state = sun.At(start + span * ((i + 0.5) / samples));
                shadows[w].Begin(state);
                shadows[w].Finish();
                grids[w][Coarse].Begin(state);
                grids[w][Coarse].Advance(CoarseSide);
                for (int g = 0; g < grids[w].Length; g++)
                {
                    byte[] lit = grids[w][g].Lit;
                    uint[] sum = sums[g];
                    for (int k = 0; k < lit.Length; k++)
                        sum[k] += lit[k];
                }
            }
            lock (totals)
                for (int g = 0; g < sums.Length; g++)
                    for (int k = 0; k < sums[g].Length; k++)
                        totals[g][k] += sums[g][k];
        });
        Directory.CreateDirectory(folder);
        for (int g = 0; g < totals.Length; g++)
        {
            ShadowGrid grid = grids[0][g];
            float[] mean = totals[g].Select(t => (float)(t / 255.0 / samples)).ToArray();
            var bytes = new byte[mean.Length * 4];
            Buffer.BlockCopy(mean, 0, bytes, 0, bytes.Length);
            File.WriteAllBytes(Path.Combine(folder, $"{grid.Spacing}m_{grid.Side}_{grid.West}_{grid.South}.f32"), bytes);
        }
        Console.WriteLine($"{samples} moments from {start:yyyy-MM-dd} over {span.TotalDays:0} days, in {clock.Elapsed.TotalSeconds:0} s.");
    }

    /// <summary>
    /// Compares the sweep with a slow, separate method: walk toward the Sun from random points and
    /// find the steepest angle to any terrain, using exact positions on the sphere.
    /// </summary>
    static int CompareWithRays()
    {
        Shadows shadows = NewShadows();
        // The simulation's own check for one point, compared with the same rays.
        var sky = new Sky(sun, shadows);
        int skySame = 0;
        double skyTotal = 0;
        var random = new Random(1);
        int points = 0, same = 0, opposite = 0;
        double total = 0;
        for (int moment = 0; moment < 60; moment++)
        {
            SunState s = sun.At(sun.First.AddDays(random.NextDouble() * 6798));
            shadows.Begin(s);
            var clock = Stopwatch.StartNew();
            shadows.Finish();
            if (moment == 59)
                Console.WriteLine($"One sweep of all three grids takes {clock.Elapsed.TotalMilliseconds:0} ms.");
            ShadowGrid rim = shadows.Grids[2];
            for (int i = 0; i < 200; i++, points++)
            {
                int col = random.Next(rim.Side), row = random.Next(rim.Side);
                double swept = rim.Lit[row * rim.Side + col] / 255.0;
                double x = rim.West + col * rim.Spacing, y = rim.South + row * rim.Spacing, marched = March(shadows, s, x, y);
                double seen = Math.Abs(sky.Visible(s, x, y, rim.Heights[row * rim.Side + col]) - marched);
                skyTotal += seen;
                if (seen < 0.1) skySame++;
                double difference = Math.Abs(swept - marched);
                total += difference;
                if (difference < 0.1) same++;
                if (difference > 0.9) opposite++;
            }
        }
        Console.WriteLine($"{points} points: {100.0 * same / points:0.0}% agree within a tenth of the Sun's disk, "
                        + $"{100.0 * opposite / points:0.00}% are opposite, mean difference {total / points:0.0000}.");
        Console.WriteLine($"For the rover's panels: {100.0 * skySame / points:0.0}% agree, mean difference {skyTotal / points:0.0000}.");
        return same > 0.95 * points && skySame > 0.95 * points ? 0 : 1;
    }

    static double March(Shadows shadows, SunState s, double x, double y)
    {
        double level = Math.Sqrt(s.Sun.X * s.Sun.X + s.Sun.Y * s.Sun.Y);
        double ux = s.Sun.Y / level, uy = s.Sun.X / level, horizon = -1.5;
        Vec3 eye = PolarMap.ToMoonFixed(x, y, Height(shadows, x, y)), up = eye * (1 / eye.Length);
        for (double d = 10; d < 200000; d += d < 10000 ? 5 : d < 28000 ? 20 : 80)
        {
            double px = x + ux * d, py = y + uy * d, height = Height(shadows, px, py);
            if (double.IsNaN(height))
                break;
            Vec3 toward = PolarMap.ToMoonFixed(px, py, height) - eye;
            horizon = Math.Max(horizon, Math.Asin(Vec3.Dot(toward, up) / toward.Length));
        }
        double h = Math.Max(-1, Math.Min(1, (s.Elevation(x, y) - horizon) / s.Radius));
        return 0.5 + (h * Math.Sqrt(1 - h * h) + Math.Asin(h)) / Math.PI;
    }

    static double Height(Shadows shadows, double x, double y)
    {
        for (int g = 2; g >= 0; g--)
        {
            ShadowGrid grid = shadows.Grids[g];
            double u = (x - grid.West) / grid.Spacing, v = (y - grid.South) / grid.Spacing;
            int col = (int)Math.Floor(u), row = (int)Math.Floor(v);
            if (col < 0 || row < 0 || col > grid.Side - 2 || row > grid.Side - 2)
                continue;
            u -= col;
            v -= row;
            int i = row * grid.Side + col;
            float[] h = grid.Heights;
            return (h[i] * (1 - u) + h[i + 1] * u) * (1 - v) + (h[i + grid.Side] * (1 - u) + h[i + grid.Side + 1] * u) * v;
        }
        return double.NaN;
    }
}
