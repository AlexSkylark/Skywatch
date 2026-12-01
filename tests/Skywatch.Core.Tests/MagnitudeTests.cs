using System;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-survey-surroundings, tests 1-4 and 13.</summary>
    public class MagnitudeTests
    {
        private const double A = 1e10;                      // home orbit radius
        private static readonly double Theta0 = 10.0 * Math.PI / (180 * 3600);
        private static readonly SkywatchSettings Settings = SkywatchSettings.Defaults;

        private static double M(double radius, double observer, double star, double a = A) =>
            Magnitude.Apparent(radius, observer, star, a, 10).Value;

        [Fact]
        public void Ten_arcseconds_at_the_home_orbit_distance_is_magnitude_zero()
        {
            var observer = 1e9;
            Assert.Equal(0, M(Theta0 * observer, observer, A), 9);
        }

        [Fact]
        public void Doubling_the_angular_size_brightens_by_1_505()
        {
            var observer = 1e9;
            Assert.Equal(-2.5 * Math.Log10(4), M(2 * Theta0 * observer, observer, A), 9); // -1.505
        }

        [Fact]
        public void Doubling_the_star_distance_dims_by_1_505()
        {
            var observer = 1e9;
            Assert.Equal(2.5 * Math.Log10(4), M(Theta0 * observer, observer, 2 * A), 9); // +1.505
        }

        [Theory]
        [InlineData(6.004, 6.00)]
        [InlineData(6.005001, 6.01)]
        [InlineData(-1.505149, -1.51)]
        [InlineData(double.NegativeInfinity, double.NegativeInfinity)]
        public void The_rules_and_screens_use_two_decimals(double exact, double expected)
        {
            Assert.Equal(expected, Magnitude.Rounded(exact));
        }

        [Fact]
        public void No_magnitude_stays_none()
        {
            Assert.Null(Magnitude.Rounded(null));
        }

        [Fact]
        public void Observer_inside_the_body_counts_as_maximally_bright()
        {
            Assert.Equal(double.NegativeInfinity, M(1000, 500, A));
            Assert.Equal(double.NegativeInfinity, M(1000, 1000, A));
        }

        [Theory]
        [InlineData(0, 1e6, 1e10, 1e10)]
        [InlineData(-5, 1e6, 1e10, 1e10)]
        [InlineData(double.NaN, 1e6, 1e10, 1e10)]
        [InlineData(1000, 0, 1e10, 1e10)]
        [InlineData(1000, 1e6, double.NaN, 1e10)]
        [InlineData(1000, 1e6, 1e10, 0)]
        [InlineData(1000, double.PositiveInfinity, 1e10, 1e10)]
        public void Invalid_inputs_give_no_magnitude_and_no_exception(double radius, double observer, double star, double a)
        {
            Assert.Null(Magnitude.Apparent(radius, observer, star, a, 10));
        }

        [Fact]
        public void A_system_scaled_by_ten_gives_the_same_magnitude()
        {
            var original = M(60000, 4.7e7, 1.36e10, 1.36e10);
            var scaled = M(600000, 4.7e8, 1.36e11, 1.36e11);
            Assert.Equal(original, scaled, 9);
        }

        [Fact]
        public void Chance_follows_the_margin_and_caps()
        {
            Assert.Equal(0.5, Magnitude.SurveyChance(0, 0, Settings), 9);
            Assert.Equal(0.95, Magnitude.SurveyChance(2, 0, Settings), 9);
            Assert.Equal(0.95, Magnitude.SurveyChance(5, 0, Settings), 9);
            Assert.Equal(0.8375, Magnitude.SurveyChance(0, 1.5, Settings), 9);
            Assert.Equal(0.95, Magnitude.SurveyChance(double.PositiveInfinity, 0, Settings), 9);
        }

        [Fact]
        public void Chance_is_monotonic_in_the_margin()
        {
            var previous = -1.0;
            for (var m = 0.0; m <= 5; m += 0.25)
            {
                var chance = Magnitude.SurveyChance(m, 0, Settings);
                Assert.True(chance >= previous);
                previous = chance;
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1.5)]
        [InlineData(100)]
        public void Reach_is_a_hard_maximum_whatever_the_bonus(double bonus)
        {
            Assert.Equal(0, Magnitude.SurveyChance(-0.01, bonus, Settings));
            Assert.Equal(0, Magnitude.SurveyChance(double.NaN, bonus, Settings));
        }

        [Fact]
        public void A_Minmus_shaped_home_moon_at_level_1_gets_95_percent()
        {
            // Invented moon with stock-Minmus-like ratios: radius 60 km, 47,000 km from a home planet
            // that orbits its star at 13,600,000 km. Observer at the home planet's centre.
            var magnitude = M(60000, 4.7e7, 1.36e10, 1.36e10);
            var margin = Magnitude.Margin(Settings.Level(1).Reach, magnitude);

            Assert.True(margin > 7, $"margin {margin}");
            Assert.Equal(0.95, Magnitude.SurveyChance(margin, Settings.MoonBonus, Settings), 9);
        }
    }
}
