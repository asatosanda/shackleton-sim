using System;

namespace Shackleton.Core
{
    /// <summary>Force to push a flat blade through soil, from McKyes' earthmoving equation.</summary>
    public sealed class Blade
    {
        readonly double weightTerm, linearTerm, width;

        /// <param name="failure">Angle of the sliding soil wedge. Zero finds the easiest one.</param>
        public Blade(double width, double gravity, double density, double cohesion, double adhesion,
                     double friction, double toolFriction, double rake, double failure = 0)
        {
            this.width = width;
            if (failure == 0)
            {
                double least = double.MaxValue;
                for (int i = 100; i < 700; i++)
                {
                    double angle = i / 1000.0;
                    if (angle * 2 + friction * 2 > 3.0)
                        break;
                    double n = Weight(angle, friction, toolFriction, rake);
                    if (n < least)
                    {
                        least = n;
                        failure = angle;
                    }
                }
            }
            double d = Denominator(failure, friction, toolFriction, rake);
            double cotSum = Cot(failure + friction);
            ExactMath.SinCos(rake + toolFriction, out double sin, out _);
            weightTerm = density * gravity * Weight(failure, friction, toolFriction, rake) * sin;
            linearTerm = (cohesion * (1 + Cot(failure) * cotSum) + adhesion * (1 - Cot(rake) * cotSum)) / d * sin;
        }

        /// <summary>Horizontal force in newtons at a cutting depth in meters.</summary>
        public double Force(double depth) =>
            depth <= 0 ? 0 : width * (weightTerm * depth * depth + linearTerm * depth);

        static double Weight(double failure, double friction, double toolFriction, double rake) =>
            (Cot(rake) + Cot(failure)) / (2 * Denominator(failure, friction, toolFriction, rake));

        static double Denominator(double failure, double friction, double toolFriction, double rake)
        {
            ExactMath.SinCos(rake + toolFriction, out double sin, out double cos);
            return cos + sin * Cot(failure + friction);
        }

        static double Cot(double angle)
        {
            ExactMath.SinCos(angle, out double sin, out double cos);
            return cos / sin;
        }
    }
}
