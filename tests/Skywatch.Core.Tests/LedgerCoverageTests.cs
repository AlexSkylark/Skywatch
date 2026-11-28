#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class LedgerCoverageTests
    {
        [Fact]
        public void Reports_nothing_when_every_body_is_registered()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Kerbol", DiscoveryState.Characterized);
            ledger.Register("Gael", DiscoveryState.Unknown);

            Assert.Empty(LedgerCoverage.MissingBodies(ledger, new[] { "Kerbol", "Gael" }));
        }

        [Fact]
        public void Lists_every_missing_body_in_input_order()
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Sun", DiscoveryState.Characterized);

            var missing = LedgerCoverage.MissingBodies(ledger, new[] { "Iota", "Sun", "Duna", "Ceti" });

            Assert.Equal(new List<string> { "Iota", "Duna", "Ceti" }, missing);
        }

        [Fact]
        public void Ignores_duplicates_and_empty_names()
        {
            var ledger = new DiscoveryLedger();
            var missing = LedgerCoverage.MissingBodies(ledger, new[] { "Iota", null, "", "Iota" });
            Assert.Equal(new List<string> { "Iota" }, missing);
        }

        [Fact]
        public void Does_not_change_the_ledger()
        {
            var ledger = new DiscoveryLedger();
            LedgerCoverage.MissingBodies(ledger, new[] { "Iota" });
            Assert.Equal(0, ledger.Count);
        }

        [Fact]
        public void Null_body_list_reports_nothing()
        {
            Assert.Empty(LedgerCoverage.MissingBodies(new DiscoveryLedger(), null));
        }
    }
}
#endif
