using System;
using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Survey
{
    /// <summary>What applying a survey's outcome did: the report's lines, what was paid and how the report reads.</summary>
    public sealed class SurveyApplication
    {
        public SurveyApplication(IList<ReportLine> lines, double science, double reputation, ReportOutcome outcome)
        {
            Lines = lines;
            Science = science;
            Reputation = reputation;
            Outcome = outcome;
        }

        /// <summary>One line per body that reached Resolved, in report order, with its binary sign.</summary>
        public IList<ReportLine> Lines { get; }

        public double Science { get; }
        public double Reputation { get; }
        public ReportOutcome Outcome { get; }
    }

    /// <summary>
    /// Applies a survey's confirmations to the ledger: each confirmed body advances to Resolved in report order (a parent before
    /// its own moon), and only the bodies that did advance get a line and a payment. Bodies charted by other means meanwhile are
    /// skipped. Binary signs are given once every confirmation is applied, so two stars of a pair found together both read "known".
    /// </summary>
    public static class SurveyCompletion
    {
        /// <param name="anyDiscoveryBefore">Whether an earlier report already confirmed a body (the first one reads differently).</param>
        /// <param name="pay">Pays one body's Resolved rewards and returns what was paid; called once per advanced body, in order.</param>
        public static SurveyApplication Apply(SurveyOutcome outcome, DiscoveryLedger ledger, BodyHierarchy hierarchy,
            SeenSystem system, bool anyDiscoveryBefore, Func<string, Reward> pay)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (hierarchy == null) throw new ArgumentNullException(nameof(hierarchy));
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (pay == null) throw new ArgumentNullException(nameof(pay));

            var lines = new List<ReportLine>();
            double science = 0, reputation = 0;
            var home = new HomeSystem(hierarchy, system.Seen);
            foreach (var confirmed in ReportRules.Order(outcome.Confirmed, hierarchy))
            {
                if (!ledger.TryAdvance(confirmed.Id, DiscoveryState.Resolved)) continue;
                var parent = hierarchy.GetParent(confirmed.Id);
                lines.Add(new ReportLine(confirmed.Id, parent, confirmed.Magnitude, confirmed.Margin, home.IsStar(parent)));
                var paid = pay(confirmed.Id);
                science += paid.Science;
                reputation += paid.Reputation;
            }

            var signed = BinaryStars.WithSigns(lines, ledger, system);
            return new SurveyApplication(signed, science, reputation, OutcomeOf(signed.Count, anyDiscoveryBefore));
        }

        public static ReportOutcome OutcomeOf(int confirmedCount, bool anyDiscoveryBefore) =>
            confirmedCount == 0 ? ReportOutcome.NothingNew
            : anyDiscoveryBefore ? ReportOutcome.Discovery : ReportOutcome.FirstDiscovery;
    }
}
