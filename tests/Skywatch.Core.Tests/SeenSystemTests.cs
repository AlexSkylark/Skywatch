using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class SeenSystemTests
    {
        private static BodyDescriptor Root(string name) =>
            new BodyDescriptor(name, null, false, true, 2.6e8, 0, isStar: true);

        private static BodyDescriptor Point(string name, string parent, double sma) =>
            new BodyDescriptor(name, parent, false, false, 3e6, sma, isPoint: true);

        private static BodyDescriptor StarOf(string name, string parent, double radius, double sma) =>
            new BodyDescriptor(name, parent, false, false, radius, sma, isStar: true);

        private static BodyDescriptor Body(string name, string parent, double radius, double sma, bool home = false) =>
            new BodyDescriptor(name, parent, home, false, radius, sma);

        private static BodyDescriptor SeenBody(SeenSystem system, string name) =>
            system.Seen.Single(b => b.Name == name);

        private static string Parent(SeenSystem system, string name) => system.SeenHierarchy.GetParent(name);

        /// <summary>A binary star behind a point, with a planet around the pair and a moon of that planet.</summary>
        private static List<BodyDescriptor> BinaryStar() => new List<BodyDescriptor>
        {
            Root("Ciro"),
            Body("Limnus", "Ciro", 6e5, 1.4e10, home: true),
            Point("Duplex", "Ciro", 1.2e12),
            StarOf("Duplex A", "Duplex", 6e7, 1.5e9),
            StarOf("Duplex B", "Duplex", 3e7, 4.5e9),
            Body("Ambit", "Duplex", 2.5e5, 3e10),
            Body("Ambit Moon", "Ambit", 5e4, 1e7),
        };

        [Fact]
        public void Without_points_the_seen_system_is_the_real_one()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Body("Limnus", "Ciro", 6e5, 1.4e10, home: true), Body("Pell", "Limnus", 2e5, 1.2e7),
            };

            var system = new SeenSystem(bodies);

            Assert.Empty(system.Points);
            Assert.Equal(new[] { "Ciro", "Limnus", "Pell" }, system.Seen.Select(b => b.Name));
            Assert.Equal("Limnus", Parent(system, "Pell"));
            Assert.Equal(1.2e7, SeenBody(system, "Pell").SemiMajorAxis);
            Assert.False(system.Failed);
        }

        [Fact]
        public void The_stars_of_a_binary_stand_side_by_side_in_the_points_place_and_the_point_is_gone()
        {
            var system = new SeenSystem(BinaryStar());

            Assert.Equal(new[] { "Duplex" }, system.Points);
            Assert.DoesNotContain(system.Seen, b => b.Name == "Duplex");
            Assert.False(system.SeenHierarchy.Contains("Duplex"));
            Assert.Equal("Ciro", Parent(system, "Duplex A"));
            Assert.Equal("Ciro", Parent(system, "Duplex B"));
            Assert.Equal("Ciro", Parent(system, "Limnus"));
        }

        [Fact]
        public void A_planet_around_a_binary_orbits_the_largest_star_and_keeps_its_moons()
        {
            var system = new SeenSystem(BinaryStar());

            Assert.Equal("Duplex A", system.PrimaryOf("Duplex"));
            Assert.Equal("Duplex A", Parent(system, "Ambit"));
            Assert.Equal("Ambit", Parent(system, "Ambit Moon"));
        }

        [Fact]
        public void The_stars_of_a_pair_take_the_points_semi_major_axis_and_the_others_keep_their_own()
        {
            var system = new SeenSystem(BinaryStar());

            Assert.Equal(1.2e12, SeenBody(system, "Duplex A").SemiMajorAxis);
            Assert.Equal(1.2e12, SeenBody(system, "Duplex B").SemiMajorAxis);
            Assert.Equal(3e10, SeenBody(system, "Ambit").SemiMajorAxis);
            Assert.Equal(1e7, SeenBody(system, "Ambit Moon").SemiMajorAxis);
        }

        [Fact]
        public void Seen_bodies_keep_their_names_radii_and_flags_and_are_never_points()
        {
            var system = new SeenSystem(BinaryStar());

            var star = SeenBody(system, "Duplex A");
            Assert.Equal(6e7, star.Radius);
            Assert.True(star.IsStar);
            Assert.False(star.IsPoint);
            Assert.True(SeenBody(system, "Limnus").IsHomeWorld);
            Assert.True(SeenBody(system, "Ciro").IsRoot);
        }

        [Fact]
        public void A_binary_planet_makes_the_largest_body_a_planet_and_the_others_its_moons()
        {
            // Pluto-like sizes next to invented names.
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Barycenter", "Ciro", 5.9e12),
                Body("Charon", "Barycenter", 6.06e5, 1.96e7),
                Body("Pluto", "Barycenter", 1.19e6, 2.1e6),
                Body("Nix", "Barycenter", 2.3e4, 4.9e7),
                Body("Oma", "Barycenter", 9e4, 5.4e7),
            };

            var system = new SeenSystem(bodies);

            Assert.Equal("Pluto", system.PrimaryOf("Barycenter"));
            Assert.False(system.IsStarPoint("Barycenter"));
            Assert.Equal("Ciro", Parent(system, "Pluto"));
            Assert.Equal(5.9e12, SeenBody(system, "Pluto").SemiMajorAxis);
            Assert.Equal("Pluto", Parent(system, "Charon"));
            Assert.Equal("Pluto", Parent(system, "Nix"));
            Assert.Equal("Pluto", Parent(system, "Oma"));
            Assert.Equal(1.96e7, SeenBody(system, "Charon").SemiMajorAxis);
        }

        [Fact]
        public void The_only_child_of_a_point_is_its_primary_and_a_planet_of_the_parent()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Plock", "Ciro", 5e11), Body("Karen", "Plock", 1e5, 2e8),
            };

            var system = new SeenSystem(bodies);

            Assert.Equal("Karen", system.PrimaryOf("Plock"));
            Assert.Equal("Ciro", Parent(system, "Karen"));
            Assert.Equal(5e11, SeenBody(system, "Karen").SemiMajorAxis);
        }

        [Fact]
        public void A_point_orbiting_a_planet_has_a_moon_as_primary_and_the_other_children_orbit_it()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Body("Gael", "Ciro", 6e6, 6.8e10),
                Point("Gael Duo", "Gael", 4e7),
                Body("Moon A", "Gael Duo", 3e5, 2e6),
                Body("Moon B", "Gael Duo", 1e5, 4e6),
            };

            var system = new SeenSystem(bodies);

            Assert.Equal("Gael", Parent(system, "Moon A"));
            Assert.Equal(4e7, SeenBody(system, "Moon A").SemiMajorAxis);
            Assert.Equal("Moon A", Parent(system, "Moon B"));
            Assert.Equal(4e6, SeenBody(system, "Moon B").SemiMajorAxis);
        }

        [Fact]
        public void A_star_beats_a_larger_body_when_choosing_the_primary()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Duo", "Ciro", 1e12),
                Body("Wanderer", "Duo", 9e7, 1e9),
                StarOf("Ember", "Duo", 1e7, 2e9),
            };

            var system = new SeenSystem(bodies);

            Assert.Equal("Ember", system.PrimaryOf("Duo"));
            Assert.Equal("Ciro", Parent(system, "Ember"));
            Assert.Equal("Ember", Parent(system, "Wanderer"));
        }

        [Fact]
        public void Ties_in_radius_keep_body_order()
        {
            var twins = new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Duo", "Ciro", 1e12),
                Body("Brin", "Duo", 1e6, 1e9),
                Body("Arlo", "Duo", 1e6, 2e9),
            };
            Assert.Equal("Brin", new SeenSystem(twins).PrimaryOf("Duo"));

            var swapped = new List<BodyDescriptor> { twins[0], twins[1], twins[3], twins[2] };
            Assert.Equal("Arlo", new SeenSystem(swapped).PrimaryOf("Duo"));
        }

        [Fact]
        public void A_child_point_counts_as_its_own_primary_when_choosing()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Outer", "Ciro", 1e12),
                Body("Small", "Outer", 1e5, 1e9),
                Point("Inner", "Outer", 5e9),
                Body("Huge", "Inner", 8e6, 1e7),
                Body("Tiny", "Inner", 1e4, 3e7),
            };

            var system = new SeenSystem(bodies);

            Assert.Equal("Huge", system.PrimaryOf("Inner"));
            Assert.Equal("Huge", system.PrimaryOf("Outer"));
        }

        [Fact]
        public void An_empty_point_has_no_primary_and_leaves_nothing_in_the_seen_system()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Void", "Ciro", 1e12), Point("Deeper", "Void", 1e9),
            };

            var system = new SeenSystem(bodies);

            Assert.Null(system.PrimaryOf("Void"));
            Assert.Null(system.PrimaryOf("Deeper"));
            Assert.Empty(system.RealChildren("Deeper"));
            Assert.Equal(new[] { "Ciro" }, system.Seen.Select(b => b.Name));
        }

        [Fact]
        public void The_primary_of_a_planet_point_inside_a_star_point_orbits_the_star_primary_at_the_points_distance()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Pair", "Ciro", 1e12),
                StarOf("Alpha", "Pair", 6e7, 1e9),
                StarOf("Beta", "Pair", 3e7, 2e9),
                Point("Duo", "Pair", 3e10),
                Body("Big", "Duo", 4e5, 1e7),
                Body("Small", "Duo", 1e5, 2e7),
            };

            var system = new SeenSystem(bodies);

            Assert.True(system.IsStarPoint("Pair"));
            Assert.False(system.IsStarPoint("Duo"));
            Assert.Equal("Alpha", system.PrimaryOf("Pair"));
            Assert.Equal("Alpha", Parent(system, "Big"));
            Assert.Equal(3e10, SeenBody(system, "Big").SemiMajorAxis);
            Assert.Equal("Big", Parent(system, "Small"));
            Assert.Equal(2e7, SeenBody(system, "Small").SemiMajorAxis);
        }

        [Fact]
        public void Nested_planet_points_with_the_same_primary_defer_to_the_outer_point()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Outer", "Ciro", 5e11),
                Body("Lone", "Outer", 1e5, 3e9),
                Point("Inner", "Outer", 2e9),
                Body("Big", "Inner", 8e5, 1e7),
                Body("Small", "Inner", 1e5, 2e7),
            };

            var system = new SeenSystem(bodies);

            Assert.Equal("Big", system.PrimaryOf("Outer"));
            Assert.Equal("Ciro", Parent(system, "Big"));
            Assert.Equal(5e11, SeenBody(system, "Big").SemiMajorAxis);
            Assert.Equal("Big", Parent(system, "Small"));
            Assert.Equal("Big", Parent(system, "Lone"));
            Assert.Equal(3e9, SeenBody(system, "Lone").SemiMajorAxis);
        }

        [Fact]
        public void The_stars_of_nested_star_points_all_stand_in_the_outermost_points_place()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Outer", "Ciro", 2e12),
                StarOf("Alpha", "Outer", 6e7, 5e10),
                Point("Inner", "Outer", 4e9),
                StarOf("Beta", "Inner", 4e7, 1e9),
                StarOf("Gamma", "Inner", 2e7, 2e9),
                Body("Orbiter", "Inner", 1e5, 5e9),
            };

            var system = new SeenSystem(bodies);

            foreach (var star in new[] { "Alpha", "Beta", "Gamma" })
            {
                Assert.Equal("Ciro", Parent(system, star));
                Assert.Equal(2e12, SeenBody(system, star).SemiMajorAxis);
            }
            Assert.Equal("Beta", system.PrimaryOf("Inner"));
            Assert.Equal("Beta", Parent(system, "Orbiter"));
            Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, system.StarGroup("Gamma"));
            Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, system.StarGroup("Alpha"));
        }

        [Fact]
        public void The_star_group_is_empty_for_a_star_that_is_not_in_a_star_point()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), StarOf("Lone", "Ciro", 5e7, 1e12), Body("Limnus", "Ciro", 6e5, 1e10, home: true),
            };

            var system = new SeenSystem(bodies);

            Assert.Empty(system.StarGroup("Lone"));
            Assert.Empty(system.StarGroup("Ciro"));
            Assert.Empty(system.StarGroup("Limnus"));
            Assert.Empty(system.StarGroup("Nobody"));
            Assert.Empty(system.StarGroup(null));
        }

        [Fact]
        public void The_root_and_the_home_world_are_never_points_even_if_flagged()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true, 2.6e8, 0, isStar: true, isPoint: true),
                new BodyDescriptor("Limnus", "Ciro", true, false, 6e5, 1e10, isPoint: true),
                Body("Pell", "Limnus", 2e5, 1e7),
            };

            var system = new SeenSystem(bodies);

            Assert.Empty(system.Points);
            Assert.Equal(3, system.Seen.Count);
            Assert.Equal("Limnus", Parent(system, "Pell"));
        }

        [Fact]
        public void A_point_with_no_parent_in_the_system_is_a_root_not_a_point()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Orphan", "Missing", 1e9), Body("Kid", "Orphan", 1e5, 1e6),
            };

            var system = new SeenSystem(bodies);

            Assert.Empty(system.Points);
            Assert.Equal(3, system.Seen.Count);
            Assert.Null(Parent(system, "Orphan"));
            Assert.Equal("Orphan", Parent(system, "Kid"));
        }

        [Fact]
        public void The_same_system_in_a_different_input_order_gives_the_same_seen_parents()
        {
            var bodies = BinaryStar();
            var expected = bodies.Where(b => b.Name != "Duplex")
                .ToDictionary(b => b.Name, b => new KeyValuePair<string, double>(
                    Parent(new SeenSystem(bodies), b.Name), SeenBody(new SeenSystem(bodies), b.Name).SemiMajorAxis));

            for (var rotation = 1; rotation < bodies.Count; rotation++)
            {
                var shuffled = bodies.Skip(rotation).Concat(bodies.Take(rotation)).ToList();
                var system = new SeenSystem(shuffled);
                foreach (var pair in expected)
                {
                    Assert.Equal(pair.Value.Key, Parent(system, pair.Key));
                    Assert.Equal(pair.Value.Value, SeenBody(system, pair.Key).SemiMajorAxis);
                }
            }
        }

        [Fact]
        public void Malformed_input_never_throws()
        {
            var cyclic = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("A", "B", 1e9), Point("B", "A", 1e9),
                Body("Kid", "A", 1e5, 1e6),
                null,
                Body("Kid", "Ciro", 1e5, 1e6),
                Point("Self", "Self", 1e9),
            };

            var system = new SeenSystem(cyclic);

            Assert.NotNull(system.Seen);
            Assert.NotNull(system.SeenHierarchy);
            Assert.False(system.Failed);
            Assert.NotEmpty(system.Warnings);
            Assert.NotNull(new SeenSystem(null).Seen);
        }
    }
}
