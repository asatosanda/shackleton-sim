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
        public void Heights(double west, double south, int width, double spacing, double[] into)
        {
            for (int i = 0; i < width * width; i++)
                into[i] = Grade * (west + i % width * spacing);
        }
    }

    static RoverInput Driver(int tick) => new RoverInput(tick % 900 < 700 ? 100 : -60, (tick / 130 % 5 - 2) * 40, tick % 2000 < 500 ? Tool.Dig : tick % 2000 < 1800 ? Tool.None : Tool.Dump);

    [Fact]
    public void RollsOnLevelGroundWithLittleSlip()
    {
        var sim = new Simulation(new Plane(), 0, 0, 0, 1);
        for (int i = 0; i < 1000; i++)
            sim.Step(new RoverInput(50, 0));
        Assert.Equal(0.5, sim.State.RimSpeed, 9);
        Assert.InRange(sim.State.Slip, 0.01, 0.12);
        Assert.InRange(sim.State.Speed, 0.44, 0.495);
        Assert.InRange(sim.State.Sinkage, 0.01, 0.04);
        Assert.InRange(sim.State.Power, 20, 120);
        Assert.Equal(0, sim.State.X, 12);
        // It stops, and then stays stopped.
        for (int i = 0; i < 200; i++)
            sim.Step(default);
        double y = sim.State.Y;
        sim.Step(default);
        Assert.Equal(y, sim.State.Y);
        Assert.Equal(0, sim.State.Speed);
    }

    [Fact]
    public void PositiveSteerTurnsRightOnTheExpectedCircle()
    {
        var sim = new Simulation(new Plane(), 0, 0, 0, 1);
        for (int i = 0; i < 100; i++)
            sim.Step(new RoverInput(100, 100));
        Assert.True(sim.State.X > 0 && sim.State.HeadingX > 0);
        // On a circle of radius R the heading turns by distance / R.
        double turned = Math.Atan2(sim.State.HeadingX, sim.State.HeadingY);
        Assert.Equal(sim.State.Distance / Simulation.TightestTurn, turned, 6);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(10, true)]
    [InlineData(15, true)]
    [InlineData(20, false)]
    [InlineData(25, false)]
    public void ClimbsGentleSlopesOnly(double degrees, bool climbs)
    {
        var sim = new Simulation(new Plane { Grade = Math.Tan(degrees * Math.PI / 180) }, 0, 0, 1, 0);
        for (int i = 0; i < 1500; i++)
            sim.Step(new RoverInput(30, 0));
        Assert.Equal(climbs, sim.State.Speed > 0.01);
        Assert.True(climbs || sim.State.Sinkage > 0.05);
    }

    [Fact]
    public void SlipAndSinkageGrowWithSlope()
    {
        double lastSlip = -1, lastSinkage = 0;
        foreach (double grade in new[] { -0.1, 0, 0.1, 0.2 })
        {
            var sim = new Simulation(new Plane { Grade = grade }, 0, 0, 1, 0);
            for (int i = 0; i < 1000; i++)
                sim.Step(new RoverInput(30, 0));
            Assert.True(sim.State.Slip > lastSlip);
            Assert.True(grade <= 0 || sim.State.Sinkage > lastSinkage);
            (lastSlip, lastSinkage) = (sim.State.Slip, sim.State.Sinkage);
        }
    }

    [Fact]
    public void DriftsDownhillAcrossASlopeButHoldsWhenStopped()
    {
        // Facing map y with the ground rising to the right rolls the rover up on its right side.
        var sim = new Simulation(new Plane { Grade = 0.2 }, 0, 0, 0, 1);
        Assert.Equal(0.2, sim.State.Roll, 9);
        for (int i = 0; i < 500; i++)
            sim.Step(default);
        Assert.Equal(0, sim.State.X);
        for (int i = 0; i < 1000; i++)
            sim.Step(new RoverInput(30, 0));
        Assert.True(sim.State.X < -0.05 && sim.State.Y > 3, $"{sim.State.X} {sim.State.Y}");
    }

    [Fact]
    public void RecordingKeepsEarlierDigging()
    {
        var ground = new Plane { Grade = 0.05 };
        var sim = new Simulation(ground, 0, 0, 0, 1);
        for (int i = 0; i < 700; i++)
            sim.Step(new RoverInput(30, 20, Tool.Dig));
        var recording = Recording.Start(ground, null, sim.State, sim.Soil, out Simulation live);
        Assert.Equal(sim.State.Bucket, live.State.Bucket);
        for (int i = 0; i < 600; i++)
        {
            var input = new RoverInput(-40, -30, i > 300 ? Tool.Dump : Tool.None);
            live.Step(input);
            recording.Add(input, live.State);
        }
        recording.Finish(live.State);
        Recording loaded = Recording.Parse(recording.Save());
        Simulation again = loaded.CreateSimulation(ground, null);
        foreach (RoverInput input in loaded.Inputs())
        {
            again.Step(input);
            Assert.True(loaded.Matches(again.State));
        }
        Assert.Equal(sim.Soil.TotalMoved() + sim.State.Bucket, again.Soil.TotalMoved() + again.State.Bucket);
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void SavedRecordingReplaysIdentically()
    {
        var recording = Recording.Start(RealTerrain.Open(), Sky.Value, StartState, null, out Simulation sim);
        for (int i = 0; i < 15000; i++)
        {
            sim.Step(Driver(i));
            recording.Add(Driver(i), sim.State);
        }
        recording.Finish(sim.State);
        Assert.True(sim.State.Distance > 100);

        Recording loaded = Recording.Parse(recording.Save());
        Simulation again = loaded.CreateSimulation(RealTerrain.Open(), Sky.Value);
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
        Simulation sim = recording.CreateSimulation(RealTerrain.Open(), Sky.Value);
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
        var recording = Recording.Start(new Plane { Grade = 0.1 }, null, StartState, null, out Simulation sim);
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
        var recording = Recording.Start(new Plane(), null, StartState, null, out _);
        string text = recording.Save();
        Assert.Throws<FormatException>(() => Recording.Parse(text.Substring(0, text.Length - 4)));
        Assert.Throws<FormatException>(() => Recording.Parse("hello"));
        Assert.Throws<InvalidOperationException>(() =>
            Recording.Parse(text.Replace("plane", "other")).CreateSimulation(new Plane(), null));
    }

    static readonly Lazy<Sky> Sky = new Lazy<Sky>(() => RealTerrain.Sky());

    static readonly RoverState StartState = new RoverState
    {
        X = -2687.5, Y = -6092.5, HeadingX = 0, HeadingY = 1, Charge = Power.Capacity,
        Time = SunTable.ToMilliseconds(new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc))
    };
}
