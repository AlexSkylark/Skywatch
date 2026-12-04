using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Activities;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-survey-surroundings, tests 14 (activities and saves), 16 (report model) and 17 (rewards).</summary>
    public class ObservatoryStateTests
    {
        private static readonly SkywatchSettings Settings = SkywatchSettings.Defaults;
        private const string Ksc = "ksc-observatory";
        private static readonly string[] Known = { Ksc };

        private static SurveyInstrument Instrument(double speed = 1) =>
            new SurveyInstrument(Ksc, new ObservationCapability(1, speed, 1, ObservationTypes.WideFieldSurvey));

        [Fact]
        public void Survey_lasts_base_days_divided_by_speed()
        {
            var state = new ObservatoryState(99);
            var a = state.Start(ActivityKinds.SurveySurroundings, "Rhode", new[] { Instrument(2) }, 1000, 4, 21600);

            Assert.Equal(1000 + 4 * 21600 / 2.0, a.EndUT);
            Assert.Equal(StableHash.ActivitySeed(99, 1), a.Seed);
        }

        [Fact]
        public void One_activity_per_instrument_and_completed_once()
        {
            var state = new ObservatoryState(1);
            var a = state.Start(ActivityKinds.SurveySurroundings, "Rhode", new[] { Instrument() }, 0, 4, 21600);

            Assert.Null(state.Start(ActivityKinds.SurveySurroundings, "Rhode", new[] { Instrument() }, 0, 4, 21600));
            Assert.True(state.Remove(a));
            Assert.False(state.Remove(a));
            Assert.NotNull(state.Start(ActivityKinds.SurveySurroundings, "Rhode", new[] { Instrument() }, 0, 4, 21600));
        }

        [Fact]
        public void Export_and_load_round_trip()
        {
            var state = new ObservatoryState(123456789) { Level = 2 };
            var a = state.Start(ActivityKinds.SurveySurroundings, "Rhode", new[] { Instrument(1.5) }, 100, 4, 21600);
            a.AlarmId = 77;
            a.FailedAttempts = 1;
            state.AddReport(new ActivityReport(50, ActivityKinds.SurveySurroundings, "Rhode", new[] { Ksc },
                new[] { new ReportLine("Luma", "Rhode", -7.25, 8.25, true) }, 1, true, 1, ReportOutcome.FirstDiscovery, 3.0, 7.5, 86400,
                ulong.MaxValue));

            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(state.Export(), 5, Known, warnings);

            Assert.Empty(warnings);
            Assert.Equal(123456789UL, loaded.GameSeed);
            Assert.Equal(2, loaded.Level);
            Assert.True(loaded.AnyDiscovery);
            var la = Assert.Single(loaded.Activities);
            Assert.Equal(a.Number, la.Number);
            Assert.Equal(a.EndUT, la.EndUT);
            Assert.Equal(a.Seed, la.Seed);
            Assert.Equal(77u, la.AlarmId);
            Assert.Equal(1, la.FailedAttempts);
            Assert.Equal(1.5, la.Instruments[0].Capability.Speed);
            var report = Assert.Single(loaded.Log);
            Assert.Equal("Luma", report.Lines[0].BodyName);
            Assert.Equal(-7.25, report.Lines[0].Magnitude);
            Assert.Equal(ReportOutcome.FirstDiscovery, report.Outcome);
            Assert.True(report.FaintSignals);
            Assert.Equal(1, report.MoreDetected);
            Assert.Equal(86400, report.DurationSeconds);
            Assert.Equal(ulong.MaxValue, report.Seed);
            Assert.Equal(8.25, report.Lines[0].Margin);
            Assert.True(report.Lines[0].ParentIsStar);
            Assert.Equal(2, loaded.NextActivityNumber);
        }

        [Fact]
        public void Missing_data_gives_defaults()
        {
            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(null, 42, Known, warnings); // a v0.01 save

            Assert.Empty(warnings);
            Assert.Equal(42UL, loaded.GameSeed);
            Assert.Equal(1, loaded.Level);
            Assert.Empty(loaded.Activities);
            Assert.Empty(loaded.Log);
        }

        [Fact]
        public void Corrupted_values_are_skipped_with_warnings()
        {
            var node = new DataNode(ObservatoryState.NodeName).Add("gameSeed", "x").Add("level", "0");
            node.AddNode(new DataNode("ACTIVITY").Add("number", "1").Add("kind", "survey-surroundings").Add("startUT", "10").Add("endUT", "5").Add("seed", "1"));
            node.AddNode(new DataNode("ACTIVITY").Add("number", "2").Add("kind", "survey-surroundings").Add("startUT", "0").Add("endUT", "5").Add("seed", "1")
                .AddNode(new DataNode("INSTRUMENT").Add("id", "lost-telescope").Add("reach", "1").Add("speed", "1").Add("capacity", "1")));
            node.AddNode(new DataNode("REPORT").Add("ut", "NaN"));

            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(node, 7, Known, warnings);

            Assert.Equal(7UL, loaded.GameSeed);
            Assert.Equal(1, loaded.Level);
            Assert.Empty(loaded.Activities);
            Assert.Empty(loaded.Log);
            Assert.Equal(5, warnings.Count); // seed, level, end < start, unknown instrument, report
        }

        [Fact]
        public void Log_keeps_the_last_ten_newest_first()
        {
            var state = new ObservatoryState(1);
            for (var i = 0; i < 12; i++)
                state.AddReport(new ActivityReport(i, ActivityKinds.SurveySurroundings, "Rhode", null, null, 0, false, 1, ReportOutcome.NothingNew, 0, 0));

            Assert.Equal(ObservatoryState.LogCapacity, state.Log.Count);
            Assert.Equal(11, state.Log[0].UT);
            Assert.False(state.AnyDiscovery);
        }

        [Fact]
        public void A_report_saved_without_seed_and_margins_loads_with_none()
        {
            var node = new DataNode(ObservatoryState.NodeName);
            var report = new DataNode("REPORT").Add("ut", "50").Add("region", "Rhode").Add("reach", "1");
            report.AddNode(new DataNode("LINE").Add("body", "Luma").Add("parent", "Rhode").Add("magnitude", "0.5"));
            node.AddNode(report);

            var loaded = Assert.Single(ObservatoryState.Load(node, 5, Known, new List<string>()).Log);

            Assert.Null(loaded.Seed);
            Assert.Null(loaded.Lines[0].Margin);
            Assert.False(loaded.Lines[0].ParentIsStar);
            Assert.Equal(VariantSet.SeenNearLimit, ReportRules.Choose(loaded).Lines[0].Seen); // 1 − 0.5
        }

        [Fact]
        public void Report_model_has_no_profile_fields_and_carries_the_reach()
        {
            var lineProperties = typeof(ReportLine).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray();
            // Binary is the sign of a star that shares a point (never a profile); it is saved with the line.
            Assert.Equal(new[] { "Binary", "BodyName", "Magnitude", "Margin", "ParentIsStar", "ParentName" }, lineProperties);

            var empty = new ActivityReport(0, ActivityKinds.SurveySurroundings, "Rhode", null, null, 0, false, 1, ReportOutcome.NothingNew, 0, 0);
            Assert.Empty(empty.Lines);
            Assert.Equal(1, empty.Reach);
            Assert.Equal(0, empty.DurationSeconds); // unknown, as in saves written before it was stored
            Assert.Null(empty.Seed);
        }

        [Fact]
        public void Rewards_pay_the_stage_share_and_reputation_in_career()
        {
            var r = Rewards.ForStage(DiscoveryState.Resolved, 7, GameModeKind.Career, 1, 1, Settings, GameOptions.Defaults);
            Assert.Equal(10.5, r.Science);      // 15 × 7 × 10%
            Assert.Equal(21, r.Reputation);     // 3 × 7

            Assert.Equal(31.5, Rewards.ForStage(DiscoveryState.Surveyed, 7, GameModeKind.Career, 1, 1, Settings, GameOptions.Defaults).Science);
            Assert.Equal(63, Rewards.ForStage(DiscoveryState.Characterized, 7, GameModeKind.Career, 1, 1, Settings, GameOptions.Defaults).Science);
            Assert.Equal(0, Rewards.ForStage(DiscoveryState.Surveyed, 7, GameModeKind.Career, 1, 1, Settings, GameOptions.Defaults).Reputation);
        }

        [Fact]
        public void Science_mode_gets_science_only_and_sandbox_nothing()
        {
            var science = Rewards.ForStage(DiscoveryState.Resolved, 7, GameModeKind.Science, 1, 1, Settings, GameOptions.Defaults);
            Assert.Equal(10.5, science.Science);
            Assert.Equal(0, science.Reputation);

            var sandbox = Rewards.ForStage(DiscoveryState.Resolved, 7, GameModeKind.Sandbox, 1, 1, Settings, GameOptions.Defaults);
            Assert.Equal(0, sandbox.Science);
            Assert.Equal(0, sandbox.Reputation);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0.0)]
        [InlineData(-2.0)]
        [InlineData(double.NaN)]
        public void Missing_science_value_uses_the_default(double? raw)
        {
            var r = Rewards.ForStage(DiscoveryState.Resolved, raw, GameModeKind.Career, 1, 1, Settings, GameOptions.Defaults);
            Assert.Equal(1.5, r.Science);   // 15 × 1 × 10%
            Assert.Equal(3, r.Reputation);
        }

        [Fact]
        public void Difficulty_multipliers_scale_both_rewards()
        {
            var r = Rewards.ForStage(DiscoveryState.Resolved, 7, GameModeKind.Career, 0.5, 2, Settings, GameOptions.Defaults);
            Assert.Equal(5.3, r.Science);   // 10.5 × 0.5 = 5.25, rounded to one decimal
            Assert.Equal(42, r.Reputation);
        }
    }
}
