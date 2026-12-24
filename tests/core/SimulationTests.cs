using System;
using System.Linq;
using Shackleton.Core;
using Xunit;

public class SimulationTests
{
    /// <summary>A plane that rises along map x.</summary>
    sealed class Plane : IGround
    {
        public double Grade;
        public string Digest => "plane";
        public GroundState StateAround(double x, double y, double radius) => GroundState.Ready;
        public double Height(double x, double y) => Grade * x;
    }

    static RoverInput Driver(int tick) => new RoverInput(tick % 900 < 700 ? 100 : -60, (tick / 130 % 5 - 2) * 40);

    [Fact]
    public void DrivesStraightAtTheSetSpeed()
    {
        var sim = new Simulation(new Plane(), 0, 0, 0, 1);
        for (int i = 0; i < 1000; i++)
            sim.Step(new RoverInput(50, 0));
        Assert.Equal(1.5, sim.State.Speed, 9);
        // 1.5 s to reach 1.5 m/s covers half the distance of driving at full speed.
        Assert.InRange(sim.State.Y, 28.85, 28.9);
        Assert.Equal(0, sim.State.X, 12);
    }

    [Fact]
    public void PositiveSteerTurnsRightOnTheExpectedCircle()
    {
        var sim = new Simulation(new Plane(), 0, 0, 0, 1);
        for (int i = 0; i < 50; i++)
            sim.Step(new RoverInput(100, 100));
        Assert.True(sim.State.X > 0 && sim.State.HeadingX > 0);
        // On a circle of radius R the heading turns by distance / R.
        double turned = Math.Atan2(sim.State.HeadingX, sim.State.HeadingY);
        Assert.Equal(sim.State.Distance / Simulation.TightestTurn, turned, 6);
    }

    [Fact]
    public void ReportsPitchAndRollAndStopsOnSteepClimbs()
    {
        var sim = new Simulation(new Plane { Grade = 0.6 }, 0, 0, 1, 0);
        Assert.Equal(0.6, sim.State.Pitch, 9);
        for (int i = 0; i < 100; i++)
            sim.Step(new RoverInput(100, 0));
        Assert.Equal(0, sim.State.Distance);
        for (int i = 0; i < 100; i++)
            sim.Step(new RoverInput(-100, 0));
        Assert.True(sim.State.X < -1);
        // Facing map y with the ground rising to the right rolls the rover up on its right side.
        Assert.Equal(0.6, new Simulation(new Plane { Grade = 0.6 }, 0, 0, 0, 1).State.Roll, 9);
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void SavedRecordingReplaysIdentically()
    {
        var recording = Recording.Start(RealTerrain.Open(), StartState, out Simulation sim);
        for (int i = 0; i < 15000; i++)
        {
            sim.Step(Driver(i));
            recording.Add(Driver(i), sim.State);
        }
        recording.Finish(sim.State);
        Assert.True(sim.State.Distance > 300);

        Recording loaded = Recording.Parse(recording.Save());
        Simulation again = loaded.CreateSimulation(RealTerrain.Open());
        foreach (RoverInput input in loaded.Inputs())
        {
            again.Step(input);
            Assert.True(loaded.Matches(again.State), $"Different at tick {again.State.Tick}");
        }
        Assert.Equal(sim.State.Hash(), again.State.Hash());
    }

    // Recorded in the web build. If the terrain, craters or driving change on purpose, record it again.
    [Fact]
    [Trait("Needs", "terrain")]
    public void ChromeRecordingReplaysIdenticallyHere()
    {
        Recording recording = Recording.Parse(System.IO.File.ReadAllText(RealTerrain.TestFile("chrome-recording.txt")));
        Simulation sim = recording.CreateSimulation(RealTerrain.Open());
        foreach (RoverInput input in recording.Inputs())
        {
            sim.Step(input);
            Assert.True(recording.Matches(sim.State), $"Different at tick {sim.State.Tick}");
        }
        Assert.True(sim.State.Tick > 700);
    }

    [Fact]
    public void NoticesATinyDifference()
    {
        var recording = Recording.Start(new Plane { Grade = 0.1 }, StartState, out Simulation sim);
        for (int i = 0; i < 500; i++)
        {
            sim.Step(Driver(i));
            recording.Add(Driver(i), sim.State);
        }
        var other = new Simulation(new Plane { Grade = 0.1 }, StartState.X + 1e-12, StartState.Y, StartState.HeadingX, StartState.HeadingY);
        foreach (RoverInput input in recording.Inputs())
            other.Step(input);
        Assert.False(recording.Matches(other.State));
    }

    [Fact]
    public void RejectsDamagedRecordingsAndTheWrongGround()
    {
        var recording = Recording.Start(new Plane(), StartState, out _);
        string text = recording.Save();
        Assert.Throws<FormatException>(() => Recording.Parse(text.Substring(0, text.Length - 4)));
        Assert.Throws<FormatException>(() => Recording.Parse("hello"));
        Assert.Throws<InvalidOperationException>(() =>
            Recording.Parse(text.Replace("plane", "other")).CreateSimulation(new Plane()));
    }

    static readonly RoverState StartState = new RoverState { X = -2687.5, Y = -6092.5, HeadingX = 0, HeadingY = 1 };
}
