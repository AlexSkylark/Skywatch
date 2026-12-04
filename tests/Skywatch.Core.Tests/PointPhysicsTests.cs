using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// docs/specs/v0.1-points.md, "Physics stays real": distances, the light source and the home orbit keep the real
    /// hierarchy, where a point with stars is the light source of what orbits it.
    /// </summary>
    public class PointPhysicsTests
    {
        private const double Theta0 = 10;

        private static BodyDescriptor Root(string name) =>
            new BodyDescriptor(name, null, false, true, 2.6e8, 0, isStar: true);

        private static BodyDescriptor Point(string name, string parent, double sma, double radius = 3e6) =>
            new BodyDescriptor(name, parent, false, false, radius, sma, isPoint: true);

        private static BodyDescriptor StarOf(string name, string parent, double radius, double sma) =>
            new BodyDescriptor(name, parent, false, false, radius, sma, isStar: true);

        private static BodyDescriptor Body(string name, string parent, double radius, double sma, bool home = false) =>
            new BodyDescriptor(name, parent, home, false, radius, sma);

        private static List<BodyDescriptor> Binary(string homeParent = "Ciro", double homeSma = 1.4e10) =>
            new List<BodyDescriptor>
            {
                Root("Ciro"),
                Body("Limnus", homeParent, 6e5, homeSma, home: true),
                Point("Duplex", "Ciro", 1.2e12),
                StarOf("Duplex A", "Duplex", 6e7, 1.5e9),
                StarOf("Duplex B", "Duplex", 3e7, 4.5e9),
                Body("Ambit", "Duplex", 2.5e5, 3e10),
                Body("Ambit Moon", "Ambit", 5e4, 1e7),
                Body("B World", "Duplex B", 4e5, 2e8),
            };

        // ---------------- Light source ----------------

        [Fact]
        public void A_star_point_lights_what_orbits_it_from_its_own_position()
        {
            var system = new SeenSystem(Binary());

            Assert.Equal("Duplex", system.LightSourceOf("Ambit"));
            Assert.Equal("Duplex", system.LightSourceOf("Ambit Moon"));
        }

        [Fact]
        public void A_planet_of_one_star_of_the_pair_is_lit_by_that_star()
        {
            var system = new SeenSystem(Binary());

            Assert.Equal("Duplex B", system.LightSourceOf("B World"));
        }

        [Fact]
        public void A_body_of_a_planet_point_is_lit_by_the_star_above_the_point()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Duo", "Ciro", 5e12), Body("Big", "Duo", 1.2e6, 2e6), Body("Small", "Duo", 6e5, 2e7),
            });

            Assert.Equal("Ciro", system.LightSourceOf("Big"));
            Assert.Equal("Ciro", system.LightSourceOf("Small"));
        }

        [Fact]
        public void Without_points_the_light_source_is_the_nearest_star()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Body("Gael", "Ciro", 6e6, 6.8e10), Body("Pell", "Gael", 4e4, 1.8e8),
            });

            Assert.Equal("Ciro", system.LightSourceOf("Pell"));
            Assert.Equal("Ciro", system.LightSourceOf("Gael"));
            Assert.Null(system.LightSourceOf("Ciro"));
            Assert.Null(system.LightSourceOf("Nobody"));
            Assert.Null(system.LightSourceOf(null));
        }

        [Fact]
        public void The_orbit_around_the_light_is_the_body_or_the_ancestor_that_carries_it()
        {
            var system = new SeenSystem(Binary());

            Assert.Equal("Ambit", system.OrbitAroundLight("Ambit").Name);
            Assert.Equal("Ambit", system.OrbitAroundLight("Ambit Moon").Name);
            Assert.Equal("B World", system.OrbitAroundLight("B World").Name);
            Assert.Equal(3e10, system.LightOrbitRadius("Ambit Moon"));
            Assert.Equal(0, system.LightOrbitRadius("Ciro"));
        }

        // ---------------- Home orbit radius ----------------

        [Fact]
        public void A_home_world_that_is_the_primary_of_a_planet_point_uses_the_points_semi_major_axis()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Duo", "Ciro", 1.4e10), Body("Limnus", "Duo", 6e6, 1e7, home: true),
                Body("Pell", "Duo", 2e6, 2.4e7),
            });

            Assert.Equal(1.4e10, system.LightOrbitRadius("Limnus"));
        }

        [Fact]
        public void A_home_world_that_is_not_the_primary_gives_the_same_radius()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Duo", "Ciro", 1.4e10), Body("Big", "Duo", 8e6, 1e7),
                Body("Limnus", "Duo", 6e5, 2.4e7, home: true),
            });

            Assert.Equal(1.4e10, system.LightOrbitRadius("Limnus"));
        }

        [Fact]
        public void A_home_planet_that_orbits_a_star_point_uses_its_own_axis()
        {
            var system = new SeenSystem(Binary(homeParent: "Duplex A", homeSma: 8e7));

            Assert.Equal("Duplex A", system.LightSourceOf("Limnus"));
            Assert.Equal(8e7, system.LightOrbitRadius("Limnus"));
        }

        [Fact]
        public void A_home_planet_of_the_root_star_uses_its_own_axis()
        {
            var system = new SeenSystem(Binary());

            Assert.Equal(1.4e10, system.LightOrbitRadius("Limnus"));
        }

        // ---------------- Automatic reach ----------------

        [Fact]
        public void Without_points_the_reach_on_the_seen_system_equals_the_one_on_the_bodies()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Sun"),
                Body("Kerbin", "Sun", 600000, 13599840256, home: true),
                Body("Mun", "Kerbin", 200000, 12000000),
                Body("Jool", "Sun", 6000000, 68773560320),
                Body("Pol", "Jool", 44000, 179890000),
            };

            var seen = SystemReach.Derive(new SeenSystem(bodies), Theta0);
            var plain = SystemReach.Derive(bodies, Theta0);

            Assert.Equal(plain.FaintestBody, seen.FaintestBody);
            Assert.Equal(plain.Magnitude, seen.Magnitude);
        }

        [Fact]
        public void A_point_is_never_the_faintest_body()
        {
            var bodies = Binary();
            bodies.Add(Point("Speck", "Ciro", 5e12, radius: 1));

            var result = SystemReach.Derive(new SeenSystem(bodies), Theta0);

            Assert.NotNull(result);
            Assert.NotEqual("Speck", result.FaintestBody);
            Assert.NotEqual("Duplex", result.FaintestBody);
        }

        [Fact]
        public void A_circumbinary_planet_is_measured_from_the_point_so_the_reach_is_not_inflated()
        {
            var bodies = Binary();
            var system = new SeenSystem(bodies);

            var onTheSeenSystem = SystemReach.Derive(system, Theta0);
            // The old reading took the point's own orbit around the root star as Ambit's distance to its light.
            var onTheBodies = SystemReach.Derive(bodies, Theta0, new[] { "Duplex" });

            Assert.NotNull(onTheSeenSystem);
            Assert.NotNull(onTheBodies);
            Assert.True(onTheSeenSystem.Magnitude < onTheBodies.Magnitude,
                $"{onTheSeenSystem.Magnitude} should be below {onTheBodies.Magnitude}");
        }

        [Fact]
        public void Reach_is_unavailable_without_a_home_world_or_a_light_for_it()
        {
            Assert.Null(SystemReach.Derive((SeenSystem)null, Theta0));
            Assert.Null(SystemReach.Derive(new SeenSystem(new List<BodyDescriptor> { Root("Ciro") }), Theta0));
        }
    }
}
