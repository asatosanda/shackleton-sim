using System;
using System.Collections.Generic;
using System.Linq;
using Shackleton.Core;
using Xunit;

public class CraterTests
{
    static List<Crater> InSquare(double size)
    {
        var found = new List<Crater>();
        Craters.Find(0, 0, size, size, found);
        return found.Where(c => c.X >= 0 && c.X < size && c.Y >= 0 && c.Y < size).ToList();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(3)]
    [InlineData(5)]
    public void CountsFollowThePublishedLaw(double radius)
    {
        const double size = 1500;
        int count = InSquare(size).Count(c => c.Radius > radius);
        // The law counts all larger craters; subtract those above the largest one made here.
        double expected = size * size * Craters.Density
            * (1 / (radius * radius) - 1 / (Craters.LargestRadius * Craters.LargestRadius));
        Assert.InRange(count, expected - 4 * Math.Sqrt(expected), expected + 4 * Math.Sqrt(expected));
    }

    [Fact]
    public void ShapesStayInThePublishedRange()
    {
        foreach (Crater c in InSquare(300))
        {
            Assert.InRange(c.Radius, 1, 8);
            Assert.InRange(c.Depth / (2 * c.Radius), 0.0499, 0.1401);
            Assert.Equal(c.Rim - c.Depth, c.Height(0), 12);
            Assert.Equal(c.Rim, c.Height(c.Radius * c.Radius), 12);
            Assert.Equal(0, c.Height(4 * c.Radius * c.Radius), 12);
        }
    }

    [Fact]
    public void PointAndListAgree()
    {
        var found = new List<Crater>();
        Craters.Find(-60, -60, -20, -20, found);
        for (double x = -60; x <= -20; x += 1.7)
            for (double y = -60; y <= -20; y += 2.3)
            {
                double sum = found.Sum(c => c.Height((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)));
                Assert.Equal(sum, Craters.Height(x, y, 0), 9);
            }
    }

    [Fact]
    public void ReliefIsPinned()
    {
        // Changing any crater constant changes the ground, which breaks old recordings.
        double sum = 0;
        for (int i = 0; i < 100; i++)
            sum += Craters.Height(-2690 + i * 1.3, -6100 + i * 0.7, 0);
        Assert.Equal(-0.14688752209220649, sum);
    }
}
