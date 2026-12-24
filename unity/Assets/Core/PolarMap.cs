using System;

namespace Shackleton.Core
{
    /// <summary>
    /// The south polar stereographic map used by the NASA height files, on a sphere.
    /// Map x points to 90 degrees east and map y to 0 degrees east.
    /// </summary>
    public static class PolarMap
    {
        public const double MoonRadius = 1737400.0;
        const double Degrees = 180.0 / Math.PI;

        public static (double x, double y) FromLatLon(double latitude, double longitude)
        {
            double rho = 2 * MoonRadius * Math.Tan((90 + latitude) / Degrees / 2);
            double lon = longitude / Degrees;
            return (rho * Math.Sin(lon), rho * Math.Cos(lon));
        }

        public static (double latitude, double longitude) ToLatLon(double x, double y)
        {
            double fromPole = 2 * Math.Atan(Math.Sqrt(x * x + y * y) / (2 * MoonRadius));
            return (fromPole * Degrees - 90, Math.Atan2(x, y) * Degrees);
        }

        /// <summary>Moon-fixed position: z to the north pole, x to 0 degrees east.</summary>
        public static Vec3 ToMoonFixed(double x, double y, double height)
        {
            double s = (x * x + y * y) / (4 * MoonRadius * MoonRadius);
            double r = MoonRadius + height;
            double k = r / (MoonRadius * (1 + s));
            return new Vec3(y * k, x * k, -r * (1 - s) / (1 + s));
        }
    }

    /// <summary>
    /// A flat frame touching the Moon at one map point. X follows map x, Y follows map y and
    /// Z points up, so distant ground drops away with the curve of the Moon.
    /// </summary>
    public sealed class LocalFrame
    {
        readonly Vec3 origin, right, forward, up;

        public LocalFrame(double mapX, double mapY)
        {
            origin = PolarMap.ToMoonFixed(mapX, mapY, 0);
            up = origin * (1 / origin.Length);
            // Moving along map x changes Moon-fixed y; remove the part that points up.
            Vec3 alongX = PolarMap.ToMoonFixed(mapX + 1, mapY, 0) - PolarMap.ToMoonFixed(mapX - 1, mapY, 0);
            alongX -= up * Vec3.Dot(alongX, up);
            right = alongX * (1 / alongX.Length);
            forward = new Vec3(up.Y * right.Z - up.Z * right.Y,
                               up.Z * right.X - up.X * right.Z,
                               up.X * right.Y - up.Y * right.X);
        }

        /// <summary>Turns a Moon-fixed direction into this frame.</summary>
        public Vec3 DirectionToLocal(Vec3 d) => new Vec3(Vec3.Dot(d, right), Vec3.Dot(d, forward), Vec3.Dot(d, up));

        public Vec3 ToLocal(double mapX, double mapY, double height)
        {
            Vec3 d = PolarMap.ToMoonFixed(mapX, mapY, height) - origin;
            return DirectionToLocal(d);
        }
    }
}
