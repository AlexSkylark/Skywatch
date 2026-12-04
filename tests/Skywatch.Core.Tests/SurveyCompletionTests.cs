using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Applying a survey's outcome: ledger advance, report order, payments and how the report reads.</summary>
    public class SurveyCompletionTests
    {
        private static SeenSystem Sky() => new SeenSystem(new List<BodyDescriptor>
        {
            new BodyDescriptor("Ciro", null, false, true, 2.6e8, 0, isStar: true),
            new BodyDescriptor("Rhode", "Ciro", true, false, 6e5, 1.36e10),
            new BodyDescriptor("Gael", "Ciro", false, false, 3.2e5, 2.0e10),
            new BodyDescriptor("Iota", "Gael", false, false, 1.3e5, 3.2e6),
            new BodyDescriptor("Mun", "Rhode", false, false, 2e5, 1.2e7),
            new BodyDescriptor("Duplex", "Ciro", false, false, 3e6, 1.2e12, isPoint: true),
            new BodyDescriptor("Duplex A", "Duplex", false, false, 6e7, 1e9, isStar: true),
            new BodyDescriptor("Duplex B", "Duplex", false, false, 3e7, 1e9, isStar: true),
        });

        private static DiscoveryLedger Ledger(SeenSystem system)
        {
            var ledger = new DiscoveryLedger();
            foreach (var body in system.Real) ledger.Register(body.Name, DiscoveryState.Unknown);
            ledger.ForceSet("Ciro", DiscoveryState.Characterized);
            ledger.ForceSet("Rhode", DiscoveryState.Characterized);
            return ledger;
        }

        private static SurveyOutcome Outcome(params ConfirmedTarget[] confirmed) =>
            new SurveyOutcome(confirmed.ToList(), 0, false, 10);

        private static SurveyApplication Apply(SurveyOutcome outcome, DiscoveryLedger ledger, SeenSystem system,
            bool anyBefore, List<string> paid)
        {
            return SurveyCompletion.Apply(outcome, ledger, system.SeenHierarchy, system, anyBefore, id =>
            {
                paid.Add(id);
                return new Reward(2, 0.5);
            });
        }

        [Fact]
        public void Each_confirmed_body_becomes_Resolved_and_is_paid_once()
        {
            var system = Sky();
            var ledger = Ledger(system);
            var paid = new List<string>();

            var result = Apply(Outcome(new ConfirmedTarget("Gael", 4, 2), new ConfirmedTarget("Mun", 6, 1)), ledger, system,
                false, paid);

            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Gael"));
            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Mun"));
            Assert.Equal(new[] { "Gael", "Mun" }, paid);
            Assert.Equal(new[] { "Gael", "Mun" }, result.Lines.Select(l => l.BodyName));
            Assert.Equal(4, result.Science);
            Assert.Equal(1, result.Reputation);
        }

        [Fact]
        public void A_parent_confirmed_with_its_moon_comes_first_and_is_paid_first()
        {
            var system = Sky();
            var ledger = Ledger(system);
            var paid = new List<string>();

            var result = Apply(Outcome(new ConfirmedTarget("Iota", 5, 1), new ConfirmedTarget("Gael", 6, 1)), ledger, system,
                false, paid);

            Assert.Equal(new[] { "Gael", "Iota" }, paid);
            Assert.Equal(new[] { "Gael", "Iota" }, result.Lines.Select(l => l.BodyName));
            Assert.Equal("Gael", result.Lines[1].ParentName);
            Assert.False(result.Lines[1].ParentIsStar);
            Assert.True(result.Lines[0].ParentIsStar);
        }

        [Fact]
        public void A_body_already_charted_by_other_means_gets_no_line_and_no_payment()
        {
            var system = Sky();
            var ledger = Ledger(system);
            ledger.ForceSet("Gael", DiscoveryState.Surveyed);
            var paid = new List<string>();

            var result = Apply(Outcome(new ConfirmedTarget("Gael", 4, 2), new ConfirmedTarget("Mun", 6, 1)), ledger, system,
                true, paid);

            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Gael"));
            Assert.Equal(new[] { "Mun" }, paid);
            Assert.Equal(new[] { "Mun" }, result.Lines.Select(l => l.BodyName));
            Assert.Equal(2, result.Science);
        }

        [Fact]
        public void Two_stars_of_a_pair_found_together_both_read_known()
        {
            var system = Sky();
            var ledger = Ledger(system);

            var result = Apply(Outcome(new ConfirmedTarget("Duplex A", null), new ConfirmedTarget("Duplex B", null)), ledger,
                system, true, new List<string>());

            Assert.All(result.Lines, l => Assert.Equal(BinarySign.Known, l.Binary));
        }

        [Fact]
        public void Nothing_confirmed_reads_nothing_new_and_pays_nothing()
        {
            var system = Sky();
            var paid = new List<string>();

            var result = Apply(Outcome(), Ledger(system), system, false, paid);

            Assert.Empty(result.Lines);
            Assert.Empty(paid);
            Assert.Equal(0, result.Science);
            Assert.Equal(ReportOutcome.NothingNew, result.Outcome);
        }

        [Fact]
        public void Only_bodies_that_advanced_count_for_the_outcome()
        {
            var system = Sky();
            var ledger = Ledger(system);
            ledger.ForceSet("Gael", DiscoveryState.Resolved);

            var result = Apply(Outcome(new ConfirmedTarget("Gael", 4, 2)), ledger, system, false, new List<string>());

            Assert.Equal(ReportOutcome.NothingNew, result.Outcome);
        }

        [Theory]
        [InlineData(0, false, ReportOutcome.NothingNew)]
        [InlineData(0, true, ReportOutcome.NothingNew)]
        [InlineData(1, false, ReportOutcome.FirstDiscovery)]
        [InlineData(2, true, ReportOutcome.Discovery)]
        public void The_first_report_with_a_body_reads_as_the_first_discovery(int count, bool anyBefore, ReportOutcome expected)
        {
            Assert.Equal(expected, SurveyCompletion.OutcomeOf(count, anyBefore));
        }
    }
}
