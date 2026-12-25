using System;
using System.Globalization;
using System.Text;

namespace Shackleton.Core
{
    /// <summary>
    /// A log of a session as CSV: a row every 10 seconds awake and every 10 minutes asleep. The
    /// same session gives the same text in the browser and without graphics.
    /// </summary>
    public sealed class Telemetry
    {
        const long Awake = 10000, Asleep = 600000;
        readonly StringBuilder text = new StringBuilder(
            "utc,x_m,y_m,height_m,speed_m_s,slip,sinkage_m,pitch_deg,roll_deg,sunlit,solar_w,load_w,charge_wh,asleep,bucket_l,sample_l,delivered_l,distance_m,mission\n");
        long last = long.MinValue;
        MissionResult result;

        public Telemetry(RoverState start) => Write(start);

        /// <summary>Call after every tick.</summary>
        public void Add(RoverState s)
        {
            if (s.Time - last >= (s.Asleep ? Asleep : Awake) || s.Mission != result)
                Write(s);
        }

        void Write(RoverState s)
        {
            last = s.Time;
            result = s.Mission;
            text.Append(SunTable.ToDate(s.Time).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            Number(s.X, 3);
            Number(s.Y, 3);
            Number(s.Height, 3);
            Number(s.Speed, 3);
            Number(s.Slip, 3);
            Number(s.Sinkage, 4);
            Number(Degrees(s.Pitch), 2);
            Number(Degrees(s.Roll), 2);
            Number(s.Sunlit, 3);
            Number(s.Solar, 1);
            Number(s.Load, 1);
            Number(s.Charge, 2);
            Number(s.Asleep ? 1 : 0, 0);
            Number(Liters(s.Bucket), 2);
            Number(Liters(s.Sample), 2);
            Number(Liters(s.Delivered), 2);
            Number(s.Distance, 2);
            text.Append(',').Append(s.Mission).Append('\n');
        }

        static double Degrees(double slope) => ExactMath.Asin(slope / Math.Sqrt(1 + slope * slope)) * (180 / Math.PI);
        public static double Liters(long steps) => steps * SoilLayer.VolumeStep * 1000;

        // Built from whole numbers, because platforms round decimals differently when they print them.
        void Number(double value, int digits)
        {
            long scale = 1;
            for (int i = 0; i < digits; i++)
                scale *= 10;
            long whole = (long)Math.Floor(Math.Abs(value) * scale + 0.5);
            text.Append(',');
            if (value < 0 && whole > 0)
                text.Append('-');
            text.Append(whole / scale);
            if (digits > 0)
                text.Append('.').Append((whole % scale).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0'));
        }

        public string Csv => text.ToString();
    }
}
