using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using Skywatch.Core.Observation;
using Skywatch.Core.Options;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// docs/specs/v0.1-points.md, tests 15 and 16: the readers that take a body name from the game (contract filter,
    /// archive, region history) judge a point by its derived state, and an activity on a point is stopped on load.
    /// </summary>
    public class PointReadersTests
    {
        private static BodyDescriptor Root(string name) =>
            new BodyDescriptor(name, null, false, true, 2.6e8, 0, isStar: true);

        private static BodyDescriptor Point(string name, string parent) =>
            new BodyDescriptor(name, parent, false, false, 3e6, 1e12, isPoint: true);

        private static BodyDescriptor StarOf(string name, string parent, double radius) =>
            new BodyDescriptor(name, parent, false, false, radius, 1e9, isStar: true);

        private static BodyDescriptor Body(string name, string parent, bool home = false) =>
            new BodyDescriptor(name, parent, home, false, 6e5, 1.4e10);

        /// <summary>A binary behind a point, an empty point, and a home planet.</summary>
        private static SeenSystem Sky() => new SeenSystem(new List<BodyDescriptor>
        {
            Root("Ciro"), Body("Limnus", "Ciro", home: true),
            Point("Duplex", "Ciro"), StarOf("Duplex A", "Duplex", 6e7), StarOf("Duplex B", "Duplex", 3e7),
            Point("Void", "Ciro"),
        });

        private static DiscoveryLedger Ledger(SeenSystem system, params (string, DiscoveryState)[] set)
        {
            var ledger = new DiscoveryLedger();
            foreach (var body in system.Real) ledger.Register(body.Name, DiscoveryState.Unknown);
            ledger.ForceSet("Ciro", DiscoveryState.Characterized);
            ledger.ForceSet("Limnus", DiscoveryState.Characterized);
            foreach (var (name, state) in set) ledger.ForceSet(name, state);
            return ledger;
        }

        private static readonly GameOptions Defaults = GameOptions.Defaults;

        // ---------------- Contract filter ----------------

        private static List<FilterBody> Bodies(SeenSystem system) =>
            system.Real.Select(b => new FilterBody(b.Name, b.Name)).ToList();

        private static FilterDecision Decide(SeenSystem system, DiscoveryLedger ledger, params string[] fields) =>
            ContractFilterRule.Decide(new ContractFacts(ContractStage.Offered, fields, null, DiscoveryState.Characterized),
                ledger, system, Bodies(system), GameModeKind.Career, Defaults);

        [Fact]
        public void An_offer_naming_an_empty_point_is_always_removed()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Void", DiscoveryState.Characterized));

            var decision = Decide(system, ledger, "Void");

            Assert.True(decision.Remove);
            Assert.Equal("Void", decision.Hidden.BodyName);
            Assert.Equal(DiscoveryState.Unknown, decision.Hidden.VisibleState);
        }

        [Fact]
        public void An_offer_naming_a_point_whose_children_are_Characterized_passes()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Characterized));

            Assert.False(Decide(system, ledger, "Duplex").Remove);
        }

        [Fact]
        public void An_offer_naming_a_point_with_only_a_Resolved_child_is_removed()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved));

            var decision = Decide(system, ledger, "Duplex");

            Assert.True(decision.Remove);
            Assert.Equal(DiscoveryState.Resolved, decision.Hidden.VisibleState);
        }

        [Fact]
        public void A_point_is_never_reported_as_not_in_the_system()
        {
            var system = Sky();

            var decision = Decide(system, Ledger(system), "Duplex");

            Assert.Empty(decision.UnknownBodies);
        }

        // ---------------- Archive ----------------

        private static ArchiveView Archive(SeenSystem system, DiscoveryLedger ledger, params string[] rows)
        {
            var list = rows.Select(r => new ArchiveRow(r, r == "Ciro" ? -1 : 0)).ToList();
            return ArchiveVisibility.Evaluate(list, null, ledger, system, GameModeKind.Career, Defaults);
        }

        [Fact]
        public void The_archive_has_no_row_for_a_point_while_it_is_Unknown()
        {
            var system = Sky();

            var view = Archive(system, Ledger(system), "Ciro", "Duplex");

            Assert.Equal(new[] { true, false }, view.RowListed);
            Assert.Empty(view.NotInHierarchy);
        }

        [Fact]
        public void The_archive_lists_a_point_with_a_neutral_icon_at_Resolved_and_the_real_one_from_Surveyed()
        {
            var system = Sky();

            var resolved = Archive(system, Ledger(system, ("Duplex A", DiscoveryState.Resolved)), "Ciro", "Duplex");
            Assert.Equal(new[] { true, true }, resolved.RowListed);
            Assert.Equal(new[] { true, false }, resolved.RowRealIcon);

            var surveyed = Archive(system, Ledger(system, ("Duplex A", DiscoveryState.Surveyed)), "Ciro", "Duplex");
            Assert.Equal(new[] { true, true }, surveyed.RowRealIcon);
        }

        [Fact]
        public void Subjects_about_a_point_follow_its_row()
        {
            var system = Sky();
            var ledger = Ledger(system);
            var rows = new List<ArchiveRow>();

            var hidden = ArchiveVisibility.Evaluate(rows, new[] { "Duplex", "Limnus" }, ledger, system,
                GameModeKind.Career, Defaults);
            Assert.Equal(new[] { false, true }, hidden.SubjectShown);

            ledger.ForceSet("Duplex A", DiscoveryState.Resolved);
            var shown = ArchiveVisibility.Evaluate(rows, new[] { "Duplex", "Limnus" }, ledger, system,
                GameModeKind.Career, Defaults);
            Assert.Equal(new[] { true, true }, shown.SubjectShown);
        }

        [Fact]
        public void A_body_the_system_does_not_have_is_still_left_as_given_and_flagged()
        {
            var system = Sky();

            var view = Archive(system, Ledger(system), "Ciro", "Nowhere");

            Assert.Equal(new[] { true, true }, view.RowListed);
            Assert.Equal(new[] { "Nowhere" }, view.NotInHierarchy);
        }

        // ---------------- Region history ----------------

        [Fact]
        public void An_old_report_that_names_a_point_shows_it_only_from_its_derived_state()
        {
            var system = Sky();
            var history = new RegionHistory();
            var report = new ActivityReport(50, ActivityKinds.SurveySurroundings, "Ciro", new[] { "ksc-observatory" },
                new[] { new ReportLine("Duplex", "Ciro", -7.25, 8.25, true), new ReportLine("Limnus", "Ciro", -7.25, 8.25, true) },
                1, true, 1, ReportOutcome.FirstDiscovery, 3.0, 7.5, 86400, 1UL);
            history.Record(report);

            var before = history.Line(SectorKeys.Surroundings, Ledger(system), system, 100, 21600);
            Assert.Equal(new[] { "Limnus" }, before.Names);

            var after = history.Line(SectorKeys.Surroundings,
                Ledger(system, ("Duplex A", DiscoveryState.Resolved)), system, 100, 21600);
            Assert.Equal(new[] { "Duplex", "Limnus" }, after.Names);
        }

        // ---------------- Activities ----------------

        private static SurveyInstrument Instrument() =>
            new SurveyInstrument("ksc-observatory", new ObservationCapability(1, 1, 1, ObservationTypes.WideFieldSurvey));

        [Fact]
        public void An_activity_saved_on_a_point_is_stopped_and_refunded_in_Career()
        {
            var system = Sky();
            var state = new ObservatoryState(1);
            var onPoint = state.StartOnBody(ActivityKinds.Observe, "Duplex", new[] { Instrument() }, 0, 100, 0, 1);
            onPoint.Cost = 5000;

            var cancelled = PointTargets.CancelRunning(state, system, GameModeKind.Career);

            var one = Assert.Single(cancelled);
            Assert.Same(onPoint, one.Activity);
            Assert.Equal(5000, one.Refund);
            Assert.Empty(state.Activities);
        }

        [Fact]
        public void Science_mode_gives_nothing_back_and_ordinary_activities_stay()
        {
            var system = Sky();
            var state = new ObservatoryState(1);
            var onPoint = state.StartOnBody(ActivityKinds.Observe, "Duplex", new[] { Instrument() }, 0, 100, 0, 1);
            onPoint.Cost = 5000;
            var other = new SurveyInstrument("other", new ObservationCapability(1, 1, 1, ObservationTypes.WideFieldSurvey));
            var onBody = state.StartOnBody(ActivityKinds.Observe, "Duplex A", new[] { other }, 0, 100, 0, 1);

            var cancelled = PointTargets.CancelRunning(state, system, GameModeKind.Science);

            Assert.Equal(0, Assert.Single(cancelled).Refund);
            Assert.Same(onBody, Assert.Single(state.Activities));
        }

        [Fact]
        public void Nothing_is_cancelled_without_points_or_a_state()
        {
            var state = new ObservatoryState(1);
            state.StartOnBody(ActivityKinds.Observe, "Limnus", new[] { Instrument() }, 0, 100, 0, 1);

            Assert.Empty(PointTargets.CancelRunning(state, new SeenSystem(null), GameModeKind.Career));
            Assert.Empty(PointTargets.CancelRunning(null, Sky(), GameModeKind.Career));
            Assert.Single(state.Activities);
        }
    }
}
