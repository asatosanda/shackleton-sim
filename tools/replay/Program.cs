using System;
using System.IO;
using Shackleton.Core;

/// <summary>Replays a recording without graphics and checks that every fingerprint matches.</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            Console.Error.WriteLine("Usage: dotnet run --project tools/replay -- <recording> [telemetry.csv]");
            return 2;
        }
        Recording recording = Recording.Parse(File.ReadAllText(args[0]));
        string assets = Path.Combine(DiskTerrain.Root, "unity/Assets/StreamingAssets");
        TerrainStore ground = DiskTerrain.Open(Path.Combine(assets, "terrain"));
        Simulation simulation = recording.CreateSimulation(ground, DiskTerrain.OpenSky(ground, Path.Combine(assets, "sun.bytes")));
        var log = new Telemetry(simulation.State);
        bool same = recording.Matches(simulation.State);
        foreach (RoverInput input in recording.Inputs())
        {
            if (!same)
                break;
            simulation.Step(input);
            log.Add(simulation.State);
            same = recording.Matches(simulation.State);
        }
        RoverState end = simulation.State;
        Console.WriteLine(same ? $"Identical after {end.Tick} ticks ({(end.Time - recording.From.Time) / 1000.0:0.0} s)."
                               : $"Different at tick {end.Tick}.");
        Console.WriteLine($"Drove {end.Distance:0.000} m to x {end.X:0.000}, y {end.Y:0.000}, height {end.Height:0.000} m.");
        Console.WriteLine($"Battery {end.Charge:0.0} Wh. Mission: {end.Mission}.");
        if (args.Length > 1)
            File.WriteAllText(args[1], log.Csv);
        return same ? 0 : 1;
    }
}
