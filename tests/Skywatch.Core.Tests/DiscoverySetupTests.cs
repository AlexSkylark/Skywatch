using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class DiscoverySetupTests
    {
        // Stock-like system.
        private static List<BodyDescriptor> Stock() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Sun", null, isHomeWorld: false, isRoot: true),
            new BodyDescriptor("Kerbin", "Sun", isHomeWorld: true, isRoot: false),
            new BodyDescriptor("Mun", "Kerbin", isHomeWorld: false, isRoot: false),
            new BodyDescriptor("Duna", "Sun", isHomeWorld: false, isRoot: false),
            new BodyDescriptor("Ike", "Duna", isHomeWorld: false, isRoot: false),
        };

        // Invented pack where the home world is a moon of a gas giant.
        private static List<BodyDescriptor> HomeMoon() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Ciro", null, isHomeWorld: false, isRoot: true),
            new BodyDescriptor("Gael", "Ciro", isHomeWorld: false, isRoot: false),
            new BodyDescriptor("Rhode", "Gael", isHomeWorld: true, isRoot: false),
            new BodyDescriptor("Iota", "Gael", isHomeWorld: false, isRoot: false),
            new BodyDescriptor("Thalia", "Ciro", isHomeWorld: false, isRoot: false),
        };

        private static SetupResult Init(DiscoveryLedger ledger, List<BodyDescriptor> bodies, string home,
            GameModeKind mode, bool overwrite = false, IEnumerable<string> vessels = null)
        {
            var hierarchy = new BodyHierarchy(bodies);
            return DiscoverySetup.Initialize(ledger, hierarchy, bodies, home, mode, GameOptions.Defaults, overwrite, vessels);
        }

        [Fact]
        public void Home_world_that_is_a_moon_is_visible_and_raises_its_parent()
        {
            var bodies = HomeMoon();
            var hierarchy = new BodyHierarchy(bodies);
            var ledger = new DiscoveryLedger();

            var result = DiscoverySetup.Initialize(ledger, hierarchy, bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults, false, null);

            Assert.Equal(DiscoveryState.Characterized, DiscoveryVisibility.VisibleState(ledger, hierarchy, "Rhode"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Gael"));
            Assert.Contains(result.Reveals, r => r.BodyName == "Gael" && r.Reason == DiscoverySetup.HomeWorldReason);
        }

        [Fact]
        public void Other_moons_of_the_home_parent_stay_Unknown()
        {
            var ledger = new DiscoveryLedger();
            Init(ledger, HomeMoon(), "Rhode", GameModeKind.Career);

            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Iota"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Thalia"));
        }

        [Fact]
        public void Home_reveal_changes_nothing_in_a_stock_like_system()
        {
            var ledger = new DiscoveryLedger();
            var result = Init(ledger, Stock(), "Kerbin", GameModeKind.Career);

            Assert.Empty(result.Reveals);
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Mun"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duna"));
        }

        [Fact]
        public void Sandbox_starts_with_everything_Characterized()
        {
            var ledger = new DiscoveryLedger();
            Init(ledger, HomeMoon(), "Rhode", GameModeKind.Sandbox);

            Assert.All(HomeMoon(), b => Assert.Equal(DiscoveryState.Characterized, ledger.Get(b.Name)));
        }

        [Fact]
        public void Registration_reports_every_new_body_and_keeps_saved_progress()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Duna", DiscoveryState.Surveyed);

            var result = Init(ledger, Stock(), "Kerbin", GameModeKind.Career);

            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Duna"));
            Assert.Equal(new[] { "Sun", "Kerbin", "Mun", "Ike" }, result.Defaults.Select(d => d.BodyName));
            Assert.All(result.Defaults, d => Assert.False(d.WasRegistered));
        }

        [Fact]
        public void Overwrite_puts_bodies_back_to_new_game_state()
        {
            var ledger = new DiscoveryLedger();
            Init(ledger, Stock(), "Kerbin", GameModeKind.Career);
            ledger.ForceSet("Duna", DiscoveryState.Surveyed);
            ledger.ForceSet("Mun", DiscoveryState.Unknown);

            var result = Init(ledger, Stock(), "Kerbin", GameModeKind.Career, overwrite: true);

            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Duna"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Mun"));
            Assert.Equal(2, result.Defaults.Count);
            Assert.Equal("Reset Duna: Surveyed -> Unknown", result.Defaults.Single(d => d.BodyName == "Duna").ToString());
        }

        [Fact]
        public void Overwrite_uses_the_game_mode()
        {
            var ledger = new DiscoveryLedger();
            Init(ledger, Stock(), "Kerbin", GameModeKind.Career);

            Init(ledger, Stock(), "Kerbin", GameModeKind.Sandbox, overwrite: true);

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Ike"));
        }

        [Fact]
        public void Vessels_are_revealed_after_the_home_world()
        {
            var ledger = new DiscoveryLedger();
            var result = Init(ledger, HomeMoon(), "Rhode", GameModeKind.Career, vessels: new[] { "Iota" });

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Iota"));
            Assert.Equal(DiscoverySetup.HomeWorldReason, result.Reveals.First().Reason);
            Assert.Equal(DiscoveryVisibility.VesselPresentReason, result.Reveals.Last().Reason);
        }

        // Stock home system with real radii and semi-major axes: Mun is the most prominent moon.
        private static List<BodyDescriptor> StockHomeMoons() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Sun", null, isHomeWorld: false, isRoot: true),
            new BodyDescriptor("Kerbin", "Sun", isHomeWorld: true, isRoot: false),
            new BodyDescriptor("Mun", "Kerbin", isHomeWorld: false, isRoot: false, radius: 200000, semiMajorAxis: 12000000),
            new BodyDescriptor("Minmus", "Kerbin", isHomeWorld: false, isRoot: false, radius: 60000, semiMajorAxis: 47000000),
        };

        [Fact]
        public void New_career_game_hides_the_less_prominent_home_moon()
        {
            var ledger = new DiscoveryLedger();
            Init(ledger, StockHomeMoons(), "Kerbin", GameModeKind.Career);

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Mun"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Minmus"));
        }

        [Fact]
        public void Old_save_keeps_a_home_moon_that_was_already_Characterized()
        {
            // Saved by an earlier version, when every home moon started Characterized: never lowered on load.
            var ledger = new DiscoveryLedger();
            ledger.Register("Minmus", DiscoveryState.Characterized);

            var result = Init(ledger, StockHomeMoons(), "Kerbin", GameModeKind.Career);

            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Minmus"));
            Assert.DoesNotContain(result.Defaults, d => d.BodyName == "Minmus");
        }

        [Fact]
        public void Reset_to_defaults_applies_the_prominent_moon_rule()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Minmus", DiscoveryState.Characterized);
            Init(ledger, StockHomeMoons(), "Kerbin", GameModeKind.Career);

            var result = Init(ledger, StockHomeMoons(), "Kerbin", GameModeKind.Career, overwrite: true);

            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Minmus"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Mun"));
            Assert.Equal("Reset Minmus: Characterized -> Unknown", result.Defaults.Single().ToString());
        }

        [Fact]
        public void Missing_home_world_name_reveals_nothing()
        {
            var ledger = new DiscoveryLedger();
            var bodies = HomeMoon();
            Assert.Empty(DiscoverySetup.RevealHomeWorld(ledger, new BodyHierarchy(bodies), null));
        }

        [Fact]
        public void Registered_change_reads_well_in_the_log()
        {
            Assert.Equal("Registered Iota as Unknown",
                new DefaultChange("Iota", DiscoveryState.Unknown, DiscoveryState.Unknown, false).ToString());
        }
    }
}
