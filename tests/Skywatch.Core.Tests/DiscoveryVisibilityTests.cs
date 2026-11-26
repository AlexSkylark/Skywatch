using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// Uses a stock-shaped system (Sun/Duna/Ike) and an invented one (Ciro/Gael/Iota/Tiny):
    /// the rules must not depend on body names.
    /// </summary>
    public class DiscoveryVisibilityTests
    {
        private static BodyHierarchy System() => new BodyHierarchy(new[]
        {
            new BodyDescriptor("Sun", null, false, true),
            new BodyDescriptor("Duna", "Sun", false, false),
            new BodyDescriptor("Ike", "Duna", false, false),
            new BodyDescriptor("Ciro", null, false, true),
            new BodyDescriptor("Gael", "Ciro", false, false),
            new BodyDescriptor("Iota", "Gael", false, false),
            new BodyDescriptor("Tiny", "Iota", false, false),
        });

        private static DiscoveryLedger Ledger(params (string name, DiscoveryState state)[] entries)
        {
            var ledger = new DiscoveryLedger();
            foreach (var (name, state) in entries) ledger.Register(name, state);
            return ledger;
        }

        // ---- VisibleState ----

        [Fact]
        public void Moon_is_capped_by_parent()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Resolved),
                ("Ike", DiscoveryState.Characterized));
            Assert.Equal(DiscoveryState.Resolved, DiscoveryVisibility.VisibleState(ledger, System(), "Ike"));
        }

        [Fact]
        public void Cap_is_recursive_through_grandparents()
        {
            var ledger = Ledger(("Ciro", DiscoveryState.Characterized), ("Gael", DiscoveryState.Unknown),
                ("Iota", DiscoveryState.Surveyed), ("Tiny", DiscoveryState.Characterized));
            Assert.Equal(DiscoveryState.Unknown, DiscoveryVisibility.VisibleState(ledger, System(), "Tiny"));
        }

        [Fact]
        public void Own_state_wins_when_lower_than_parent()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Characterized),
                ("Ike", DiscoveryState.Resolved));
            Assert.Equal(DiscoveryState.Resolved, DiscoveryVisibility.VisibleState(ledger, System(), "Ike"));
        }

        [Fact]
        public void Moon_appears_at_its_own_state_when_parent_advances()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Unknown),
                ("Ike", DiscoveryState.Surveyed));
            var h = System();
            Assert.Equal(DiscoveryState.Unknown, DiscoveryVisibility.VisibleState(ledger, h, "Ike"));

            ledger.TryAdvance("Duna", DiscoveryState.Characterized);

            Assert.Equal(DiscoveryState.Surveyed, DiscoveryVisibility.VisibleState(ledger, h, "Ike"));
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Ike")); // saved state untouched
        }

        [Fact]
        public void Root_visible_state_is_its_own_state()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Surveyed));
            Assert.Equal(DiscoveryState.Surveyed, DiscoveryVisibility.VisibleState(ledger, System(), "Sun"));
        }

        [Fact]
        public void Body_outside_hierarchy_uses_own_state()
        {
            var ledger = Ledger(("Stray", DiscoveryState.Surveyed));
            Assert.Equal(DiscoveryState.Surveyed, DiscoveryVisibility.VisibleState(ledger, System(), "Stray"));
        }

        // ---- Reveal ----

        [Fact]
        public void Reveal_propagates_to_all_ancestors_top_down()
        {
            var ledger = Ledger(("Ciro", DiscoveryState.Resolved), ("Gael", DiscoveryState.Unknown),
                ("Iota", DiscoveryState.Unknown), ("Tiny", DiscoveryState.Unknown));
            var events = new List<string>();
            ledger.StateChanged += (n, o, s) => events.Add(n);

            var changes = DiscoveryVisibility.Reveal(ledger, System(), "Tiny", DiscoveryState.Surveyed, "debug");

            Assert.Equal(new[] { "Ciro", "Gael", "Iota", "Tiny" }, events);
            Assert.Equal(events, changes.Select(c => c.BodyName));
            Assert.All(changes, c => Assert.Equal("debug", c.Reason));
            foreach (var name in events)
                Assert.Equal(DiscoveryState.Surveyed, ledger.Get(name));
        }

        [Fact]
        public void Reveal_never_lowers_any_state()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Characterized),
                ("Ike", DiscoveryState.Unknown));

            var changes = DiscoveryVisibility.Reveal(ledger, System(), "Ike", DiscoveryState.Resolved, "debug");

            var only = Assert.Single(changes);
            Assert.Equal("Ike", only.BodyName);
            Assert.Equal(DiscoveryState.Unknown, only.OldState);
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Duna"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Sun"));
        }

        [Fact]
        public void Reveal_of_already_revealed_chain_changes_nothing()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Characterized),
                ("Ike", DiscoveryState.Characterized));
            Assert.Empty(DiscoveryVisibility.Reveal(ledger, System(), "Ike", DiscoveryState.Characterized, "x"));
        }

        [Fact]
        public void Reveal_registers_missing_bodies()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized));
            var events = new List<string>();
            ledger.StateChanged += (n, o, s) => events.Add(n);

            var changes = DiscoveryVisibility.Reveal(ledger, System(), "Ike", DiscoveryState.Surveyed, "debug");

            Assert.Equal(new[] { "Duna", "Ike" }, changes.Select(c => c.BodyName));
            Assert.All(changes, c => Assert.False(c.WasRegistered));
            Assert.Equal(new[] { "Duna", "Ike" }, events);
            Assert.True(ledger.IsRegistered("Duna"));
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Ike"));
        }

        // ---- Vessels ----

        [Fact]
        public void Vessel_at_moon_of_unknown_planet_reveals_whole_chain()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Unknown),
                ("Ike", DiscoveryState.Unknown));
            var h = System();

            var changes = DiscoveryVisibility.RevealBodiesWithVessels(ledger, h, new[] { "Ike" });

            Assert.Equal(new[] { "Duna", "Ike" }, changes.Select(c => c.BodyName));
            Assert.All(changes, c => Assert.Equal(DiscoveryVisibility.VesselPresentReason, c.Reason));
            Assert.Equal(DiscoveryState.Characterized, DiscoveryVisibility.VisibleState(ledger, h, "Ike"));
        }

        [Fact]
        public void Vessel_at_characterized_moon_with_hidden_parent_raises_parent()
        {
            // Own state is already Characterized, but the visible state is not: the parent must change.
            var ledger = Ledger(("Ciro", DiscoveryState.Characterized), ("Gael", DiscoveryState.Resolved),
                ("Iota", DiscoveryState.Characterized));

            var changes = DiscoveryVisibility.RevealBodiesWithVessels(ledger, System(), new[] { "Iota" });

            var only = Assert.Single(changes);
            Assert.Equal("Gael", only.BodyName);
            Assert.Equal(DiscoveryState.Resolved, only.OldState);
        }

        [Fact]
        public void Vessels_at_visible_bodies_change_nothing()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Characterized));
            Assert.Empty(DiscoveryVisibility.RevealBodiesWithVessels(ledger, System(), new[] { "Duna", "Sun", "Duna" }));
        }

        [Fact]
        public void Vessel_list_tolerates_nulls_and_repeats()
        {
            var ledger = Ledger(("Sun", DiscoveryState.Characterized), ("Duna", DiscoveryState.Unknown));
            var changes = DiscoveryVisibility.RevealBodiesWithVessels(ledger, System(), new[] { null, "", "Duna", "Duna" });
            Assert.Single(changes);
            Assert.Empty(DiscoveryVisibility.RevealBodiesWithVessels(ledger, System(), null));
        }
    }
}
