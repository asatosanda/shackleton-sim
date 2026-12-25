using System;
using System.IO;
using Shackleton.Core;
using Xunit;

public class PowerTests
{
    static readonly Lazy<TerrainStore> Ground = new Lazy<TerrainStore>(() => RealTerrain.Open());
    static readonly Lazy<Sky> Sky = new Lazy<Sky>(() => RealTerrain.Sky());
    static readonly long Summer = Date(2026, 12, 23), Winter = Date(2027, 7, 1);

    static long Date(int year, int month, int day) =>
        SunTable.ToMilliseconds(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));

    static SunState SunAt(double bearing, double radius = 0.00465247) =>
        new SunState(new Vec3(Math.Sin(bearing), Math.Cos(bearing), 0), new Vec3(1, 0, 0), radius);

    static RoverState Lit => new RoverState { HeadingX = 1, Sunlit = 1 };

    [Fact]
    public void PanelsGiveWhatNasaStates()
    {
        // NASA: 320 W from one panel, about 450 W with a rear corner toward the Sun. The rover faces map x.
        Assert.Equal(320, Power.Solar(SunAt(Math.PI / 2), Lit), 6);
        Assert.Equal(320, Power.Solar(SunAt(Math.PI), Lit), 6);
        Assert.InRange(Power.Solar(SunAt(Math.PI * 3 / 4), Lit), 445, 455);
        // There is no panel in front.
        Assert.Equal(0, Power.Solar(SunAt(0), Lit), 6);
    }

    [Fact]
    public void SunlightFallsWithShadowAndDistance()
    {
        RoverState half = Lit;
        half.Sunlit = 0.5;
        Assert.Equal(160, Power.Solar(SunAt(Math.PI), half), 6);
        Assert.Equal(80, Power.Solar(SunAt(Math.PI, 0.00465247 / 2), Lit), 6);
    }

    [Fact]
    public void LeaningTowardTheSunHelps()
    {
        // The rover faces away from the Sun, nose up, so its back panel looks a little down.
        RoverState up = Lit;
        up.Pitch = 0.2;
        Assert.Equal(320 / Math.Sqrt(1.04), Power.Solar(SunAt(Math.PI), up), 6);
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void FullBatteryLastsFiftyHoursAsleepInTheDark()
    {
        var sim = new Simulation(Ground.Value, Sky.Value, new SoilLayer(Ground.Value), AtSite(Winter));
        while (!sim.State.BatteryEmpty)
        {
            sim.Step(new RoverInput(0, 0, Tool.Sleep));
            Assert.Equal(0, sim.State.Solar);
        }
        Assert.InRange((sim.State.Time - Winter) / 3600000.0, 49.9, 50.1);
    }

    static RoverState AtSite(long time) => new RoverState
    {
        X = Mission.SiteX, Y = Mission.SiteY, HeadingX = 1, Time = time, Charge = Power.Capacity
    };

    [Fact]
    [Trait("Needs", "terrain")]
    public void DigSiteIsDarkAllYear()
    {
        for (int hour = 0; hour < 24 * 365; hour += 7)
        {
            SunState sun = Sky.Value.At(Summer + hour * 3600000L);
            double height = Ground.Value.Height(Mission.SiteX, Mission.SiteY) + Power.PanelHeight;
            Assert.Equal(0, Sky.Value.Visible(sun, Mission.SiteX, Mission.SiteY, height));
        }
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void SleepingInTheSunChargesTheBattery()
    {
        var sim = new Simulation(Ground.Value, Sky.Value, new SoilLayer(Ground.Value), Mission.Start(Summer));
        double before = sim.State.Charge, energy = 0;
        for (int i = 0; i < 240; i++)
        {
            sim.Step(new RoverInput(0, 0, Tool.Sleep));
            energy += (sim.State.Solar - sim.State.Load) / 120;
        }
        Assert.True(sim.State.Asleep && energy > 100, $"{energy}");
        Assert.Equal(before + energy, sim.State.Charge, 6);
        Assert.Equal(Summer + 240 * 30000L, sim.State.Time);
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void EmptyBatteryStopsTheRoverAndFailsTheMission()
    {
        RoverState start = Mission.Start(Winter, 0.001);
        var sim = new Simulation(Ground.Value, Sky.Value, new SoilLayer(Ground.Value), start);
        for (int i = 0; i < 4000; i++)
            sim.Step(new RoverInput(100, 0));
        Assert.Equal(MissionResult.BatteryEmpty, sim.State.Mission);
        Assert.Equal(0, sim.State.Speed);
        double x = sim.State.X;
        sim.Step(new RoverInput(100, 0));
        Assert.Equal(x, sim.State.X);
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void OnlySoilFromTheSiteCounts()
    {
        // Dig half a bucket at the base, then dump it there.
        var sim = new Simulation(Ground.Value, Sky.Value, new SoilLayer(Ground.Value), Mission.Start(Summer));
        for (int i = 0; i < 500; i++)
            sim.Step(new RoverInput(30, 0, Tool.Dig));
        Assert.True(sim.State.Bucket > 0);
        for (int i = 0; i < 500; i++)
            sim.Step(new RoverInput(0, 0, Tool.Dump));
        Assert.Equal(0, sim.State.Bucket);
        Assert.Equal(0, sim.State.Delivered);

        // Soil from the site, already in the bucket, passes when dumped at the base.
        RoverState loaded = Mission.Start(Summer);
        loaded.Bucket = Simulation.BucketSize;
        loaded.Sample = loaded.Bucket * 3 / 4;
        sim = new Simulation(Ground.Value, Sky.Value, new SoilLayer(Ground.Value), loaded);
        for (int i = 0; i < 200; i++)
        {
            sim.Step(new RoverInput(0, 0, Tool.Dump));
            Assert.Equal(loaded.Sample, sim.State.Sample + sim.State.Delivered);
        }
        Assert.Equal(MissionResult.Passed, sim.State.Mission);
        Assert.Equal(0, sim.State.Sample);
    }

    [Fact]
    [Trait("Needs", "terrain")]
    public void MissionRecordingReplaysWithTheSameTelemetry()
    {
        var recording = Recording.Start(Ground.Value, Sky.Value, Mission.Start(Summer), null, out Simulation sim);
        var log = new Telemetry(sim.State);
        for (int i = 0; i < 3000; i++)
        {
            var input = i < 600 ? new RoverInput(0, 0, Tool.Sleep) : new RoverInput(80, i / 300 % 3 * 40 - 40, i > 2000 ? Tool.Dig : Tool.None);
            sim.Step(input);
            recording.Add(input, sim.State);
            log.Add(sim.State);
        }
        recording.Finish(sim.State);

        Recording loaded = Recording.Parse(recording.Save());
        Simulation again = loaded.CreateSimulation(Ground.Value, Sky.Value);
        var copy = new Telemetry(again.State);
        foreach (RoverInput input in loaded.Inputs())
        {
            again.Step(input);
            copy.Add(again.State);
            Assert.True(loaded.Matches(again.State), $"Different at tick {again.State.Tick}");
        }
        Assert.Equal(log.Csv, copy.Csv);
        Assert.Throws<InvalidOperationException>(() => loaded.CreateSimulation(Ground.Value, null));
    }

    [Fact]
    public void AsinMatchesTheLibrary()
    {
        for (int i = -1000; i <= 1000; i++)
            Assert.InRange(ExactMath.Asin(i / 1000.0) - Math.Asin(i / 1000.0), -1e-14, 1e-14);
    }
}
