using System;
using Shackleton.Core;
using Xunit;

public class HapkeTests
{
    const double Degree = Math.PI / 180;

    static double At(double incidence, double emission, double azimuth, double roughness = Hapke.Roughness)
    {
        double i = incidence * Degree, e = emission * Degree;
        double cosPhase = Math.Cos(i) * Math.Cos(e) + Math.Sin(i) * Math.Sin(e) * Math.Cos(azimuth * Degree);
        return Hapke.RadianceFactor(Math.Cos(i), Math.Cos(e), cosPhase, roughness);
    }

    [Theory]
    [InlineData(20, 60, 35)]
    [InlineData(75, 10, 120)]
    [InlineData(88, 45, 170)]
    public void SwappingSunAndViewerFollowsReciprocity(double i, double e, double azimuth) =>
        Assert.Equal(At(i, e, azimuth) / Math.Cos(i * Degree), At(e, i, azimuth) / Math.Cos(e * Degree), 9);

    [Fact]
    public void OverheadBrightnessIsThatOfLunarHighlands()
    {
        // Lunar highlands reflect roughly 0.1 to 0.2 at zero phase.
        Assert.InRange(At(0, 0, 0), 0.13, 0.22);
    }

    [Fact]
    public void SurgesAtOpposition()
    {
        double rise = At(30, 30, 0) / At(30, 30, 0 + 8);
        Assert.InRange(rise, 1.1, 2.5);
        for (double azimuth = 0; azimuth < 180; azimuth += 5)
            Assert.True(At(30, 30, azimuth) > At(30, 30, azimuth + 5));
    }

    [Fact]
    public void RoughnessFadesOutSmoothly()
    {
        Assert.Equal(At(40, 25, 60, 0), At(40, 25, 60, 1e-4), 4);
        Assert.True(At(80, 0, 0) < At(80, 0, 0, 0) * 1.5);
    }

    [Fact]
    public void FullMoonIsFlatAcrossTheDisk()
    {
        // A matte ball would fall to 0.5 at 60 degrees. The full Moon barely darkens.
        Assert.InRange(At(60, 60, 0) / At(0, 0, 0), 0.7, 1.05);
    }
}
