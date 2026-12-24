using System;

namespace Shackleton.Core
{
    /// <summary>
    /// Hapke's reflectance model for airless soil, with the opposition surge and rough-surface
    /// shading. Regolith.cginc holds the same model for the graphics card.
    /// See docs/design/soil-reflectance.md.
    /// </summary>
    public static class Hapke
    {
        // Visible-light averages from Sato et al. (2014), as given by a published lunar simulator.
        public const double W = 0.3257;          // Single-scattering albedo.
        public const double B = 0.23955;         // Shape of the particle phase function.
        public const double C = 0.30452;         // Balance of backward and forward scattering.
        public const double Surge = 1.80238;     // Strength of the opposition surge.
        public const double SurgeWidth = 0.07145;
        public const double Roughness = 23.4 * Math.PI / 180;

        /// <summary>
        /// Brightness relative to a white matte surface facing the Sun (radiance factor, I/F).
        /// </summary>
        /// <param name="mu0">Cosine of the angle from the normal to the Sun.</param>
        /// <param name="mu">Cosine of the angle from the normal to the viewer.</param>
        /// <param name="cosPhase">Cosine of the angle between the Sun and the viewer.</param>
        public static double RadianceFactor(double mu0, double mu, double cosPhase, double roughness = Roughness)
        {
            if (mu0 <= 0 || mu <= 0)
                return 0;
            mu0 = Math.Min(mu0, 1);
            mu = Math.Min(mu, 1);
            Rough(mu0, mu, cosPhase, roughness, out double mu0e, out double mue, out double shade);
            double phase = Phase(cosPhase) * (1 + Opposition(cosPhase));
            return W / 4 * mu0e / (mu0e + mue) * (phase + H(mu0e) * H(mue) - 1) * shade;
        }

        /// <summary>Double Henyey-Greenstein phase function of single grains.</summary>
        public static double Phase(double cosPhase)
        {
            double b2 = B * B;
            return (1 + C) / 2 * (1 - b2) / Math.Pow(1 - 2 * B * cosPhase + b2, 1.5)
                 + (1 - C) / 2 * (1 - b2) / Math.Pow(1 + 2 * B * cosPhase + b2, 1.5);
        }

        public static double Opposition(double cosPhase)
        {
            double tanHalf = Math.Sqrt(Math.Max(0, 1 - cosPhase) / Math.Max(1e-9, 1 + cosPhase));
            return Surge / (1 + tanHalf / SurgeWidth);
        }

        /// <summary>Hapke's 2002 approximation for light scattered more than once.</summary>
        static double H(double x)
        {
            double gamma = Math.Sqrt(1 - W), r0 = (1 - gamma) / (1 + gamma);
            return 1 / (1 - W * x * (r0 + (1 - 2 * r0 * x) / 2 * Math.Log((1 + x) / x)));
        }

        /// <summary>Hapke's 1984 correction for unresolved slopes with a mean angle.</summary>
        static void Rough(double mu0, double mu, double cosPhase, double roughness,
                          out double mu0e, out double mue, out double shade)
        {
            if (roughness == 0)
            {
                mu0e = mu0;
                mue = mu;
                shade = 1;
                return;
            }
            double tan = Math.Tan(roughness), chi = 1 / Math.Sqrt(1 + Math.PI * tan * tan);
            double sini = Math.Sqrt(1 - mu0 * mu0), sine = Math.Sqrt(1 - mu * mu);
            double cosPsi = sini * sine < 1e-9 ? 1 : (cosPhase - mu0 * mu) / (sini * sine);
            cosPsi = Math.Max(-1, Math.Min(1, cosPsi));
            double psi = Math.Acos(cosPsi), sin2Half = (1 - cosPsi) / 2;
            double e1i = E1(mu0, sini, tan), e2i = E2(mu0, sini, tan), e1e = E1(mu, sine, tan), e2e = E2(mu, sine, tan);
            double etai = chi * (mu0 + sini * tan * e2i / (2 - e1i)), etae = chi * (mu + sine * tan * e2e / (2 - e1e));
            double f = Math.Exp(-2 * Math.Sqrt(sin2Half / Math.Max(1e-9, 1 - sin2Half)));
            double ratio;
            if (mu0 >= mu)
            {
                double under = 2 - e1e - psi / Math.PI * e1i;
                mu0e = chi * (mu0 + sini * tan * (cosPsi * e2e + sin2Half * e2i) / under);
                mue = chi * (mu + sine * tan * (e2e - sin2Half * e2i) / under);
                ratio = mu0 / etai;
            }
            else
            {
                double under = 2 - e1i - psi / Math.PI * e1e;
                mu0e = chi * (mu0 + sini * tan * (e2i - sin2Half * e2e) / under);
                mue = chi * (mu + sine * tan * (cosPsi * e2i + sin2Half * e2e) / under);
                ratio = mu / etae;
            }
            shade = mue / etae * (mu0 / etai) * chi / (1 - f + f * chi * ratio);
        }

        static double E1(double cos, double sin, double tan) =>
            sin < 1e-9 ? 0 : Math.Exp(-2 / Math.PI * cos / (sin * tan));

        static double E2(double cos, double sin, double tan)
        {
            if (sin < 1e-9)
                return 0;
            double cot = cos / (sin * tan);
            return Math.Exp(-cot * cot / Math.PI);
        }
    }
}
