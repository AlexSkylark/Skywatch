using System;
using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-body-profile, with invented bodies.</summary>
    public class BodyProfileTests
    {
        private static BodyProfile Profile(bool solid = true, int? digit = 5, bool atmosphere = false, bool ocean = false,
            bool star = false, Terrain terrain = null) =>
            new BodyProfile(star, solid, digit, atmosphere, ocean, terrain);

        [Theory]
        [InlineData(1.0, 5)]
        [InlineData(2.0, 6)]
        [InlineData(0.5, 4)]
        [InlineData(0.3, 3)]
        [InlineData(10.0, 8)]
        [InlineData(1000.0, 9)]
        [InlineData(0.0001, 0)]
        public void The_size_digit_follows_a_log2_scale_around_the_home_world(double ratio, int digit)
        {
            Assert.Equal(digit, BodyProfile.Digit(600000 * ratio, 600000));
        }

        [Theory]
        [InlineData(100.0, 0.0)]
        [InlineData(0.0, 100.0)]
        [InlineData(100.0, double.NaN)]
        public void A_missing_radius_gives_no_digit(double radius, double home)
        {
            Assert.Null(BodyProfile.Digit(radius, home));
            Assert.Equal("R", Profile(digit: BodyProfile.Digit(radius, home)).Code);
        }

        [Fact]
        public void The_code_has_letter_digit_and_suffixes_in_order()
        {
            Assert.Equal("R5ao", Profile(atmosphere: true, ocean: true).Code);
            Assert.Equal("G8a", Profile(solid: false, digit: 8, atmosphere: true).Code);
            Assert.Equal("R2o", Profile(digit: 2, ocean: true).Code);
            Assert.Equal("", Profile(star: true).Code);
            Assert.Equal("", Profile(star: true).Translation("Rhode"));
        }

        [Fact]
        public void The_translation_reads_the_code_with_the_home_worlds_name()
        {
            Assert.Equal("rocky, about a quarter of Rhode's radius, no atmosphere",
                Profile(digit: 3).Translation("Rhode"));
            Assert.Equal("gaseous, about 8 times Rhode's radius, with an atmosphere",
                Profile(solid: false, digit: 8, atmosphere: true).Translation("Rhode"));
            Assert.Equal("rocky, about the size of Rhode, with an atmosphere and an ocean",
                Profile(atmosphere: true, ocean: true).Translation("Rhode"));
            for (var digit = 0; digit <= 9; digit++)
                Assert.Contains("Rhode", BodyProfile.SizeWords(digit, "Rhode"));
        }

        private static KeyValuePair<string, double> Sample(string name, double weight) =>
            new KeyValuePair<string, double>(name, weight);

        [Fact]
        public void The_prominent_terrain_has_the_largest_weighted_share_rounded_to_five()
        {
            var terrain = BodyProfile.Prominent(new[] { "Plains", "Highlands" },
                new[] { Sample("Plains", 1), Sample("Highlands", 0.9), Sample("Highlands", 0.5), Sample("Elsewhere", 9) });

            Assert.Equal("Highlands", terrain.Name);
            Assert.Equal(60, terrain.SharePercent); // 1.4 of 2.4 = 58.3%
        }

        [Fact]
        public void A_tie_goes_to_the_first_biome_of_the_list_and_the_share_is_at_least_five()
        {
            var tie = BodyProfile.Prominent(new[] { "Plains", "Highlands" },
                new[] { Sample("Highlands", 1), Sample("Plains", 1) });
            Assert.Equal("Plains", tie.Name);

            var many = Enumerable.Range(0, 60).Select(i => "B" + i).ToList();
            var thin = BodyProfile.Prominent(many, many.Select(n => Sample(n, 1)));
            Assert.Equal(5, thin.SharePercent);
        }

        [Fact]
        public void No_samples_means_no_terrain_and_a_gaseous_body_never_has_one()
        {
            Assert.Null(BodyProfile.Prominent(new[] { "Plains" }, new KeyValuePair<string, double>[0]));
            Assert.Null(BodyProfile.Prominent(null, null));
            Assert.Null(Profile(solid: false, terrain: new Terrain("Bands", 50)).Terrain);
        }

        [Fact]
        public void The_grid_weights_cells_by_area()
        {
            var points = BodyProfile.Grid(36, 72).ToList();

            Assert.Equal(36 * 72, points.Count);
            Assert.All(points, p => Assert.InRange(p.Latitude, -Math.PI / 2, Math.PI / 2));
            Assert.All(points, p => Assert.InRange(p.Longitude, -Math.PI, Math.PI));
            // Half of a sphere's area lies within 30 degrees of the equator.
            var tropics = points.Where(p => Math.Abs(p.Latitude) < Math.PI / 6).Sum(p => p.Weight);
            Assert.Equal(0.5, tropics / points.Sum(p => p.Weight), 2);
        }

        [Fact]
        public void Only_surveyed_and_characterized_bodies_show_a_profile()
        {
            Assert.False(BodyProfile.Shows(DiscoveryState.Unknown));
            Assert.False(BodyProfile.Shows(DiscoveryState.Resolved));
            Assert.True(BodyProfile.Shows(DiscoveryState.Surveyed));
            Assert.True(BodyProfile.Shows(DiscoveryState.Characterized));
        }
    }
}
