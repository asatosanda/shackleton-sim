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
            Console.Error.WriteLine("Usage: dotnet run --project tools/replay -- <recording> [terrain folder]");
            return 2;
        }
        Recording recording = Recording.Parse(File.ReadAllText(args[0]));
        TerrainStore ground = DiskTerrain.Open(args.Length > 1 ? args[1] : "unity/Assets/StreamingAssets/terrain");
        Simulation simulation = recording.CreateSimulation(ground);
        bool same = recording.Matches(simulation.State);
        foreach (RoverInput input in recording.Inputs())
        {
            if (!same)
                break;
            simulation.Step(input);
            same = recording.Matches(simulation.State);
        }
        RoverState end = simulation.State;
        Console.WriteLine(same ? $"Identical after {end.Tick} ticks ({end.Tick * Simulation.Dt:0.0} s)."
                               : $"Different at tick {end.Tick}.");
        Console.WriteLine($"Drove {end.Distance:0.000} m to x {end.X:0.000}, y {end.Y:0.000}, height {end.Height:0.000} m.");
        return same ? 0 : 1;
    }
}
