#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every body named in the observation log is registered and visible at least at the stage its report reached:
    /// Resolved for surveys (confirmed bodies and what they orbit) and stopped entries, Surveyed for observations,
    /// Characterized for studies (what they orbit: Resolved). Every body named in the region history is visible Resolved
    /// or above. Skipped when both are empty. A DevWindow change that lowers a logged body makes this fail on purpose (it
    /// would be a leak in a real game).
    /// </summary>
    internal sealed class ObservationLogNoUnknownTest : ISelfTest
    {
        public string Id => "observation-log-no-unknown";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION) &&
            SkywatchScenario.Instance != null && SkywatchScenario.Instance.Observatory != null;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var log = scenario.Observatory.Log;
            var history = scenario.Observatory.History;
            if (log.Count == 0 && history.Count == 0) return null;

            var offenders = new List<string>();
            foreach (var record in history.Records)
            {
                foreach (var name in record.Confirmed) Check(scenario, name, DiscoveryState.Resolved, offenders);
            }
            foreach (var report in log)
            {
                foreach (var line in report.Lines)
                {
                    Check(scenario, line.BodyName, DiscoveryState.Resolved, offenders);
                    if (line.ParentName != null) Check(scenario, line.ParentName, DiscoveryState.Resolved, offenders);
                }
                if (report.TargetBody == null) continue;
                var stage = report.Outcome == ReportOutcome.Stopped ? DiscoveryState.Resolved
                    : report.Kind == ActivityKinds.Study ? DiscoveryState.Characterized : DiscoveryState.Surveyed;
                Check(scenario, report.TargetBody, stage, offenders);
                if (!string.IsNullOrEmpty(report.TargetParent))
                    Check(scenario, report.TargetParent, DiscoveryState.Resolved, offenders);
            }
            return SelfTestResult.FailIfAny(Id, "named in the log but not visible", offenders);
        }

        private static void Check(SkywatchScenario scenario, string name, DiscoveryState stage, List<string> offenders)
        {
            if (offenders.Contains(name)) return;
            if (!scenario.Ledger.IsRegistered(name) ||
                DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, name) < stage)
                offenders.Add(name);
        }
    }
}
#endif
