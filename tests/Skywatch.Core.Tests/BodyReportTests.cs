using System;
using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Observation;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-observe-study, tests 9, 14 and 15: saves, report model and variants.</summary>
    public class BodyReportTests
    {
        private const string Ksc = "ksc-observatory";
        private static readonly string[] Known = { Ksc };
        private static readonly string[] Bodies = { "Vesta", "Luma" };

        private static SurveyInstrument[] Instruments() =>
            new[] { new SurveyInstrument(Ksc, new ObservationCapability(1, 1, 1, ObservationTypes.All)) };

        private static Activity Start(ObservatoryState state, string kind = ActivityKinds.Observe,
            double? magnitude = -2, double? margin = 3) =>
            state.StartOnBody(kind, "Vesta", Instruments(), 100, 600, magnitude, margin);

        private static ObservatoryState RoundTrip(ObservatoryState state, out List<string> warnings)
        {
            warnings = new List<string>();
            return ObservatoryState.Load(state.Export(), 1, Known, warnings, Bodies);
        }

        private static BodyProfile Profile() =>
            new BodyProfile(false, true, 3, true, false, new Terrain("Highlands", 45));

        [Theory]
        [InlineData(ActivityKinds.Observe)]
        [InlineData(ActivityKinds.Study)]
        public void A_running_activity_survives_a_save(string kind)
        {
            var state = new ObservatoryState(5);
            Start(state, kind);

            var a = Assert.Single(RoundTrip(state, out var warnings).Activities);

            Assert.Empty(warnings);
            Assert.Equal(kind, a.Kind);
            Assert.Equal("Vesta", a.TargetBody);
            Assert.Equal(-2, a.Magnitude);
            Assert.Equal(3, a.Margin);
            Assert.Equal(700, a.EndUT);
        }

        [Fact]
        public void A_star_keeps_no_magnitude_and_an_infinite_margin_is_not_saved()
        {
            var state = new ObservatoryState(5);
            Start(state, magnitude: null, margin: double.PositiveInfinity);

            var a = Assert.Single(RoundTrip(state, out var warnings).Activities);

            Assert.Empty(warnings);
            Assert.Null(a.Magnitude);
            Assert.Null(a.Margin);
        }

        [Fact]
        public void A_slice_one_save_loads_unchanged()
        {
            var state = new ObservatoryState(5);
            state.Start(ActivityKinds.SurveySurroundings, "Rhode", Instruments(), 0, 4, 100);
            var node = state.Export();
            Assert.Null(node.NodesNamed("ACTIVITY").Single().Get("target"));

            var warnings = new List<string>();
            var a = Assert.Single(ObservatoryState.Load(node, 1, Known, warnings, Bodies).Activities);

            Assert.Empty(warnings);
            Assert.Null(a.TargetBody);
            Assert.Equal("Rhode", a.Region);
        }

        private static DataNode ActivityNode(string kind, string target)
        {
            var activity = new DataNode("ACTIVITY").Add("number", "1").Add("kind", kind).Add("startUT", "0")
                .Add("endUT", "5").Add("seed", "1");
            if (target != null) activity.Add("target", target);
            activity.AddNode(new DataNode("INSTRUMENT").Add("id", Ksc).Add("reach", "1").Add("speed", "1")
                .Add("capacity", "1"));
            return new DataNode(ObservatoryState.NodeName).Add("gameSeed", "1").AddNode(activity);
        }

        [Theory]
        [InlineData("spectroscopy-v9", "Vesta", "unknown kind")]
        [InlineData(ActivityKinds.Observe, null, "no target")]
        [InlineData(ActivityKinds.Study, "Gone", "does not exist")]
        public void Unusable_activities_are_dropped_with_a_warning(string kind, string target, string expected)
        {
            var warnings = new List<string>();

            var loaded = ObservatoryState.Load(ActivityNode(kind, target), 1, Known, warnings, Bodies);

            Assert.Empty(loaded.Activities);
            Assert.Contains(expected, Assert.Single(warnings));
        }

        [Fact]
        public void An_observe_report_keeps_the_profile_it_showed()
        {
            var state = new ObservatoryState(5);
            state.AddReport(ActivityReport.ForBody(Start(state), false, "Ciro", true, 9, Profile()));

            var report = Assert.Single(RoundTrip(state, out var warnings).Log);

            Assert.Empty(warnings);
            Assert.Equal(ReportOutcome.Completed, report.Outcome);
            Assert.Equal("Vesta", report.TargetBody);
            Assert.Equal("Ciro", report.TargetParent);
            Assert.True(report.ParentIsStar);
            Assert.Equal(-2, report.Magnitude);
            Assert.Equal(600, report.DurationSeconds);
            Assert.Equal(9, report.Science);
            Assert.Equal("R3a", report.Profile.Code);
            Assert.Equal("Highlands", report.Profile.Terrain.Name);
            Assert.Equal(45, report.Profile.Terrain.SharePercent);
            Assert.True(report.Profile.HasSolidSurface);
        }

        [Fact]
        public void A_study_report_carries_no_profile_and_a_stopped_one_no_reward()
        {
            var state = new ObservatoryState(5);
            var study = Start(state, ActivityKinds.Study);
            state.AddReport(ActivityReport.ForBody(study, false, "Ciro", true, 18, Profile()));
            state.AddReport(ActivityReport.Stopped(study, 300));

            var log = RoundTrip(state, out _).Log;

            Assert.Equal(ReportOutcome.Stopped, log[0].Outcome);
            Assert.Equal(0, log[0].Science);
            Assert.Equal(0, log[0].Reputation);
            Assert.Equal(300, log[0].UT);
            Assert.Equal("Vesta", log[0].TargetBody);
            Assert.Null(log[0].Profile);
            Assert.Null(log[1].Profile);
            Assert.False(state.AnyDiscovery);
        }

        private static ActivityReport Report(string kind, ulong seed, double? magnitude = -2, double? margin = 3,
            bool star = false, bool parentIsStar = true)
        {
            var activity = new Activity(1, kind, "", Instruments(), 0, 600, seed)
            {
                TargetBody = "Vesta",
                Magnitude = magnitude,
                Margin = margin,
            };
            return ActivityReport.ForBody(activity, star, "Ciro", parentIsStar, 0, null);
        }

        [Theory]
        [InlineData(-2.0, 0.5, VariantSet.ObserveNearLimit)]
        [InlineData(-2.0, 3.0, VariantSet.ObserveClear)]
        [InlineData(-7.0, 8.0, VariantSet.ObserveVeryBright)]
        [InlineData(null, null, VariantSet.ObserveClear)] // a star
        public void Observe_sentences_follow_the_margin_band(double? magnitude, double? margin, VariantSet expected)
        {
            var chosen = ReportRules.ChooseForBody(Report(ActivityKinds.Observe, 3, magnitude, margin));

            Assert.Equal(expected, chosen.Set);
        }

        [Fact]
        public void Study_sentences_follow_the_role_and_a_star_has_a_fixed_one()
        {
            Assert.Equal(VariantSet.StudyPlanet, ReportRules.ChooseForBody(Report(ActivityKinds.Study, 3)).Set);
            Assert.Equal(VariantSet.StudyMoon,
                ReportRules.ChooseForBody(Report(ActivityKinds.Study, 3, parentIsStar: false)).Set);
            Assert.Null(ReportRules.ChooseForBody(Report(ActivityKinds.Study, 3, star: true)).Set);
        }

        [Fact]
        public void Choices_come_from_the_seed_the_body_and_the_part()
        {
            var report = Report(ActivityKinds.Observe, 77);

            var chosen = ReportRules.ChooseForBody(report);

            Assert.Equal(StableHash.Index(77, "Vesta", "how", ReportRules.VariantCount), chosen.Index);
            Assert.Equal(StableHash.Index(77, "", "closing", ReportRules.VariantCount), chosen.Closing);
            Assert.Equal(StableHash.Index(77, "Vesta", "fixed", ReportRules.VariantCount),
                ReportRules.ChooseForBody(Report(ActivityKinds.Study, 77)).Index);
        }

        [Fact]
        public void A_report_without_seed_derives_one_from_its_time()
        {
            var report = new ActivityReport(500, ActivityKinds.Observe, "", null, null, 0, false, 1,
                ReportOutcome.Completed, 0, 0);

            Assert.Equal(StableHash.Index(ReportRules.Seed(report), "", "closing", ReportRules.VariantCount),
                ReportRules.ChooseForBody(report).Closing);
        }

        [Fact]
        public void Every_set_has_three_plain_and_two_lighter_variants()
        {
            Assert.Equal(3, ReportRules.PlainVariants);
            Assert.Equal(2, ReportRules.KerbalVariants);
            // The ten of slice 1 and 2, plus the two binary-star sets (docs/specs/v0.1-points.md).
            Assert.Equal(12, Enum.GetValues(typeof(VariantSet)).Length);
        }
    }
}
