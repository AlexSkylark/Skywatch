using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>docs/specs/v0.1-points.md: the state of a point, reveals, the load rule and initial states.</summary>
    public class PointRulesTests
    {
        private static BodyDescriptor Root(string name) =>
            new BodyDescriptor(name, null, false, true, 2.6e8, 0, isStar: true);

        private static BodyDescriptor Point(string name, string parent, double sma = 1e12) =>
            new BodyDescriptor(name, parent, false, false, 3e6, sma, isPoint: true);

        private static BodyDescriptor StarOf(string name, string parent, double radius, double sma = 1e9) =>
            new BodyDescriptor(name, parent, false, false, radius, sma, isStar: true);

        private static BodyDescriptor Body(string name, string parent, double radius, double sma, bool home = false) =>
            new BodyDescriptor(name, parent, home, false, radius, sma);

        /// <summary>The tester's shape: a binary behind a point, plus an ordinary planet of the root star.</summary>
        private static List<BodyDescriptor> Binary(string homeOrbits = null) => new List<BodyDescriptor>
        {
            Root("Ciro"),
            Body("Limnus", homeOrbits ?? "Ciro", 6e5, 1.4e10, home: true),
            Body("Gael", "Ciro", 3e6, 5e10),
            Point("Duplex", "Ciro"),
            StarOf("Duplex A", "Duplex", 6e7),
            StarOf("Duplex B", "Duplex", 3e7, 4.5e9),
            Body("Ambit", "Duplex", 2.5e5, 3e10),
        };

        private static DiscoveryLedger LedgerOf(SeenSystem system, DiscoveryState state, params (string, DiscoveryState)[] set)
        {
            var ledger = new DiscoveryLedger();
            foreach (var body in system.Real) ledger.Register(body.Name, state);
            // As in a game: the root star is known, so it never caps what orbits it.
            foreach (var body in system.Real.Where(b => b.IsRoot)) ledger.ForceSet(body.Name, DiscoveryState.Characterized);
            foreach (var pair in set) ledger.ForceSet(pair.Item1, pair.Item2);
            return ledger;
        }

        // ---------------- Derived state ----------------

        [Fact]
        public void A_point_shows_the_highest_visible_state_of_its_children()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Duplex A", DiscoveryState.Resolved),
                ("Duplex B", DiscoveryState.Surveyed));

            Assert.Equal(DiscoveryState.Surveyed, PointRules.DerivedState(ledger, system, "Duplex"));
            Assert.Equal(DiscoveryState.Surveyed, PointRules.StateOf(ledger, system, "Duplex"));
        }

        [Fact]
        public void A_nested_point_counts_with_its_own_derived_state()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Outer", "Ciro"), Body("Lone", "Outer", 1e5, 1e9),
                Point("Inner", "Outer", 1e9), Body("Big", "Inner", 8e5, 1e7),
            };
            var system = new SeenSystem(bodies);
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Big", DiscoveryState.Characterized));

            Assert.Equal(DiscoveryState.Characterized, PointRules.StateOf(ledger, system, "Inner"));
            Assert.Equal(DiscoveryState.Characterized, PointRules.StateOf(ledger, system, "Outer"));
        }

        [Fact]
        public void An_empty_point_is_Unknown_whatever_it_has_saved()
        {
            var bodies = new List<BodyDescriptor> { Root("Ciro"), Point("Void", "Ciro") };
            var system = new SeenSystem(bodies);
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Void", DiscoveryState.Characterized));

            Assert.Equal(DiscoveryState.Unknown, PointRules.StateOf(ledger, system, "Void"));
        }

        [Fact]
        public void The_saved_value_of_a_point_is_ignored_by_its_derived_state()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Duplex", DiscoveryState.Surveyed));

            Assert.Equal(DiscoveryState.Unknown, PointRules.StateOf(ledger, system, "Duplex"));
        }

        [Fact]
        public void A_body_is_never_capped_by_a_point_that_is_saved_Unknown()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized),
                ("Duplex A", DiscoveryState.Characterized));

            Assert.Equal(DiscoveryState.Characterized, PointRules.StateOf(ledger, system, "Duplex A"));
        }

        [Fact]
        public void Ordinary_bodies_read_the_visible_state_on_the_seen_hierarchy()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized),
                ("Ambit", DiscoveryState.Characterized));

            // Ambit orbits Duplex A in the seen system, and A is Unknown: it is capped.
            Assert.Equal(DiscoveryState.Unknown, PointRules.StateOf(ledger, system, "Ambit"));
        }

        // ---------------- Reveal ----------------

        [Fact]
        public void Revealing_a_point_raises_its_primary_and_its_seen_ancestors_never_the_point()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Body("Gael", "Ciro", 6e6, 6.8e10), Point("Gael Duo", "Gael", 4e7),
                Body("Moon A", "Gael Duo", 3e5, 2e6), Body("Moon B", "Gael Duo", 1e5, 4e6),
            };
            var system = new SeenSystem(bodies);
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized));

            var changes = PointRules.Reveal(ledger, system, "Gael Duo", DiscoveryState.Surveyed, "debug");

            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Moon A"));
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Gael"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Moon B"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Gael Duo"));
            Assert.DoesNotContain(changes, c => c.BodyName == "Gael Duo");
        }

        [Fact]
        public void Revealing_an_empty_point_changes_nothing()
        {
            var bodies = new List<BodyDescriptor> { Root("Ciro"), Point("Void", "Ciro") };
            var system = new SeenSystem(bodies);
            var ledger = LedgerOf(system, DiscoveryState.Unknown);

            Assert.Empty(PointRules.Reveal(ledger, system, "Void", DiscoveryState.Characterized, "debug"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Void"));
        }

        [Fact]
        public void A_vessel_at_a_point_reveals_its_primary_as_Characterized()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized));

            var changes = PointRules.RevealBodiesWithVessels(ledger, system, new[] { "Duplex" });

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex B"));
            Assert.All(changes, c => Assert.Equal(DiscoveryVisibility.VesselPresentReason, c.Reason));
        }

        [Fact]
        public void A_vessel_rule_for_ordinary_bodies_works_on_the_seen_hierarchy_and_skips_blank_names()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized));

            var changes = PointRules.RevealBodiesWithVessels(ledger, system, new[] { null, "", "Ambit", "Ambit" });

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Ambit"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duplex A")); // its seen parent
            Assert.Equal(2, changes.Count);
            Assert.Empty(PointRules.RevealBodiesWithVessels(ledger, system, null));
        }

        // ---------------- Load rule ----------------

        [Fact]
        public void A_point_saved_above_Unknown_raises_its_primary_without_touching_its_own_entry()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized),
                ("Duplex", DiscoveryState.Resolved));

            var changes = PointRules.ApplyLoadRule(ledger, system);

            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex B"));
            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duplex"));
            Assert.Single(changes);
            Assert.Equal(PointRules.FoundPointReason, changes[0].Reason);
        }

        [Fact]
        public void The_load_rule_is_idempotent()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Duplex", DiscoveryState.Resolved));

            PointRules.ApplyLoadRule(ledger, system);

            Assert.Empty(PointRules.ApplyLoadRule(ledger, system));
        }

        [Fact]
        public void The_load_rule_never_lowers_a_primary_that_is_already_further_along()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Duplex", DiscoveryState.Resolved),
                ("Duplex A", DiscoveryState.Surveyed));

            Assert.Empty(PointRules.ApplyLoadRule(ledger, system));
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Duplex A"));
        }

        [Fact]
        public void The_load_rule_leaves_an_empty_point_and_unknown_points_alone()
        {
            var bodies = new List<BodyDescriptor> { Root("Ciro"), Point("Void", "Ciro"), Point("Quiet", "Ciro"),
                Body("Kid", "Quiet", 1e5, 1e6) };
            var system = new SeenSystem(bodies);
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Void", DiscoveryState.Characterized));

            Assert.Empty(PointRules.ApplyLoadRule(ledger, system));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Kid"));
        }

        [Fact]
        public void A_body_found_below_an_unknown_point_becomes_visible_at_its_own_state()
        {
            // The old save: Remi-like star found while its point was taken for a body saved Unknown, never revealed.
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized),
                ("Duplex B", DiscoveryState.Surveyed));

            Assert.Equal(DiscoveryState.Surveyed, PointRules.StateOf(ledger, system, "Duplex B"));
        }

        // ---------------- Setup ----------------

        private static SetupResult Setup(DiscoveryLedger ledger, SeenSystem system, GameOptions options = null,
            bool overwrite = false, IEnumerable<string> vessels = null) =>
            DiscoverySetup.Initialize(ledger, system, "Limnus", GameModeKind.Career, options ?? GameOptions.Defaults,
                overwrite, vessels);

        [Fact]
        public void A_new_game_registers_every_real_body_and_gives_the_point_no_state_to_show()
        {
            var system = new SeenSystem(Binary());
            var ledger = new DiscoveryLedger();

            Setup(ledger, system);

            foreach (var body in system.Real) Assert.True(ledger.IsRegistered(body.Name), body.Name);
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex"));
            Assert.Equal(DiscoveryState.Unknown, PointRules.StateOf(ledger, system, "Duplex"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Gael"));
        }

        [Fact]
        public void The_stars_that_share_a_point_with_the_home_star_start_Characterized()
        {
            var system = new SeenSystem(Binary(homeOrbits: "Duplex A"));
            var ledger = new DiscoveryLedger();

            Setup(ledger, system);

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duplex B"));
            Assert.Equal(DiscoveryState.Characterized, PointRules.StateOf(ledger, system, "Duplex"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Ambit"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Gael"));
        }

        [Fact]
        public void A_home_star_behind_no_point_leaves_the_other_pair_hidden()
        {
            var system = new SeenSystem(Binary());
            var ledger = new DiscoveryLedger();

            Setup(ledger, system);

            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex B"));
            Assert.Empty(system.HomeCompanionStars("Limnus"));
        }

        [Fact]
        public void A_binary_home_planet_that_is_the_primary_is_the_home_planet_and_its_moons_follow()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Duo", "Ciro", 1.4e10),
                Body("Limnus", "Duo", 6e6, 1e7, home: true),
                Body("Pell", "Duo", 2e6, 2.4e7),
                Body("Dune", "Duo", 1e6, 3e7),
            };
            var system = new SeenSystem(bodies);
            var ledger = new DiscoveryLedger();

            Setup(ledger, system);

            Assert.Equal("Limnus", system.PrimaryOf("Duo"));
            Assert.Equal("Ciro", system.SeenHierarchy.GetParent("Limnus"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Limnus"));
            // The most prominent moon (radius / distance) starts known; the other starts Unknown.
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Pell"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Dune"));
        }

        [Fact]
        public void A_home_world_that_is_the_smaller_body_of_a_binary_planet_is_a_moon_of_the_home_planet()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"),
                Point("Duo", "Ciro", 1.4e10),
                Body("Big", "Duo", 8e6, 1e7),
                Body("Limnus", "Duo", 6e5, 2.4e7, home: true),
            };
            var system = new SeenSystem(bodies);
            var ledger = new DiscoveryLedger();

            Setup(ledger, system);

            Assert.Equal("Big", system.PrimaryOf("Duo"));
            Assert.Equal("Big", system.SeenHierarchy.GetParent("Limnus"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Big"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Limnus"));
        }

        [Fact]
        public void Home_star_planets_known_includes_a_planet_around_the_pair_and_leaves_points_and_companions_out()
        {
            var known = new GameOptions(true, true, true, 1, 1);
            var system = new SeenSystem(Binary(homeOrbits: "Duplex A"));
            var ledger = new DiscoveryLedger();

            Setup(ledger, system, known);

            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Ambit"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duplex B"));
        }

        [Fact]
        public void A_saved_find_on_a_point_moves_to_its_primary_on_load_and_nothing_is_lowered()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Ciro", DiscoveryState.Characterized),
                ("Limnus", DiscoveryState.Characterized), ("Duplex", DiscoveryState.Resolved));

            var result = Setup(ledger, system);

            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duplex"));
            Assert.Contains(result.Reveals, r => r.BodyName == "Duplex A" && r.Reason == PointRules.FoundPointReason);

            var again = Setup(ledger, system);
            Assert.DoesNotContain(again.Reveals, r => r.Reason == PointRules.FoundPointReason);
        }

        [Fact]
        public void A_vessel_in_a_points_sphere_of_influence_reveals_its_primary_on_load()
        {
            var system = new SeenSystem(Binary());
            var ledger = new DiscoveryLedger();

            Setup(ledger, system, vessels: new[] { "Duplex" });

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duplex A"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex"));
        }

        [Fact]
        public void The_reset_puts_a_point_back_to_Unknown()
        {
            var system = new SeenSystem(Binary());
            var ledger = LedgerOf(system, DiscoveryState.Unknown, ("Duplex", DiscoveryState.Surveyed));

            var result = DiscoverySetup.ApplyDefaults(ledger, system, "Limnus", GameModeKind.Career,
                GameOptions.Defaults, overwrite: true);

            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duplex"));
            Assert.Contains(result, c => c.BodyName == "Duplex" && c.WasRegistered);
        }

        [Fact]
        public void Stock_like_systems_without_points_behave_as_before()
        {
            var bodies = new List<BodyDescriptor>
            {
                Root("Ciro"), Body("Limnus", "Ciro", 6e5, 1.4e10, home: true), Body("Pell", "Limnus", 2e5, 1.2e7),
                Body("Dune", "Limnus", 1e5, 3e7), Body("Gael", "Ciro", 3e6, 5e10),
            };
            var viaSeen = new DiscoveryLedger();
            var viaHierarchy = new DiscoveryLedger();

            DiscoverySetup.Initialize(viaSeen, new SeenSystem(bodies), "Limnus", GameModeKind.Career,
                GameOptions.Defaults, false, null);
            DiscoverySetup.Initialize(viaHierarchy, new BodyHierarchy(bodies), bodies, "Limnus", GameModeKind.Career,
                GameOptions.Defaults, false, null);

            Assert.Equal(viaHierarchy.Export().OrderBy(p => p.Key), viaSeen.Export().OrderBy(p => p.Key));
        }
    }
}
