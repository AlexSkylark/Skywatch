#if DEBUG
using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Diagnostics
{
    /// <summary>Self-test helper: which bodies the game reports that the ledger does not know.</summary>
    public static class LedgerCoverage
    {
        /// <summary>
        /// Every name in <paramref name="bodyNames"/> that is not registered in the ledger, in input order,
        /// without duplicates. Null/empty names are ignored. Read-only: the ledger is never changed.
        /// </summary>
        public static IList<string> MissingBodies(DiscoveryLedger ledger, IEnumerable<string> bodyNames)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            var missing = new List<string>();
            if (bodyNames == null) return missing;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in bodyNames)
            {
                if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                if (!ledger.IsRegistered(name)) missing.Add(name);
            }
            return missing;
        }
    }
}
#endif
