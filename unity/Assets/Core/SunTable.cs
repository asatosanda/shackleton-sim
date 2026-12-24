using System;

namespace Shackleton.Core
{
    /// <summary>
    /// Directions to the Sun and Earth over time, interpolated from the JPL ephemeris table made by
    /// tools.sun.ephemeris. Vectors are in the Moon-fixed frame of the terrain maps.
    /// </summary>
    public sealed class SunTable
    {
        const int Header = 24, Columns = 7;
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        readonly long start;
        readonly int step, count;
        readonly float[] values;

        public SunTable(byte[] data)
        {
            if (data.Length < Header || System.Text.Encoding.ASCII.GetString(data, 0, 8) != "SUNTABL1")
                throw new FormatException("This is not a sun table.");
            start = BitConverter.ToInt64(data, 8);
            step = BitConverter.ToInt32(data, 16);
            count = BitConverter.ToInt32(data, 20);
            values = new float[count * Columns];
            Buffer.BlockCopy(data, Header, values, 0, values.Length * 4);
        }

        public DateTime First => Epoch.AddSeconds(start);
        public DateTime Last => Epoch.AddSeconds(start + (count - 1L) * step);

        public SunState At(DateTime utc)
        {
            double position = ((utc - Epoch).TotalSeconds - start) / step;
            position = Math.Max(0, Math.Min(count - 1, position));
            // Cubic Lagrange interpolation through the four nearest rows.
            int i = Math.Max(0, Math.Min(count - 4, (int)position - 1));
            double t = position - i;
            double a = -(t - 1) * (t - 2) * (t - 3) / 6, b = t * (t - 2) * (t - 3) / 2;
            double c = -t * (t - 1) * (t - 3) / 2, d = t * (t - 1) * (t - 2) / 6;
            double Column(int k) => a * values[i * Columns + k] + b * values[(i + 1) * Columns + k]
                                  + c * values[(i + 2) * Columns + k] + d * values[(i + 3) * Columns + k];
            return new SunState(Unit(new Vec3(Column(0), Column(1), Column(2))),
                                Unit(new Vec3(Column(3), Column(4), Column(5))), Column(6));
        }

        static Vec3 Unit(Vec3 v) => v * (1 / v.Length);
    }

    public readonly struct SunState
    {
        /// <summary>Unit vectors toward the centers of the Sun and Earth, Moon-fixed.</summary>
        public readonly Vec3 Sun, Earth;
        /// <summary>Half the Sun's apparent width, in radians.</summary>
        public readonly double Radius;

        public SunState(Vec3 sun, Vec3 earth, double radius) { Sun = sun; Earth = earth; Radius = radius; }

        /// <summary>Sun angle above the horizontal plane at a map position, in radians.</summary>
        public double Elevation(double mapX, double mapY)
        {
            Vec3 up = PolarMap.ToMoonFixed(mapX, mapY, 0);
            return Math.Asin(Vec3.Dot(Sun, up) / up.Length);
        }

        /// <summary>
        /// Sunlight reflected by Earth, relative to direct sunlight: Earth's geometric albedo of 0.37
        /// times its apparent size, dimmed by its phase as a matte sphere.
        /// </summary>
        public double Earthshine
        {
            get
            {
                double phase = Math.Acos(Math.Max(-1, Math.Min(1, -Vec3.Dot(Sun, Earth))));
                // The Sun and Earth are opposite in the Moon's sky at full Earth.
                double shape = (Math.Sin(phase) + (Math.PI - phase) * Math.Cos(phase)) / Math.PI;
                return 0.37 * (6371.0 / 384400) * (6371.0 / 384400) * shape;
            }
        }
    }
}
