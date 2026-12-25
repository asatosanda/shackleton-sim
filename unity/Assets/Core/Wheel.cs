using System;

namespace Shackleton.Core
{
    /// <summary>Soil strength in SI units. See docs/design/wheel-and-soil.md for the sources.</summary>
    public sealed class Soil
    {
        /// <summary>Bekker's pressure-sinkage constants: pressure = (Kc / width + Kphi) sinkage^N.</summary>
        public double Kc, Kphi, N;
        /// <summary>How much N grows per unit of slip, which makes a spinning wheel dig itself in.</summary>
        public double SlipSinkage;
        public double Cohesion, TanFriction;
        /// <summary>Shear distance over which the soil's grip builds up (Janosi and Hanamoto).</summary>
        public double ShearModulus;
        /// <summary>Angle of greatest pressure, as a share of the entry angle: Peak0 + Peak1 * slip.</summary>
        public double Peak0, Peak1;

        /// <summary>Lunar soil, from Apollo tests.</summary>
        public static readonly Soil Lunar = new Soil
        {
            Kc = 1400, Kphi = 820000, N = 1, SlipSinkage = 1.16, Cohesion = 170, TanFriction = 0.70020754,   // tan 35
            ShearModulus = 0.018, Peak0 = 0.5, Peak1 = -0.3
        };

        /// <summary>HIT-LSS1, the simulant in the wheel tests used for validation.</summary>
        public static readonly Soil Simulant = new Soil
        {
            Kc = 15600, Kphi = 2407400, N = 0.81, SlipSinkage = 1.16, Cohesion = 251, TanFriction = 0.62245085,   // tan 31.9
            ShearModulus = 0.011, Peak0 = 0.5, Peak1 = -0.3
        };
    }

    public readonly struct WheelForces
    {
        /// <summary>Upward force, net pull along travel, sideways force and motor torque.</summary>
        public readonly double Lift, Pull, Side, Torque;

        public WheelForces(double lift, double pull, double side, double torque)
        {
            Lift = lift;
            Pull = pull;
            Side = side;
            Torque = torque;
        }
    }

    /// <summary>
    /// A rigid wheel on soft soil: Bekker pressure, the Wong-Reece stress distribution and
    /// Janosi-Hanamoto shear, added up over the contact arc.
    /// </summary>
    public sealed class Wheel
    {
        const int Steps = 8;   // Simpson steps on each side of the pressure peak.
        const double MostEntry = 1.5, MostSkid = 0.98;

        public readonly double Radius, Width;
        /// <summary>Shearing happens around the middle of the lugs.</summary>
        readonly double shearRadius;
        readonly Soil soil;
        readonly double stiffness;

        public Wheel(double radius, double width, double lugHeight, Soil soil)
        {
            Radius = radius;
            Width = width;
            this.soil = soil;
            shearRadius = radius + lugHeight / 2;
            stiffness = soil.Kc / width + soil.Kphi;
        }

        /// <summary>
        /// Slip is (rim speed - ground speed) / the larger of the two: 0 rolling freely, 1 spinning in
        /// place, -1 locked and dragged.
        /// </summary>
        /// <param name="side">Sideways speed over the larger of rim and ground speed.</param>
        public WheelForces Forces(double entry, double slip, double side = 0)
        {
            // Ground speed over rim speed.
            double ratio = slip >= 0 ? 1 - slip : 1 / (1 + Math.Max(slip, -MostSkid));
            double exponent = soil.N + soil.SlipSinkage * Math.Abs(slip);
            double peak = entry * Math.Max(0.05, Math.Min(0.95, soil.Peak0 + soil.Peak1 * Math.Abs(slip)));
            ExactMath.SinCos(entry, out double sinEntry, out double cosEntry);
            double lift = 0, pull = 0, across = 0, torque = 0;
            for (int half = 0; half < 2; half++)
            {
                double from = half == 0 ? 0 : peak, step = (half == 0 ? peak : entry - peak) / Steps;
                for (int i = 0; i <= Steps; i++)
                {
                    double angle = from + i * step, weight = (i == 0 || i == Steps ? 1 : i % 2 == 1 ? 4 : 2) * step / 3;
                    ExactMath.SinCos(angle, out double sin, out double cos);
                    // Behind the peak, pressure falls to zero at the lowest point, mirroring the front.
                    double cosFront = cos;
                    if (half == 0)
                        ExactMath.SinCos(entry - angle / peak * (entry - peak), out _, out cosFront);
                    double pressure = stiffness * ExactMath.Pow(Radius * (cosFront - cosEntry), exponent);
                    double along = shearRadius * (entry - angle - ratio * (sinEntry - sin));
                    // Sideways slide during the time since this bit of rim touched the ground.
                    double sideways = shearRadius * (entry - angle) * side * Math.Max(1, ratio);
                    double moved = Math.Sqrt(along * along + sideways * sideways);
                    double shear = moved == 0 ? 0 : (soil.Cohesion + pressure * soil.TanFriction)
                        * (1 - ExactMath.Exp(-moved / soil.ShearModulus)) / moved * weight;
                    pressure *= weight;
                    lift += Radius * pressure * cos + shearRadius * shear * along * sin;
                    pull += shearRadius * shear * along * cos - Radius * pressure * sin;
                    across -= shearRadius * shear * sideways;
                    torque += shearRadius * shearRadius * shear * along;
                }
            }
            return new WheelForces(lift * Width, pull * Width, across * Width, torque * Width);
        }

        /// <summary>The angle at which the wheel first touches soil when it carries a load.</summary>
        public double Entry(double load, double slip, double side = 0)
        {
            if (load <= 0)
                return 1e-4;
            // False position with the Illinois correction.
            double a = 1e-4, b = MostEntry, fa = Forces(a, slip, side).Lift - load, fb = Forces(b, slip, side).Lift - load;
            if (fb <= 0)
                return b;
            if (fa >= 0)
                return a;
            for (int i = 0, last = 0; i < 60; i++)
            {
                double middle = i < 6 ? (a + b) / 2 : (a * fb - b * fa) / (fb - fa);
                double f = Forces(middle, slip, side).Lift - load;
                if (Math.Abs(f) < 1e-9 * load)
                    return middle;
                if (f > 0)
                {
                    b = middle;
                    fb = f;
                    if (last == 1)
                        fa /= 2;
                    last = 1;
                }
                else
                {
                    a = middle;
                    fa = f;
                    if (last == -1)
                        fb /= 2;
                    last = -1;
                }
            }
            return (a + b) / 2;
        }

        public double Sinkage(double entry)
        {
            ExactMath.SinCos(entry, out _, out double cos);
            return Radius * (1 - cos);
        }
    }
}
