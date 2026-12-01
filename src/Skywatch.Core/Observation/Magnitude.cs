using System;
using Skywatch.Core.Settings;

namespace Skywatch.Core.Observation
{
    /// <summary>
    /// The observation model (docs/roadmap.md, "Discovery loop"): a body's apparent magnitude seen by an observer at one
    /// moment, and the survey chance against an instrument's reach. Higher magnitude = fainter. Ratios only, so a
    /// planet pack rescaled ×2.5 or ×10 gives the same magnitudes as stock. Not modelled: albedo, phase, star luminosity.
    /// </summary>
    public static class Magnitude
    {
        /// <summary>Decimal places of a magnitude, in the rules and on screen.</summary>
        public const int Decimals = 2;

        private const double RadiansPerArcsecond = Math.PI / (180.0 * 3600.0);

        /// <summary>
        /// <c>m = −2.5·log10((θ/θ0)²·(a/d)²)</c> with θ = radius / observer distance, d = distance to its star,
        /// a = the home planet's orbit radius. Returns <see cref="double.NegativeInfinity"/> (maximally bright) when the
        /// observer is not outside the body, and null when an input is missing or not a positive finite number (the body
        /// then counts as not within reach). Stars have no magnitude: callers treat them as always within reach.
        /// </summary>
        public static double? Apparent(double radius, double observerDistance, double starDistance,
            double homeOrbitRadius, double theta0Arcseconds)
        {
            if (!IsPositive(radius) || !IsPositive(observerDistance) || !IsPositive(starDistance) ||
                !IsPositive(homeOrbitRadius) || !IsPositive(theta0Arcseconds))
                return null;
            if (observerDistance <= radius) return double.NegativeInfinity;

            var theta = radius / observerDistance;
            var theta0 = theta0Arcseconds * RadiansPerArcsecond;
            var sizeRatio = theta / theta0;
            var lightRatio = homeOrbitRadius / starDistance;
            return -2.5 * Math.Log10(sizeRatio * sizeRatio * lightRatio * lightRatio);
        }

        /// <summary>
        /// The magnitude as the rules and the screens use it, so that a body never reads as within reach while the
        /// rules say otherwise. Callers of <see cref="Apparent"/> round their result with this.
        /// </summary>
        public static double? Rounded(double? magnitude) =>
            magnitude.HasValue ? Math.Round(magnitude.Value, Decimals, MidpointRounding.AwayFromZero) : (double?)null;

        /// <summary>Margin M = reach − magnitude; within reach when M ≥ 0.</summary>
        public static double Margin(double reach, double magnitude) => reach - magnitude;

        /// <summary>
        /// Survey chance of a target within reach: <c>chanceAtLimit + slope·(M + bonus)</c>, capped. A target beyond
        /// reach (M &lt; 0) has chance 0 whatever the bonus: the reach is a hard maximum.
        /// </summary>
        public static double SurveyChance(double margin, double bonus, SkywatchSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (double.IsNaN(margin) || margin < 0) return 0;
            if (double.IsPositiveInfinity(margin)) return settings.ChanceCap;
            var chance = settings.ChanceAtLimit + settings.ChanceSlope * (margin + Math.Max(0, bonus));
            return Math.Min(settings.ChanceCap, Math.Max(0, chance));
        }

        private static bool IsPositive(double value) => value > 0 && !double.IsInfinity(value);
    }
}
