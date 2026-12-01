using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class SystemReachTests
    {
        private const double Theta0 = 10;

        private static BodyDescriptor Star(string name) => new BodyDescriptor(name, null, false, true, 261600000, 0, true);

        private static BodyDescriptor Body(string name, string parent, double radius, double sma, bool home = false) =>
            new BodyDescriptor(name, parent, home, false, radius, sma);

        /// <summary>The stock numbers of the system's faintest moon, next to invented names.</summary>
        private static List<BodyDescriptor> StockLike() => new List<BodyDescriptor>
        {
            Star("Sun"),
            Body("Kerbin", "Sun", 600000, 13599840256, home: true),
            Body("Mun", "Kerbin", 200000, 12000000),
            Body("Jool", "Sun", 6000000, 68773560320),
            Body("Pol", "Jool", 44000, 179890000),
        };

        [Fact]
        public void Reach_is_the_faintest_body_at_its_closest_plus_headroom_up_to_a_whole_magnitude()
        {
            var result = SystemReach.Derive(StockLike(), Theta0);

            Assert.Equal("Pol", result.FaintestBody);
            Assert.InRange(result.Magnitude, 12.4, 12.5);
            Assert.Equal(13, result.Reach);
        }

        [Fact]
        public void A_farther_smaller_body_raises_the_reach()
        {
            var bodies = StockLike();
            bodies.Add(Body("Vorn", "Sun", 100000, 400000000000));

            var result = SystemReach.Derive(bodies, Theta0);

            Assert.Equal("Vorn", result.FaintestBody);
            Assert.True(result.Reach >= result.Magnitude + SystemReach.Headroom);
            Assert.True(result.Reach > 13);
        }

        [Fact]
        public void A_system_scaled_as_a_whole_gives_the_same_reach()
        {
            var scaled = new List<BodyDescriptor>();
            foreach (var b in StockLike())
                scaled.Add(new BodyDescriptor(b.Name, b.ParentName, b.IsHomeWorld, b.IsRoot, b.Radius * 10,
                    b.SemiMajorAxis * 10, b.IsStar));

            Assert.Equal(SystemReach.Derive(StockLike(), Theta0).Magnitude, SystemReach.Derive(scaled, Theta0).Magnitude);
        }

        [Fact]
        public void Ignored_bodies_stars_and_unusable_data_do_not_count()
        {
            var bodies = StockLike();
            bodies.Add(Body("Point", "Sun", 10, 400000000000));
            bodies.Add(new BodyDescriptor("Ember", "Sun", false, false, 100, 900000000000, true));
            bodies.Add(Body("Blank", "Sun", 0, 400000000000));
            bodies.Add(Body("Twin", "Sun", 1000, 13599840256));

            var result = SystemReach.Derive(bodies, Theta0, new HashSet<string> { "Point" });

            Assert.Equal("Pol", result.FaintestBody);
        }

        [Fact]
        public void A_home_that_is_a_moon_measures_its_planet_and_the_other_moons_from_where_it_is()
        {
            var bodies = new List<BodyDescriptor>
            {
                Star("Hearth"),
                Body("Giant", "Hearth", 6000000, 50000000000),
                Body("Home", "Giant", 600000, 60000000, home: true),
                Body("Sibling", "Giant", 1000, 90000000),
            };

            var result = SystemReach.Derive(bodies, Theta0);

            Assert.Equal("Sibling", result.FaintestBody);
            Assert.Equal(Magnitude.Rounded(Magnitude.Apparent(1000, 30000000, 50000000000, 50000000000, Theta0)),
                result.Magnitude);
        }

        [Fact]
        public void No_home_or_nothing_to_measure_gives_nothing()
        {
            Assert.Null(SystemReach.Derive(null, Theta0));
            Assert.Null(SystemReach.Derive(new List<BodyDescriptor> { Star("Sun") }, Theta0));
            Assert.Null(SystemReach.Derive(new List<BodyDescriptor>
            {
                Star("Sun"),
                Body("Kerbin", "Sun", 600000, 13599840256, home: true),
            }, Theta0));
        }

        [Fact]
        public void The_default_top_level_takes_the_system_reach_and_the_others_keep_theirs()
        {
            var defaults = SkywatchSettings.Defaults;
            Assert.True(defaults.Level(3).AutoReach);
            Assert.Equal(13, defaults.Level(3).Reach);

            var resolved = defaults.ResolveReach(22);

            Assert.Equal(new[] { 1.0, 6.0, 22.0 },
                new[] { resolved.Level(1).Reach, resolved.Level(2).Reach, resolved.Level(3).Reach });
            Assert.Equal(13, defaults.Level(3).Reach);
            Assert.Equal(defaults.Level(3).Speed, resolved.Level(3).Speed);
            Assert.Equal(defaults.ObserveCost, resolved.ObserveCost);
        }

        [Fact]
        public void A_system_reach_below_the_level_before_never_lowers_the_top_level()
        {
            Assert.Equal(6, SkywatchSettings.Defaults.ResolveReach(3).Level(3).Reach);
            Assert.Equal(13, SkywatchSettings.Defaults.ResolveReach(null).Level(3).Reach);
        }

        [Fact]
        public void A_number_in_the_settings_is_kept_and_auto_is_read()
        {
            var warnings = new List<string>();
            var levels = new List<DataNode>
            {
                new DataNode("LEVEL").Add("reach", "1").Add("speed", "1").Add("capacity", "1")
                    .Add("surveyCost", "0").Add("model", "placeholder").Add("modelScale", "1"),
                new DataNode("LEVEL").Add("reach", "AUTO").Add("speed", "1").Add("capacity", "1")
                    .Add("surveyCost", "0").Add("upgradeFunds", "0").Add("upgradeScience", "0")
                    .Add("model", "placeholder").Add("modelScale", "1"),
                new DataNode("LEVEL").Add("reach", "9").Add("speed", "1").Add("capacity", "1")
                    .Add("surveyCost", "0").Add("upgradeFunds", "0").Add("upgradeScience", "0")
                    .Add("model", "placeholder").Add("modelScale", "1"),
            };

            var resolved = SkywatchSettings.Load(null, warnings, levels).ResolveReach(20);

            Assert.Empty(warnings);
            Assert.True(resolved.Level(2).AutoReach);
            Assert.Equal(20, resolved.Level(2).Reach);
            Assert.False(resolved.Level(3).AutoReach);
            Assert.Equal(9, resolved.Level(3).Reach);
        }
    }
}
