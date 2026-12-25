using System;
using System.Linq;
using Shackleton.Core;
using Xunit;

public class SoilTests
{
    static void SettleAll(SoilLayer soil)
    {
        for (int i = 0; i < 5000 && !soil.Settled; i++)
            soil.Settle();
        Assert.True(soil.Settled);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void NoSoilIsEverLostOrMade(int seed)
    {
        // Random digging, dumping and settling on a slope.
        var random = new Random(seed);
        var soil = new SoilLayer(new Slope { Grade = (random.NextDouble() - 0.5) * 0.8 });
        long added = 0;
        for (int i = 0; i < 3000; i++)
        {
            int steps = random.Next(-20000, 20000);
            soil.Move(random.Next(-40, 40), random.Next(-90, 90), steps);
            added += steps;
            if (i % 10 == 0)
                soil.Settle();
            Assert.True(i % 100 != 0 || soil.TotalMoved() == added);
        }
        SettleAll(soil);
        Assert.Equal(added, soil.TotalMoved());
    }

    [Fact]
    public void APileSettlesToTheAngleOfRepose()
    {
        var soil = new SoilLayer(new Slope());
        // 0.1 cubic meters on one point.
        for (int i = 0; i < 100; i++)
        {
            soil.Move(0, 0, (int)(0.001 / SoilLayer.VolumeStep));
            soil.Settle();
        }
        SettleAll(soil);
        double top = soil.Height(0, 0);
        // A cone of this volume with 35 degree sides is (3 V tan^2 / pi)^(1/3) = 0.36 m high.
        Assert.InRange(top, 0.31, 0.40);
        for (int row = -30; row < 30; row++)
            for (int col = -30; col < 30; col++)
                Assert.True(Math.Abs(soil.Height(col, row) - soil.Height(col + 1, row)) <= 0.7003 * SoilLayer.Cell + 0.001);
    }

    [Fact]
    public void NaturalSlopesStayPutUntilTouched()
    {
        var soil = new SoilLayer(new Slope { Grade = 1.2 });
        soil.Move(0, 0, 40);
        SettleAll(soil);
        Assert.True(soil.Changes().Count() < 20);
    }

    [Fact]
    public void DigsCarriesAndDumpsWithoutLosingSoil()
    {
        var sim = new Simulation(new Slope(), 0, 0, 0, 1);
        void Run(int ticks, RoverInput input)
        {
            for (int i = 0; i < ticks; i++)
            {
                sim.Step(input);
                Assert.Equal(0, sim.Soil.TotalMoved() + sim.State.Bucket);
            }
        }
        Run(100, default);
        Run(300, new RoverInput(20, 0, Tool.Dig));
        Assert.True(sim.State.DigForce > 20, $"{sim.State.DigForce}");
        Run(1200, new RoverInput(20, 0, Tool.Dig));
        Assert.Equal(Simulation.BucketSize, sim.State.Bucket);
        Assert.True(sim.Mass > RoverSpec.Mass + 160);
        Run(300, new RoverInput(-50, 0));
        Run(200, new RoverInput(0, 0, Tool.Dump));
        Assert.Equal(0, sim.State.Bucket);
        SettleAll(sim.Soil);
        Assert.Equal(0, sim.Soil.TotalMoved());
        double y = sim.State.Y + 1.1, highest = Enumerable.Range(-20, 40).Max(i => sim.Soil.Surface(i * 0.05, y));
        Assert.InRange(highest, 0.1, 0.5);
    }

    sealed class Slope : IGround
    {
        public double Grade;
        public string Digest => "slope";
        public GroundState StateAround(double x, double y, double radius) => GroundState.Ready;
        public double Height(double x, double y) => Grade * y;
        public void Heights(double west, double south, int width, double spacing, double[] into)
        {
            for (int i = 0; i < width * width; i++)
                into[i] = Height(west + i % width * spacing, south + i / width * spacing);
        }
    }
}
