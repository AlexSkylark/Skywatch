using System;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-observe-study, tests 11-13, with an invented system.</summary>
    public class ClosestApproachTests
    {
        private const double TwoPi = 2 * Math.PI;

        private static OrbitMotion Circle(double period, double start, bool retrograde = false) =>
            new OrbitMotion(period, retrograde, t => start + (retrograde ? -1 : 1) * TwoPi * t / period);

        private static double Gap(OrbitMotion a, OrbitMotion b, double t)
        {
            var d = (b.LongitudeAt(t) - a.LongitudeAt(t)) % TwoPi;
            if (d < 0) d += TwoPi;
            return Math.Min(d, TwoPi - d);
        }

        [Fact]
        public void An_outer_target_is_closest_at_the_next_opposition()
        {
            // The outer body is a quarter turn ahead; the observer gains 1/100 − 1/200 turn per second.
            var observer = Circle(100, 0);
            var target = Circle(200, Math.PI / 2);

            var delay = ClosestApproach.AlignmentDelay(observer, target, 0);

            Assert.Equal(50, delay.Value, 6);
            Assert.True(Gap(observer, target, delay.Value) < 1e-6);
        }

        [Fact]
        public void An_inner_target_is_closest_at_the_next_inferior_conjunction()
        {
            var observer = Circle(200, Math.PI / 2);
            var target = Circle(100, 0);

            Assert.Equal(50, ClosestApproach.AlignmentDelay(observer, target, 0).Value, 6);
        }

        [Fact]
        public void Aligned_bodies_have_no_delay_and_a_retrograde_target_meets_sooner()
        {
            Assert.Equal(0, ClosestApproach.AlignmentDelay(Circle(100, 1), Circle(200, 1), 0).Value, 9);

            var observer = Circle(100, 0);
            var target = Circle(200, Math.PI / 2, retrograde: true);
            var delay = ClosestApproach.AlignmentDelay(observer, target, 0).Value;
            Assert.Equal(0.25 / (1.0 / 100 + 1.0 / 200), delay, 6);
            Assert.True(Gap(observer, target, delay) < 1e-6);
        }

        [Fact]
        public void An_eccentric_orbit_is_corrected_with_the_real_longitudes()
        {
            var observer = Circle(100, 0);
            // Mean motion of period 400, with a swing around it like an eccentric orbit's.
            var target = new OrbitMotion(400, false, t => 2 + TwoPi * t / 400 + 0.3 * Math.Sin(TwoPi * t / 400));

            var delay = ClosestApproach.AlignmentDelay(observer, target, 0).Value;

            Assert.True(delay >= 0);
            Assert.True(Gap(observer, target, delay) < 1e-5);
        }

        [Theory]
        [InlineData(100.0)]
        [InlineData(0.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void Equal_or_unusable_periods_give_no_prediction(double period)
        {
            Assert.Null(ClosestApproach.AlignmentDelay(Circle(100, 0), Circle(period, 1), 0));
            if (period != 100)
            {
                Assert.Null(ClosestApproach.AlignmentDelay(Circle(period, 1), Circle(100, 0), 0));
                Assert.Null(ClosestApproach.PeriapsisDelay(5, period));
            }
        }

        [Fact]
        public void The_next_periapsis_follows_the_time_since_the_last_one()
        {
            Assert.Equal(70, ClosestApproach.PeriapsisDelay(30, 100).Value);
            Assert.Equal(30, ClosestApproach.PeriapsisDelay(-30, 100).Value);
            Assert.Equal(0, ClosestApproach.PeriapsisDelay(0, 100).Value);
        }

        private static readonly BodyHierarchy Hierarchy = new BodyHierarchy(new[]
        {
            new BodyDescriptor("Ciro", null, false, true),
            new BodyDescriptor("Giant", "Ciro", false, false),
            new BodyDescriptor("Rhode", "Giant", true, false),
            new BodyDescriptor("Pico", "Rhode", false, false),
            new BodyDescriptor("Sister", "Giant", false, false),
            new BodyDescriptor("Vesta", "Ciro", false, false),
            new BodyDescriptor("Luma", "Vesta", false, false),
        });

        [Theory]
        [InlineData("Vesta", ApproachKind.Alignment, "Giant", "Vesta")]
        [InlineData("Luma", ApproachKind.Alignment, "Giant", "Vesta")] // a moon elsewhere follows its planet
        [InlineData("Sister", ApproachKind.Alignment, "Rhode", "Sister")]
        [InlineData("Pico", ApproachKind.Periapsis, null, "Pico")] // the observer's own moon
        [InlineData("Giant", ApproachKind.Periapsis, null, "Rhode")] // seen from a home world that is a moon
        [InlineData("Ciro", ApproachKind.Periapsis, null, "Giant")]
        [InlineData("Rhode", ApproachKind.None, null, null)] // the observer
        [InlineData("Nowhere", ApproachKind.None, null, null)]
        public void The_case_follows_the_lowest_common_ancestor(string target, ApproachKind kind, string observerSide,
            string targetSide)
        {
            var chosen = ClosestApproach.Select(Hierarchy, "Rhode", target);

            Assert.Equal(kind, chosen.Kind);
            Assert.Equal(observerSide, chosen.ObserverSide);
            Assert.Equal(targetSide, chosen.TargetSide);
        }

        [Fact]
        public void Best_is_shown_when_clearly_brighter_and_not_now()
        {
            const double day = 100;
            var best = ClosestApproach.Describe(2, 1.5, 4500, day).Value;
            Assert.True(best.ShowsBest);
            Assert.Equal(45, best.Days);
            Assert.True(best.WithinReach(1.5));
            Assert.False(best.WithinReach(1.4));

            Assert.False(ClosestApproach.Describe(2, 1.6, 4500, day).Value.ShowsBest);
            Assert.False(ClosestApproach.Describe(2, 0, 99, day).Value.ShowsBest);
            Assert.Equal(1, ClosestApproach.Describe(2, 0, 100, day).Value.Days);
            Assert.Null(ClosestApproach.Describe(null, 0, 100, day));
            Assert.Null(ClosestApproach.Describe(2, null, 100, day));
            Assert.Null(ClosestApproach.Describe(2, 0, null, day));
        }
    }
}
