#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every body named in the observation log (confirmed bodies and what they orbit) is registered and visible as
    /// Resolved or above: the log never names a hidden body. Skipped when the log is empty. A DevWindow change that
    /// hides a logged body makes this fail on purpose (it would be a leak in a real game).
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
            if (log.Count == 0) return null;

            var offenders = new List<string>();
            foreach (var report in log)
            {
                foreach (var line in report.Lines)
                {
                    Check(scenario, line.BodyName, offenders);
                    if (line.ParentName != null) Check(scenario, line.ParentName, offenders);
                }
            }
            return SelfTestResult.FailIfAny(Id, "named in the log but not visible", offenders);
        }

        private static void Check(SkywatchScenario scenario, string name, List<string> offenders)
        {
            if (offenders.Contains(name)) return;
            if (!scenario.Ledger.IsRegistered(name) ||
                DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, name) < DiscoveryState.Resolved)
                offenders.Add(name);
        }
    }
}
#endif
