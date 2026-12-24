using System;
using Shackleton.Core;
using Xunit;

public class PolarMapTests
{
    // Expected values come from PROJ, using the projection stored in NASA's 20 m file.
    [Theory]
    [InlineData(-89.67, 129.78, 7690.243762, -6402.723036)]
    [InlineData(-89.45, -137.0, -11374.348736, -12197.495681)]
    [InlineData(-85.0, 0.0, 0.000000, 151713.044418)]
    [InlineData(-88.0, 90.0, 60652.859613, 0.000000)]
    public void MatchesProj(double lat, double lon, double x, double y)
    {
        var map = PolarMap.FromLatLon(lat, lon);
        Assert.Equal(x, map.x, 3);
        Assert.Equal(y, map.y, 3);
        var back = PolarMap.ToLatLon(x, y);
        Assert.Equal(lat, back.latitude, 7);
        Assert.Equal(lon, back.longitude, 6);
    }

    [Fact]
    public void MoonFixedPositionMatchesLatitudeAndLongitude()
    {
        double lat = -89.45 * Math.PI / 180, lon = -137.0 * Math.PI / 180, r = PolarMap.MoonRadius + 1200;
        var map = PolarMap.FromLatLon(-89.45, -137.0);
        Vec3 p = PolarMap.ToMoonFixed(map.x, map.y, 1200);
        Assert.Equal(r * Math.Cos(lat) * Math.Cos(lon), p.X, 5);
        Assert.Equal(r * Math.Cos(lat) * Math.Sin(lon), p.Y, 5);
        Assert.Equal(r * Math.Sin(lat), p.Z, 5);
    }

    [Fact]
    public void LocalFrameFollowsTheMapAndDropsWithTheHorizon()
    {
        var frame = new LocalFrame(-1000, -7000);
        Vec3 here = frame.ToLocal(-1000, -7000, 50);
        Assert.Equal(0, here.X, 6);
        Assert.Equal(0, here.Y, 6);
        Assert.Equal(50, here.Z, 6);
        Assert.InRange(frame.ToLocal(-900, -7000, 0).X, 99.99, 100.01);
        Assert.InRange(frame.ToLocal(-1000, -6900, 0).Y, 99.99, 100.01);

        // Ground 40 km away falls by about d^2 / 2R = 460 m.
        double expected = 40000.0 * 40000.0 / (2 * PolarMap.MoonRadius);
        Assert.InRange(-frame.ToLocal(39000, -7000, 0).Z, expected * 0.995, expected * 1.005);
    }
}
