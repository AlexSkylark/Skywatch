using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Options;
using Skywatch.Core.Sectors;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// docs/specs/v0.1-points.md, tests 12 and 14: the survey candidates and the window models run on the seen system,
    /// so a point is never a target and never listed, and what orbits it is found as a player expects from the sky.
    /// </summary>
    public class PointDiscoveryTests
    {
        private const string Ksc = "ksc-observatory";
        private static readonly SkywatchSettings Settings = SkywatchSettings.Defaults;

        private static BodyDescriptor Root(string name) =>
            new BodyDescriptor(name, null, false, true, 2.6e8, 0, isStar: true);

        private static BodyDescriptor Point(string name, string parent) =>
            new BodyDescriptor(name, parent, false, false, 3e6, 1.2e12, isPoint: true);

        private static BodyDescriptor StarOf(string name, string parent, double radius, double sma = 1e9) =>
            new BodyDescriptor(name, parent, false, false, radius, sma, isStar: true);

        private static BodyDescriptor Body(string name, string parent, double radius, double sma, bool home = false) =>
            new BodyDescriptor(name, parent, home, false, radius, sma, isStar: false);

        /// <summary>
        /// The tester's shape: a home star with the home planet, and a binary behind a point with a planet around the pair.
        /// </summary>
        private static SeenSystem Tester() => new SeenSystem(new List<BodyDescriptor>
        {
            Root("Auox"),
            StarOf("Haun", "Auox", 2e8, 3e12),
            Body("Limnus", "Haun", 6e5, 1.4e10, home: true),
            Point("Rengal", "Auox"),
            StarOf("Remi", "Rengal", 6e7),
            StarOf("Revo", "Rengal", 3e7, 4.5e9),
            Body("Ambit", "Rengal", 2.5e5, 3e10),
        });

        private static (DiscoveryLedger ledger, HomeSystem home) Start(SeenSystem system)
        {
            var ledger = new DiscoveryLedger();
            DiscoverySetup.Initialize(ledger, system, "Limnus", GameModeKind.Career, GameOptions.Defaults, false, null);
            return (ledger, new HomeSystem(system.SeenHierarchy, system.Seen));
        }

        private static SurveyInstrument Instrument(double reach) =>
            new SurveyInstrument(Ksc, new ObservationCapability(reach, 1, 2, ObservationTypes.WideFieldSurvey));

        private static IList<SurveyTarget> Targets(SeenSystem system, DiscoveryLedger ledger, HomeSystem home) =>
            BodyTargets.Build(ledger, system.SeenHierarchy, home, home.Bodies.Select(b => b.Name).ToList(), "Limnus",
                new HashSet<string>(), new Dictionary<string, BodySnapshot>(), new[] { Instrument(1) }, 1.4e10, Settings);

        // ---------------- Candidates (test 12) ----------------

        [Fact]
        public void Both_stars_of_the_pair_are_candidates_from_the_start_and_the_point_never_is()
        {
            var system = Tester();
            var (ledger, home) = Start(system);

            var targets = Targets(system, ledger, home);

            Assert.DoesNotContain(targets, t => t.Id == "Rengal");
            var remi = targets.Single(t => t.Id == "Remi");
            var revo = targets.Single(t => t.Id == "Revo");
            Assert.True(remi.Eligible);
            Assert.True(revo.Eligible);
            Assert.True(remi.AlwaysWithinReach);
            Assert.True(revo.AlwaysWithinReach);
        }

        [Fact]
        public void A_planet_around_the_pair_becomes_a_candidate_once_its_primary_is_Surveyed()
        {
            var system = Tester();
            var (ledger, home) = Start(system);

            Assert.Equal("Remi", system.SeenHierarchy.GetParent("Ambit"));
            Assert.False(Targets(system, ledger, home).Single(t => t.Id == "Ambit").Eligible);

            ledger.ForceSet("Remi", DiscoveryState.Resolved);
            Assert.False(Targets(system, ledger, home).Single(t => t.Id == "Ambit").Eligible);

            ledger.ForceSet("Remi", DiscoveryState.Surveyed);
            Assert.True(Targets(system, ledger, home).Single(t => t.Id == "Ambit").Eligible);
        }

        [Fact]
        public void Stars_are_found_as_stars_of_the_root_and_a_planet_of_the_pair_as_a_planet_of_its_primary()
        {
            var system = Tester();
            var home = new HomeSystem(system.SeenHierarchy, system.Seen);

            Assert.True(home.IsStar("Remi"));
            Assert.Equal("Auox", home.StarOf("Revo"));
            Assert.Null(home.PlanetOf("Remi"));
            Assert.Equal("Ambit", home.PlanetOf("Ambit"));
            Assert.Equal("Remi", home.StarOf("Ambit"));
            Assert.Equal("Limnus", home.PlanetOf("Limnus"));
        }

        [Fact]
        public void The_roles_of_the_catalog_follow_the_seen_system_and_no_point_is_listed()
        {
            var system = Tester();
            var (ledger, _) = Start(system);
            ledger.ForceSet("Remi", DiscoveryState.Surveyed);
            ledger.ForceSet("Revo", DiscoveryState.Surveyed);
            ledger.ForceSet("Ambit", DiscoveryState.Surveyed);

            var catalog = ObservatoryCatalog.Build(ledger, system.SeenHierarchy, system.Seen);

            Assert.DoesNotContain(catalog, e => e.BodyName == "Rengal");
            Assert.Equal(BodyRole.Star, catalog.Single(e => e.BodyName == "Remi").Role);
            Assert.Equal(BodyRole.Star, catalog.Single(e => e.BodyName == "Revo").Role);
            Assert.Equal(BodyRole.Planet, catalog.Single(e => e.BodyName == "Ambit").Role);
        }

        [Fact]
        public void A_binary_planets_largest_body_is_a_planet_and_the_others_are_moons_in_the_catalog()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Body("Limnus", "Ciro", 6e5, 1.4e10, home: true), Point("Barycenter", "Ciro"),
                Body("Charon", "Barycenter", 6.06e5, 1.96e7), Body("Pluto", "Barycenter", 1.19e6, 2.1e6),
            });
            var (ledger, _) = Start(system);
            ledger.ForceSet("Pluto", DiscoveryState.Surveyed);
            ledger.ForceSet("Charon", DiscoveryState.Surveyed);

            var catalog = ObservatoryCatalog.Build(ledger, system.SeenHierarchy, system.Seen);

            Assert.Equal(BodyRole.Planet, catalog.Single(e => e.BodyName == "Pluto").Role);
            Assert.Equal(BodyRole.Moon, catalog.Single(e => e.BodyName == "Charon").Role);
        }

        // ---------------- Faint companions and the window models (test 14) ----------------

        private static CompanionRequest Request(SeenSystem system, DiscoveryLedger ledger, HomeSystem home,
            double magnitude) =>
            new CompanionRequest
            {
                Ledger = ledger, Hierarchy = system.SeenHierarchy, System = home, HomeWorld = "Limnus",
                MagnitudeNow = (parent, child) => magnitude, MagnitudeAtBest = (parent, child) => null,
                Reach = 6, Window = 1.5,
            };

        [Fact]
        public void The_primary_shows_faint_companions_while_the_planet_around_the_pair_is_Unknown_and_within_reach()
        {
            var system = Tester();
            var (ledger, home) = Start(system);
            ledger.ForceSet("Remi", DiscoveryState.Surveyed);

            Assert.Equal(CompanionSign.Companions, FaintCompanions.Evaluate("Remi", Request(system, ledger, home, 4)));
            Assert.Equal(CompanionSign.None, FaintCompanions.Evaluate("Remi", Request(system, ledger, home, 12)));

            ledger.ForceSet("Ambit", DiscoveryState.Resolved);
            Assert.Equal(CompanionSign.None, FaintCompanions.Evaluate("Remi", Request(system, ledger, home, 4)));
        }

        [Fact]
        public void The_other_star_of_the_pair_is_not_a_companion_of_the_primary()
        {
            var system = Tester();
            var (ledger, home) = Start(system);
            ledger.ForceSet("Remi", DiscoveryState.Surveyed);
            ledger.ForceSet("Ambit", DiscoveryState.Resolved);

            // Revo is Unknown and a star, but it stands beside Remi, not under it.
            Assert.Equal(CompanionSign.None, FaintCompanions.Evaluate("Remi", Request(system, ledger, home, 4)));
        }

        [Fact]
        public void The_window_models_are_built_on_the_seen_system_and_never_name_a_point()
        {
            var system = Tester();
            var (ledger, home) = Start(system);
            ledger.ForceSet("Remi", DiscoveryState.Characterized);

            var names = new List<string>();
            foreach (var entry in ObservatoryCatalog.Build(ledger, system.SeenHierarchy, system.Seen)) names.Add(entry.BodyName);
            Assert.DoesNotContain("Rengal", names);
            Assert.DoesNotContain("Rengal", home.Bodies.Select(b => b.Name));
            Assert.DoesNotContain("Rengal", home.Surroundings("Ambit"));
            Assert.False(system.SeenHierarchy.Contains("Rengal"));
        }
    }
}
