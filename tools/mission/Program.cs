using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Shackleton.Core;

/// <summary>
/// Plays the mission without graphics.
/// Usage: route OUTPUT | run DATE LEAVE_WITH_WH OUTPUT_FOLDER | sweep FIRST_DATE DAYS STEP_HOURS OUTPUT
/// </summary>
static class Program
{
    static readonly string Assets = Path.Combine(DiskTerrain.Root, "unity/Assets/StreamingAssets");
    static readonly double[] Levels = { 0.1, 0.3 };   // Shares of a full battery to leave with.

    static int Main(string[] args)
    {
        TerrainStore ground = DiskTerrain.Open(Path.Combine(Assets, "terrain"));
        Sky sky = DiskTerrain.OpenSky(ground, Path.Combine(Assets, "sun.bytes"));
        var route = Route.Plan(ground, Mission.BaseX, Mission.BaseY, Mission.SiteX, Mission.SiteY);
        switch (args.FirstOrDefault())
        {
            case "route" when args.Length == 2:
                File.WriteAllLines(args[1], route.Select(p => FormattableString.Invariant($"{p.x},{p.y},{ground.Height(p.x, p.y):0.00}")).Prepend("x_m,y_m,height_m"));
                Console.WriteLine($"{Length(route):0} m each way.");
                return 0;
            case "run" when args.Length == 4:
                RoverState end = Play(ground, sky, route, Date(args[1]), double.Parse(args[2], CultureInfo.InvariantCulture), out Recording recording, out Telemetry log);
                Directory.CreateDirectory(args[3]);
                File.WriteAllText(Path.Combine(args[3], "recording.txt"), recording.Save());
                File.WriteAllText(Path.Combine(args[3], "telemetry.csv"), log.Csv);
                Console.WriteLine($"{end.Mission} at {SunTable.ToDate(end.Time):yyyy-MM-dd HH:mm} UTC, {end.Distance:0} m driven, {end.Charge:0} Wh left.");
                return end.Mission == MissionResult.Passed ? 0 : 1;
            case "sweep" when args.Length == 5:
                Sweep(ground, route, Date(args[1]), double.Parse(args[2], CultureInfo.InvariantCulture), double.Parse(args[3], CultureInfo.InvariantCulture), args[4]);
                return 0;
        }
        Console.Error.WriteLine("Usage: route OUTPUT | run DATE LEAVE_WITH_WH OUTPUT_FOLDER | sweep FIRST_DATE DAYS STEP_HOURS OUTPUT");
        return 2;
    }

    static RoverState Play(TerrainStore ground, Sky sky, List<(double, double)> route, DateTime start, double leaveWith,
                           out Recording recording, out Telemetry log)
    {
        recording = Recording.Start(ground, sky, Mission.Start(SunTable.ToMilliseconds(start)), null, out Simulation simulation);
        log = new Telemetry(simulation.State);
        var pilot = new Autopilot(route, leaveWith);
        while (simulation.State.Mission == MissionResult.Underway)
        {
            RoverInput input = pilot.Next(simulation.State);
            simulation.Step(input);
            recording.Add(input, simulation.State);
            log.Add(simulation.State);
        }
        recording.Finish(simulation.State);
        return simulation.State;
    }

    static void Sweep(TerrainStore ground, List<(double, double)> route, DateTime first, double days, double step, string output)
    {
        // Tiles and sky are only read once loaded. Reading them all first keeps the threads apart.
        Sky sky = DiskTerrain.OpenSky(ground, Path.Combine(Assets, "sun.bytes"));
        foreach (var (x, y) in route)
            ground.StateAround(x, y, 100);
        var runs = (from i in Enumerable.Range(0, (int)Math.Ceiling(days * 24 / step)) from level in Levels
                    select (start: first.AddHours(i * step), level)).ToArray();
        var rows = new string[runs.Length];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.ForEach(Partitioner.Create(0, runs.Length, 1), range =>
        {
            for (int i = range.Item1; i < range.Item2; i++)
            {
                var (start, level) = runs[i];
                RoverState end = Play(ground, sky, route, start, level * Power.Capacity, out _, out _);
                double hours = (end.Time - SunTable.ToMilliseconds(start)) / 3600000.0;
                rows[i] = FormattableString.Invariant($"{start:yyyy-MM-ddTHH:mm}Z,{level},{end.Mission},{hours:0.00},{end.Charge:0},{end.Distance:0}");
            }
        });
        File.WriteAllLines(output, rows.Prepend("start_utc,leave_with,result,hours,charge_wh,distance_m"));
        Console.WriteLine($"{runs.Length} missions in {clock.Elapsed.TotalSeconds:0} s: {rows.Count(r => r.Contains("Passed"))} passed.");
    }

    static double Length(List<(double x, double y)> route) =>
        route.Zip(route.Skip(1), (a, b) => Math.Sqrt(Math.Pow(a.x - b.x, 2) + Math.Pow(a.y - b.y, 2))).Sum();

    static DateTime Date(string text) =>
        DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
