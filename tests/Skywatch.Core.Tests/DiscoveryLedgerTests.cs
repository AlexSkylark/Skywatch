using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class DiscoveryLedgerTests
    {
        private static KeyValuePair<string, string> E(string k, string v) => new KeyValuePair<string, string>(k, v);

        [Fact]
        public void Unregistered_body_is_Unknown()
        {
            var ledger = new DiscoveryLedger();
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duna"));
        }

        [Fact]
        public void Register_does_not_overwrite_existing_state()
        {
            var ledger = new DiscoveryLedger();
            Assert.True(ledger.Register("Duna", DiscoveryState.Surveyed));
            Assert.False(ledger.Register("Duna", DiscoveryState.Unknown));
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Duna"));
        }

        [Fact]
        public void TryAdvance_moves_forward_and_raises_event()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Duna", DiscoveryState.Unknown);
            var events = new List<(string, DiscoveryState, DiscoveryState)>();
            ledger.StateChanged += (n, o, s) => events.Add((n, o, s));

            Assert.True(ledger.TryAdvance("Duna", DiscoveryState.Resolved));

            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duna"));
            Assert.Single(events);
            Assert.Equal(("Duna", DiscoveryState.Unknown, DiscoveryState.Resolved), events[0]);
        }

        [Theory]
        [InlineData(DiscoveryState.Surveyed)]
        [InlineData(DiscoveryState.Resolved)]
        public void TryAdvance_never_regresses_or_repeats(DiscoveryState target)
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Duna", DiscoveryState.Surveyed);
            Assert.False(ledger.TryAdvance("Duna", target));
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Duna"));
        }

        [Fact]
        public void TryAdvance_ignores_unregistered_body()
        {
            var ledger = new DiscoveryLedger();
            Assert.False(ledger.TryAdvance("Nowhere", DiscoveryState.Characterized));
            Assert.False(ledger.IsRegistered("Nowhere"));
        }

        [Fact]
        public void ForceSet_can_go_backwards()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Duna", DiscoveryState.Characterized);
            ledger.ForceSet("Duna", DiscoveryState.Unknown);
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duna"));
        }

        [Fact]
        public void Export_then_Load_round_trips()
        {
            var original = new DiscoveryLedger();
            original.Register("Kerbin", DiscoveryState.Characterized);
            original.Register("Duna", DiscoveryState.Resolved);
            original.Register("Eeloo", DiscoveryState.Unknown);

            var copy = new DiscoveryLedger();
            var warnings = copy.Load(original.Export());

            Assert.Empty(warnings);
            Assert.Equal(3, copy.Count);
            Assert.Equal(DiscoveryState.Resolved, copy.Get("Duna"));
            Assert.Equal(DiscoveryState.Characterized, copy.Get("Kerbin"));
        }

        [Fact]
        public void Export_is_sorted_for_stable_save_files()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Moho", DiscoveryState.Unknown);
            ledger.Register("Duna", DiscoveryState.Unknown);
            ledger.Register("Eve", DiscoveryState.Unknown);

            Assert.Equal(new[] { "Duna", "Eve", "Moho" }, ledger.Export().Select(e => e.Key));
        }

        [Fact]
        public void Load_skips_bad_entries_with_warnings_instead_of_failing()
        {
            var ledger = new DiscoveryLedger();
            var warnings = ledger.Load(new[]
            {
                E("Duna", "Surveyed"),
                E("Eve", "Banana"),
                E("Moho", "2"),
                E("", "Resolved"),
                E("Jool", "characterized"), // case-insensitive
            });

            Assert.Equal(3, warnings.Count);
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Duna"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Jool"));
            Assert.False(ledger.IsRegistered("Eve"));
            Assert.False(ledger.IsRegistered("Moho"));
        }

        [Fact]
        public void Load_replaces_previous_contents()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Old", DiscoveryState.Surveyed);
            ledger.Load(new[] { E("New", "Resolved") });
            Assert.False(ledger.IsRegistered("Old"));
            Assert.True(ledger.IsRegistered("New"));
        }
    }
}
