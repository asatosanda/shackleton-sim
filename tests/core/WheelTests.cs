using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Shackleton.Core;
using Xunit;
using Xunit.Abstractions;

public class WheelTests
{
    const double Degree = Math.PI / 180;
    readonly ITestOutputHelper output;

    public WheelTests(ITestOutputHelper output) => this.output = output;

    [Fact]
    public void ExactMathIsAccurate()
    {
        for (double x = -2; x <= 2; x += 0.013)
        {
            ExactMath.SinCos(x, out double sin, out double cos);
            Assert.Equal(Math.Sin(x), sin, 13);
            Assert.Equal(Math.Cos(x), cos, 13);
        }
        for (double x = -40; x < 5; x += 0.37)
            Assert.InRange(ExactMath.Exp(x) / Math.Exp(x), 1 - 1e-13, 1 + 1e-13);
        for (double x = 1e-9; x < 1e3; x *= 1.7)
            Assert.InRange(ExactMath.Pow(x, 1.37) / Math.Pow(x, 1.37), 1 - 1e-12, 1 + 1e-12);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.01)]
    public void AgreesWithPublishedWheelTests(double lugs)
    {
        var wheel = new Wheel(0.15735, 0.165, lugs, Soil.Simulant);
        var pullErrors = new List<double>();
        var torqueErrors = new List<double>();
        var sinkErrors = new List<double>();
        foreach (string line in File.ReadLines(RealTerrain.TestFile("wheel-tests.csv")).Where(l => l[0] != '#'))
        {
            double[] m = line.Split(',').Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            if (m[0] != lugs)
                continue;
            double entry = wheel.Entry(80, m[1]);
            WheelForces f = wheel.Forces(entry, m[1]);
            Assert.Equal(80, f.Lift, 6);
            output.WriteLine(FormattableString.Invariant($"slip {m[1]:0.0}: pull {f.Pull:0.0} ({m[2]:0.0} measured) N, torque {f.Torque:0.0} ({m[3]:0.0}) N m, sinkage {1000 * wheel.Sinkage(entry):0.0} ({1000 * m[4]:0.0}) mm"));
            pullErrors.Add(Math.Abs(f.Pull / m[2] - 1));
            sinkErrors.Add(Math.Abs(wheel.Sinkage(entry) / m[4] - 1));
            if (m[3] > 0)
                torqueErrors.Add(Math.Abs(f.Torque / m[3] - 1));
        }
        output.WriteLine($"median error: pull {Median(pullErrors):P0}, torque {Median(torqueErrors):P0}, sinkage {Median(sinkErrors):P0}");
        Assert.True(Median(pullErrors) < (lugs > 0 ? 0.30 : 0.45));
        Assert.True(Median(torqueErrors) < 0.25);
        Assert.True(Median(sinkErrors) < 0.40);
    }

    static double Median(List<double> values)
    {
        values.Sort();
        return (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2;
    }

    [Fact]
    public void SidewaysForceOpposesDriftAndSharesTheGrip()
    {
        var wheel = new Wheel(0.25, 0.2, 0.01, Soil.Lunar);
        double entry = wheel.Entry(182, 0.2);
        WheelForces straight = wheel.Forces(entry, 0.2), right = wheel.Forces(entry, 0.2, 0.3), left = wheel.Forces(entry, 0.2, -0.3);
        Assert.Equal(0, straight.Side);
        Assert.True(right.Side < 0);
        Assert.Equal(-right.Side, left.Side, 9);
        Assert.True(right.Pull < straight.Pull);
        Assert.True(wheel.Forces(wheel.Entry(182, -0.9), -0.9).Pull < -50);
    }

    [Fact]
    public void BladeMatchesAPublishedLunarExample()
    {
        // Wilkinson and DeGennaro (2007), tables 1 and 3: a 1 m blade 0.15 m deep takes 246 N on the Moon.
        var blade = new Blade(1, 1.63, 1680, 170, 1930, 35 * Degree, 10 * Degree, 45 * Degree, 30 * Degree);
        Assert.InRange(blade.Force(0.15), 239, 253);
        // The easiest wedge can only need less.
        var easiest = new Blade(1, 1.63, 1680, 0, 0, 35 * Degree, 10 * Degree, 45 * Degree);
        var fixedWedge = new Blade(1, 1.63, 1680, 0, 0, 35 * Degree, 10 * Degree, 45 * Degree, 30 * Degree);
        Assert.InRange(easiest.Force(0.5) / fixedWedge.Force(0.5), 0.8, 1);
    }
}
