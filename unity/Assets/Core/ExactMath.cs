using System;

namespace Shackleton.Core
{
    /// <summary>
    /// Sine, cosine, exponential and power from plain arithmetic. The versions in System.Math may
    /// round differently on each platform, which would break replays. Good to about 1e-14.
    /// </summary>
    public static class ExactMath
    {
        const double Ln2 = 0.693147180559945309;

        /// <summary>Sine and cosine of an angle between -2 and 2 radians.</summary>
        public static void SinCos(double x, out double sin, out double cos)
        {
            double x2 = x * x, s = 1, c = 1;
            for (int k = 11; k > 0; k--)
            {
                s = 1 - x2 / ((2 * k) * (2 * k + 1)) * s;
                c = 1 - x2 / ((2 * k - 1) * (2 * k)) * c;
            }
            sin = x * s;
            cos = c;
        }

        public static double Exp(double x)
        {
            if (x < -700)
                return 0;
            double whole = Math.Floor(x / Ln2 + 0.5), rest = x - whole * Ln2, sum = 1;
            for (int k = 14; k > 0; k--)
                sum = 1 + rest / k * sum;
            return sum * BitConverter.Int64BitsToDouble((long)(whole + 1023) << 52);
        }

        public static double Log(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(x);
            int power = (int)(bits >> 52) - 1023;
            double part = BitConverter.Int64BitsToDouble((bits & 0xFFFFFFFFFFFFFL) | (1023L << 52));
            if (part > 1.41421356)
            {
                part /= 2;
                power++;
            }
            double z = (part - 1) / (part + 1), z2 = z * z, sum = 0;
            for (int k = 21; k > 0; k -= 2)
                sum = sum * z2 + 1.0 / k;
            return 2 * z * sum + power * Ln2;
        }

        /// <summary>Angle in radians whose sine is x, for x from -1 to 1.</summary>
        public static double Asin(double x)
        {
            // Halve the angle until the series for the arctangent converges fast.
            double t = x / (1 + Math.Sqrt(1 - x * x));
            t /= 1 + Math.Sqrt(1 + t * t);
            t /= 1 + Math.Sqrt(1 + t * t);
            double t2 = t * t, sum = 0;
            for (int k = 25; k > 0; k -= 2)
                sum = 1.0 / k - sum * t2;
            return 8 * t * sum;
        }

        /// <summary>A positive number, or zero, to a power.</summary>
        public static double Pow(double x, double n) => x <= 0 ? 0 : n == 1 ? x : Exp(n * Log(x));
    }
}
