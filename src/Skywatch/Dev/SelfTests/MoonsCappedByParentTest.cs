#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>No body is presented above its parent's observed presentation (Tracking Station, Flight).</summary>
    internal sealed class MoonsCappedByParentTest : ISelfTest
    {
        public string Id => "moons-capped-by-parent";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && FlightGlobals.Bodies != null;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var observed = new Dictionary<string, ObservedPresentation>();
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null) continue;
                var state = DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, body.bodyName);
                observed[body.bodyName] = PresentationObserver.Observe(body, BodyPresentation.For(state));
            }

            var offenders = new List<string>();
            var pairs = 0;
            foreach (var entry in observed)
            {
                var parent = scenario.Hierarchy.GetParent(entry.Key);
                if (parent == null || !observed.TryGetValue(parent, out var parentObserved)) continue;
                pairs++;
                var above = PresentationCheck.AboveParent(entry.Value, parentObserved);
                if (above.Count > 0) offenders.Add(PresentationCheck.Describe($"{entry.Key} above {parent}", above));
            }

            if (pairs == 0) return null;
            return SelfTestResult.FailIfAny(Id, "shown above parent", offenders);
        }
    }
}
#endif
