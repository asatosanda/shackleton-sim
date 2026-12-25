using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Shackleton.Core;

/// <summary>
/// Writes what the models give, for tools.validate.models to draw beside the published values.
/// Usage: dotnet run -c Release --project tools/curves -- OUTPUT_FOLDER
/// </summary>
static class Program
{
    static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: dotnet run -c Release --project tools/curves -- OUTPUT_FOLDER");
            return 2;
        }
        Directory.CreateDirectory(args[0]);
        void Write(string name, string header, IEnumerable<string> rows) =>
            File.WriteAllLines(Path.Combine(args[0], name), rows.Prepend(header));
        Write("wheel.csv", "lug_m,slip,pull_n,torque_nm,sinkage_m", WheelRows());
        Write("craters.csv", "radius_m,count,law", CraterRows());
        Write("pile.csv", "distance_m,height_m", PileRows());
        return 0;
    }

    /// <summary>The wheel, load and soil of the published tests.</summary>
    static IEnumerable<string> WheelRows()
    {
        foreach (double lug in new[] { 0, 0.01 })
        {
            var wheel = new Wheel(0.15735, 0.165, lug, Soil.Simulant);
            for (int i = 0; i <= 60; i++)
            {
                double slip = i / 100.0, entry = wheel.Entry(80, slip);
                WheelForces f = wheel.Forces(entry, slip);
                yield return FormattableString.Invariant($"{lug},{slip},{f.Pull:0.000},{f.Torque:0.000},{wheel.Sinkage(entry):0.000000}");
            }
        }
    }

    /// <summary>Craters larger than each size in a 1.5 km square, and the published law.</summary>
    static IEnumerable<string> CraterRows()
    {
        const double size = 1500;
        var found = new List<Crater>();
        Craters.Find(0, 0, size, size, found);
        double[] radii = found.Where(c => c.X >= 0 && c.X < size && c.Y >= 0 && c.Y < size).Select(c => c.Radius).ToArray();
        for (double r = Craters.SmallestRadius; r < 7.5; r *= 1.05)
        {
            double law = size * size * Craters.Density * (1 / (r * r) - 1 / (Craters.LargestRadius * Craters.LargestRadius));
            yield return FormattableString.Invariant($"{r:0.0000},{radii.Count(x => x > r)},{law:0.0}");
        }
    }

    /// <summary>A slice through 0.1 cubic meters of soil poured on one point of level ground.</summary>
    static IEnumerable<string> PileRows()
    {
        var soil = new SoilLayer(new Level());
        for (int i = 0; i < 100; i++)
        {
            soil.Move(0, 0, (int)(0.001 / SoilLayer.VolumeStep));
            soil.Settle();
        }
        while (!soil.Settled)
            soil.Settle();
        for (int col = -16; col <= 16; col++)
            yield return FormattableString.Invariant($"{col * SoilLayer.Cell:0.00},{soil.Height(col, 0):0.0000}");
    }

    sealed class Level : IGround
    {
        public string Digest => "level";
        public GroundState StateAround(double x, double y, double radius) => GroundState.Ready;
        public double Height(double x, double y) => 0;
        public void Heights(double west, double south, int width, double spacing, double[] into) => Array.Clear(into, 0, into.Length);
    }
}
