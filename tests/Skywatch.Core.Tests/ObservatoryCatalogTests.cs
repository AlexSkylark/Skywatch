using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>The ten cases of docs/specs/v0.01-observatory-ui.md, with invented systems.</summary>
    public class ObservatoryCatalogTests
    {
        // Ciro (star) -> Rhode (home, sma 3e9) with moons Pico (sma 1e6) and Luma (sma 4e6);
        //             -> Gael (sma 9e9) with moons Iota (sma 2e6) and Vex (sma 5e5, innermost);
        //             -> Thalia (sma 1e9, inner planet).
        private static List<BodyDescriptor> System() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Ciro", null, false, true),
            new BodyDescriptor("Rhode", "Ciro", true, false, semiMajorAxis: 3e9),
            new BodyDescriptor("Pico", "Rhode", false, false, semiMajorAxis: 1e6),
            new BodyDescriptor("Luma", "Rhode", false, false, semiMajorAxis: 4e6),
            new BodyDescriptor("Gael", "Ciro", false, false, semiMajorAxis: 9e9),
            new BodyDescriptor("Iota", "Gael", false, false, semiMajorAxis: 2e6),
            new BodyDescriptor("Vex", "Gael", false, false, semiMajorAxis: 5e5),
            new BodyDescriptor("Thalia", "Ciro", false, false, semiMajorAxis: 1e9),
        };

        private static DiscoveryLedger Ledger(IEnumerable<BodyDescriptor> bodies, DiscoveryState state)
        {
            var ledger = new DiscoveryLedger();
            foreach (var b in bodies) ledger.Register(b.Name, state);
            return ledger;
        }

        private static IList<CatalogEntry> Build(DiscoveryLedger ledger, List<BodyDescriptor> bodies) =>
            ObservatoryCatalog.Build(ledger, new BodyHierarchy(bodies), bodies);

        private static string[] Names(IList<CatalogEntry> entries) => entries.Select(e => e.BodyName).ToArray();

        [Fact]
        public void Unknown_bodies_are_never_listed()
        {
            var bodies = System();
            var ledger = Ledger(bodies, DiscoveryState.Unknown);
            ledger.ForceSet("Ciro", DiscoveryState.Characterized);
            ledger.ForceSet("Rhode", DiscoveryState.Resolved);
            ledger.ForceSet("Gael", DiscoveryState.Surveyed);
            ledger.ForceSet("Thalia", DiscoveryState.Characterized);

            var entries = Build(ledger, bodies);

            Assert.Equal(new[] { "Ciro", "Thalia", "Rhode", "Gael" }, Names(entries));
            Assert.All(entries, e => Assert.True(e.VisibleState >= DiscoveryState.Resolved));
            Assert.Equal(DiscoveryState.Resolved, entries.Single(e => e.BodyName == "Rhode").VisibleState);
            Assert.Equal(DiscoveryState.Surveyed, entries.Single(e => e.BodyName == "Gael").VisibleState);
        }

        [Fact]
        public void A_moon_is_listed_at_its_parents_visible_state()
        {
            var bodies = System();
            var ledger = Ledger(bodies, DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Resolved);

            var iota = Build(ledger, bodies).Single(e => e.BodyName == "Iota");

            Assert.Equal(DiscoveryState.Resolved, iota.VisibleState);
        }

        [Fact]
        public void A_moon_of_an_Unknown_planet_is_not_listed_even_if_Characterized()
        {
            var bodies = System();
            var ledger = Ledger(bodies, DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Unknown);

            var names = Names(Build(ledger, bodies));

            Assert.DoesNotContain("Gael", names);
            Assert.DoesNotContain("Iota", names);
            Assert.DoesNotContain("Vex", names);
        }

        [Fact]
        public void Depth_first_order_with_children_right_after_their_parent()
        {
            var bodies = System();
            var entries = Build(Ledger(bodies, DiscoveryState.Characterized), bodies);

            Assert.Equal(new[] { "Ciro", "Thalia", "Rhode", "Pico", "Luma", "Gael", "Vex", "Iota" }, Names(entries));
            Assert.Equal(new[] { 0, 1, 1, 2, 2, 1, 2, 2 }, entries.Select(e => e.Depth).ToArray());
            Assert.Null(entries[0].ParentName);
            Assert.Equal("Rhode", entries.Single(e => e.BodyName == "Pico").ParentName);
        }

        [Fact]
        public void Siblings_by_semi_major_axis_ties_and_zeros_keep_input_order()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Zed", "Ciro", false, false),                    // unknown sma
                new BodyDescriptor("Bravo", "Ciro", false, false, semiMajorAxis: 5e9),
                new BodyDescriptor("Alfa", "Ciro", false, false, semiMajorAxis: 5e9), // tie with Bravo
                new BodyDescriptor("Yan", "Ciro", false, false),                    // unknown sma
                new BodyDescriptor("Echo", "Ciro", false, false, semiMajorAxis: 1e9),
            };
            var ledger = Ledger(bodies, DiscoveryState.Characterized);

            var first = Names(Build(ledger, bodies));
            var second = Names(Build(ledger, bodies));

            Assert.Equal(new[] { "Ciro", "Echo", "Bravo", "Alfa", "Zed", "Yan" }, first);
            Assert.Equal(first, second);
        }

        [Fact]
        public void A_hidden_inner_moon_leaves_no_gap()
        {
            var bodies = System();
            var ledger = Ledger(bodies, DiscoveryState.Characterized);
            ledger.ForceSet("Vex", DiscoveryState.Unknown); // Gael's innermost moon

            var entries = Build(ledger, bodies);
            var gaelIndex = Names(entries).ToList().IndexOf("Gael");

            Assert.Equal("Iota", entries[gaelIndex + 1].BodyName);
            Assert.DoesNotContain(entries, e => e.BodyName == "Vex" || e.ParentName == "Vex");
        }

        [Fact]
        public void Several_roots_and_orphans_become_top_level_without_exceptions()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Nova", null, false, true),
                new BodyDescriptor("Lost", "Nowhere", false, false), // parent not in the system
                new BodyDescriptor("Drift", "Nova", false, false),
            };
            var ledger = Ledger(bodies, DiscoveryState.Characterized);

            var entries = Build(ledger, bodies);

            Assert.Equal(new[] { "Ciro", "Rhode", "Nova", "Drift", "Lost" }, Names(entries));
            Assert.All(entries.Where(e => e.BodyName == "Ciro" || e.BodyName == "Nova" || e.BodyName == "Lost"),
                e => Assert.Equal(0, e.Depth));
        }

        [Fact]
        public void A_moon_listed_although_its_parent_is_not_becomes_top_level()
        {
            // The ledger cap makes this impossible in practice; the catalog must still not throw or invent a parent.
            var bodies = System();
            var ledger = Ledger(bodies, DiscoveryState.Characterized);
            var hierarchy = new BodyHierarchy(bodies);
            var withoutGael = bodies.Where(b => b.Name != "Gael").ToList();

            var entries = ObservatoryCatalog.Build(ledger, hierarchy, withoutGael);

            var iota = entries.Single(e => e.BodyName == "Iota");
            Assert.Null(iota.ParentName);
            Assert.Equal(0, iota.Depth);
        }

        [Fact]
        public void Unregistered_bodies_are_not_listed()
        {
            var bodies = System();
            var ledger = new DiscoveryLedger();
            ledger.Register("Ciro", DiscoveryState.Characterized);
            ledger.Register("Rhode", DiscoveryState.Characterized);

            Assert.Equal(new[] { "Ciro", "Rhode" }, Names(Build(ledger, bodies)));
        }

        [Fact]
        public void Roles_follow_structure()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Pico", "Rhode", false, false),
                new BodyDescriptor("Mote", "Pico", false, false),                 // moon of a moon
                new BodyDescriptor("Brasa", "Ciro", false, false, isStar: true),  // second star, not a root
                new BodyDescriptor("Orla", "Brasa", false, false),                // planet around the second star
                new BodyDescriptor("Kepler", "Sun", false, false),                // stock name next to invented ones
                new BodyDescriptor("Sun", null, false, true),
            };
            var entries = Build(Ledger(bodies, DiscoveryState.Characterized), bodies);
            BodyRole RoleOf(string name) => entries.Single(e => e.BodyName == name).Role;

            Assert.Equal(BodyRole.Star, RoleOf("Ciro"));
            Assert.Equal(BodyRole.Planet, RoleOf("Rhode"));
            Assert.Equal(BodyRole.Moon, RoleOf("Pico"));
            Assert.Equal(BodyRole.Moon, RoleOf("Mote"));
            Assert.Equal(BodyRole.Star, RoleOf("Brasa"));
            Assert.Equal(BodyRole.Planet, RoleOf("Orla"));
            Assert.Equal(BodyRole.Star, RoleOf("Sun"));
            Assert.Equal(BodyRole.Planet, RoleOf("Kepler"));
        }

        [Fact]
        public void Home_world_is_flagged_and_a_home_moon_is_listed_under_its_parent()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Gael", "Ciro", false, false),
                new BodyDescriptor("Rhode", "Gael", true, false), // home world is a moon
                new BodyDescriptor("Iota", "Gael", false, false),
            };
            var ledger = new DiscoveryLedger();
            var hierarchy = new BodyHierarchy(bodies);
            DiscoverySetup.Initialize(ledger, hierarchy, bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults, false, null);

            var entries = ObservatoryCatalog.Build(ledger, hierarchy, bodies);

            Assert.Equal(new[] { "Ciro", "Gael", "Rhode" }, Names(entries));
            Assert.True(entries.Single(e => e.BodyName == "Rhode").IsHomeWorld);
            Assert.Equal("Gael", entries.Single(e => e.BodyName == "Rhode").ParentName);
            Assert.DoesNotContain(entries, e => e.BodyName == "Iota");
        }

        [Fact]
        public void New_stock_like_career_lists_root_home_and_most_prominent_moon_only()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Sun", null, false, true),
                new BodyDescriptor("Kerbin", "Sun", true, false, radius: 600000, semiMajorAxis: 13599840256),
                new BodyDescriptor("Mun", "Kerbin", false, false, radius: 200000, semiMajorAxis: 12000000),
                new BodyDescriptor("Minmus", "Kerbin", false, false, radius: 60000, semiMajorAxis: 47000000),
                new BodyDescriptor("Duna", "Sun", false, false, radius: 320000, semiMajorAxis: 20726155264),
            };
            var ledger = new DiscoveryLedger();
            var hierarchy = new BodyHierarchy(bodies);
            DiscoverySetup.Initialize(ledger, hierarchy, bodies, "Kerbin", GameModeKind.Career, GameOptions.Defaults, false, null);

            Assert.Equal(new[] { "Sun", "Kerbin", "Mun" }, Names(ObservatoryCatalog.Build(ledger, hierarchy, bodies)));
        }

        [Fact]
        public void Empty_inputs_give_an_empty_catalog()
        {
            var bodies = System();
            Assert.Empty(ObservatoryCatalog.Build(new DiscoveryLedger(), new BodyHierarchy(bodies), bodies));
            Assert.Empty(ObservatoryCatalog.Build(new DiscoveryLedger(), new BodyHierarchy(null), new BodyDescriptor[0]));
            Assert.Empty(ObservatoryCatalog.Build(null, null, null));
        }

        [Fact]
        public void Entry_reads_well_in_the_log()
        {
            var entry = new CatalogEntry("Pico", "Rhode", 2, DiscoveryState.Surveyed, false, BodyRole.Moon);
            Assert.Equal("Pico depth=2 visible=Surveyed role=Moon", entry.ToString());
        }
    }
}
