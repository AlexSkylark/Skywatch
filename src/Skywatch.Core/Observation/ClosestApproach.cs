using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Observation
{
    public enum ApproachKind
    {
        /// <summary>Nothing to predict (the observer itself, no common ancestor).</summary>
        None = 0,

        /// <summary>Next alignment of two bodies seen from their common ancestor.</summary>
        Alignment = 1,

        /// <summary>Next periapsis of the one body whose orbit changes the distance.</summary>
        Periapsis = 2,
    }

    /// <summary>Which orbits decide the distance between an observer and a target.</summary>
    public readonly struct ApproachCase
    {
        public ApproachCase(ApproachKind kind, string observerSide, string targetSide)
        {
            Kind = kind;
            ObserverSide = observerSide;
            TargetSide = targetSide;
        }

        public ApproachKind Kind { get; }

        /// <summary>For an alignment, the child of the common ancestor towards the observer.</summary>
        public string ObserverSide { get; }

        /// <summary>
        /// For an alignment, the child of the common ancestor towards the target; for a periapsis, the orbiting body.
        /// </summary>
        public string TargetSide { get; }
    }

    /// <summary>An orbit as the prediction needs it: period, direction and longitude at any time (radians).</summary>
    public sealed class OrbitMotion
    {
        public OrbitMotion(double period, bool retrograde, Func<double, double> longitudeAt)
        {
            Period = period;
            Retrograde = retrograde;
            LongitudeAt = longitudeAt ?? throw new ArgumentNullException(nameof(longitudeAt));
        }

        public double Period { get; }
        public bool Retrograde { get; }

        /// <summary>Longitude around the common ancestor at a time, both bodies measured in the same plane.</summary>
        public Func<double, double> LongitudeAt { get; }

        internal bool Usable => Period > 0 && !double.IsInfinity(Period);

        internal double MeanMotion => (Retrograde ? -2 : 2) * Math.PI / Period;
    }

    /// <summary>What the window says about the next closest approach.</summary>
    public readonly struct ApproachOutlook
    {
        public ApproachOutlook(bool showsBest, double magnitude, double delay, int days)
        {
            ShowsBest = showsBest;
            Magnitude = magnitude;
            Delay = delay;
            Days = days;
        }

        /// <summary>True for "best: magnitude M in N days", false for "near its brightest".</summary>
        public bool ShowsBest { get; }

        /// <summary>Magnitude at the predicted time.</summary>
        public double Magnitude { get; }

        /// <summary>Seconds until the predicted time.</summary>
        public double Delay { get; }

        /// <summary>Whole days until then, at least 1.</summary>
        public int Days { get; }

        public bool WithinReach(double reach) => Magnitude <= reach;
    }

    /// <summary>
    /// The next time a body is closest, computed from periods and current angles (docs/specs/v0.1-observe-study.md,
    /// "Next closest approach"). The KSP layer computes the magnitude at that time from real positions.
    /// </summary>
    public static class ClosestApproach
    {
        private const double TwoPi = 2 * Math.PI;
        private const int Refinements = 8;
        private const double Brighter = 0.5;

        public static ApproachCase Select(BodyHierarchy hierarchy, string observer, string target)
        {
            var none = new ApproachCase(ApproachKind.None, null, null);
            if (hierarchy == null || observer == null || target == null || observer == target ||
                !hierarchy.Contains(observer) || !hierarchy.Contains(target))
                return none;

            var observerPath = PathFromRoot(hierarchy, observer);
            var targetPath = PathFromRoot(hierarchy, target);
            var shared = 0;
            while (shared < observerPath.Count && shared < targetPath.Count && observerPath[shared] == targetPath[shared])
                shared++;
            if (shared == 0) return none;

            if (shared == observerPath.Count)
                return new ApproachCase(ApproachKind.Periapsis, null, targetPath[shared]);
            if (shared == targetPath.Count)
                return new ApproachCase(ApproachKind.Periapsis, null, observerPath[shared]);
            return new ApproachCase(ApproachKind.Alignment, observerPath[shared], targetPath[shared]);
        }

        private static List<string> PathFromRoot(BodyHierarchy hierarchy, string body)
        {
            var path = new List<string>(hierarchy.GetAncestors(body));
            path.Reverse();
            path.Add(body);
            return path;
        }

        /// <summary>
        /// Seconds until the next time both bodies have the same longitude. The first estimate uses mean motions; it is
        /// then corrected with the longitudes at the estimated time, because eccentric orbits drift from the mean.
        /// Null if a period is unusable or the mean motions are equal.
        /// </summary>
        public static double? AlignmentDelay(OrbitMotion observer, OrbitMotion target, double now)
        {
            if (observer == null || target == null || !observer.Usable || !target.Usable) return null;
            var relative = target.MeanMotion - observer.MeanMotion;
            if (Math.Abs(relative) <= 1e-9 * Math.Abs(observer.MeanMotion)) return null;
            var synodic = TwoPi / Math.Abs(relative);

            var difference = target.LongitudeAt(now) - observer.LongitudeAt(now);
            var angle = Positive(relative > 0 ? -difference : difference);
            if (double.IsNaN(angle)) return null;
            if (angle > TwoPi - 1e-9) angle = 0;
            var delay = angle / Math.Abs(relative);

            for (var i = 0; i < Refinements; i++)
            {
                var residual = Wrapped(target.LongitudeAt(now + delay) - observer.LongitudeAt(now + delay));
                if (double.IsNaN(residual) || Math.Abs(residual) < 1e-6) break;
                delay -= residual / relative;
                if (delay < 0) delay += synodic;
            }
            return delay;
        }

        /// <summary>Seconds until the next periapsis; null if the period is unusable.</summary>
        public static double? PeriapsisDelay(double timeSincePeriapsis, double period)
        {
            if (!(period > 0) || double.IsInfinity(period) || double.IsNaN(timeSincePeriapsis) ||
                double.IsInfinity(timeSincePeriapsis))
                return null;
            var delay = -timeSincePeriapsis % period;
            return delay < 0 ? delay + period : delay;
        }

        /// <summary>Null when there is nothing to say (no magnitude now or at the predicted time).</summary>
        public static ApproachOutlook? Describe(double? magnitudeNow, double? predicted, double? delay, double daySeconds)
        {
            if (!magnitudeNow.HasValue || !predicted.HasValue || !delay.HasValue || !(daySeconds > 0) ||
                double.IsNaN(predicted.Value) || double.IsInfinity(predicted.Value) || double.IsNaN(delay.Value))
                return null;
            var showsBest = predicted.Value <= magnitudeNow.Value - Brighter && delay.Value >= daySeconds;
            var days = (int)Math.Max(1, Math.Round(delay.Value / daySeconds));
            return new ApproachOutlook(showsBest, predicted.Value, delay.Value, days);
        }

        private static double Positive(double angle)
        {
            var result = angle % TwoPi;
            return result < 0 ? result + TwoPi : result;
        }

        /// <summary>The angle in (−π, π].</summary>
        private static double Wrapped(double angle)
        {
            var result = Positive(angle);
            return result > Math.PI ? result - TwoPi : result;
        }
    }
}
