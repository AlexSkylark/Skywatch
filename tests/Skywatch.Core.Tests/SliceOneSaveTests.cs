using System.Collections.Generic;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// The OBSERVATORY node exactly as slice 1 wrote it (copied from a game saved by that version), with one report in
    /// the log and a survey running. Later versions must keep loading it unchanged.
    /// </summary>
    public class SliceOneSaveTests
    {
        private const string Ksc = "ksc-observatory";

        private static DataNode Saved()
        {
            var node = new DataNode(ObservatoryState.NodeName)
                .Add("gameSeed", "17507526717863773234")
                .Add("nextActivity", "3")
                .Add("level", "1")
                .Add("anyDiscovery", "True");
            node.AddNode(new DataNode("ACTIVITY")
                .Add("number", "2")
                .Add("kind", "survey-surroundings")
                .Add("region", "Kerbin")
                .Add("startUT", "11.019999999999854")
                .Add("endUT", "86411.02")
                .Add("seed", "17380565176580264065")
                .Add("failedAttempts", "0")
                .Add("alarmId", "3341759703")
                .AddNode(new DataNode("INSTRUMENT")
                    .Add("id", Ksc).Add("reach", "1").Add("speed", "1").Add("capacity", "1")));
            node.AddNode(new DataNode("REPORT")
                .Add("ut", "7.9999999999999174")
                .Add("kind", "survey-surroundings")
                .Add("region", "Kerbin")
                .Add("instruments", Ksc)
                .Add("more", "0")
                .Add("faint", "False")
                .Add("reach", "1")
                .Add("outcome", "FirstDiscovery")
                .Add("science", "3.8")
                .Add("reputation", "7.5")
                .Add("duration", "86400")
                .Add("seed", "1166136509838301858")
                .AddNode(new DataNode("LINE")
                    .Add("body", "Minmus").Add("parent", "Kerbin").Add("magnitude", "-7.0951132838578479")
                    .Add("margin", "8.0951132838578488").Add("parentIsStar", "False")));
            return node;
        }

        [Fact]
        public void The_running_survey_and_its_log_load_without_warnings()
        {
            var warnings = new List<string>();

            var state = ObservatoryState.Load(Saved(), 1, new[] { Ksc }, warnings, new[] { "Kerbin", "Minmus" });

            Assert.Empty(warnings);
            Assert.Equal(17507526717863773234UL, state.GameSeed);
            Assert.Equal(3, state.NextActivityNumber);
            var activity = Assert.Single(state.Activities);
            Assert.Equal(ActivityKinds.SurveySurroundings, activity.Kind);
            Assert.Equal("Kerbin", activity.Region);
            Assert.Null(activity.TargetBody);
            Assert.Equal(86411.02, activity.EndUT);
            Assert.Equal(3341759703U, activity.AlarmId);
            var report = Assert.Single(state.Log);
            Assert.Equal(ReportOutcome.FirstDiscovery, report.Outcome);
            Assert.Null(report.TargetBody);
            Assert.Null(report.Profile);
            Assert.Equal("Minmus", Assert.Single(report.Lines).BodyName);
            Assert.Equal(3.8, report.Science);
        }

        [Fact]
        public void Saving_it_again_adds_nothing_to_survey_entries()
        {
            var state = ObservatoryState.Load(Saved(), 1, new[] { Ksc }, new List<string>());

            var saved = state.Export();

            foreach (var name in new[] { "ACTIVITY", "REPORT" })
            {
                var before = Assert.Single(Saved().NodesNamed(name));
                var after = Assert.Single(saved.NodesNamed(name));
                Assert.Equal(before.Values.Count, after.Values.Count);
                Assert.Null(after.Get("target"));
            }
        }
    }
}
