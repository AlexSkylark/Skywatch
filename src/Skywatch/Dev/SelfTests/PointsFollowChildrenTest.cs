#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Core.Catalog;
using Skywatch.Visibility;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// For every point (a barycenter): it is not in the Observatory catalog; Skywatch's presentation of it (orbit, name,
    /// focus, target) is what its derived state gives (the state of what orbits it, never its own saved one); no
    /// activity targets it; and its primary is visible at least at the point's saved state, so a find saved on a point
    /// is never lost. Skipped when the system has no point.
    /// </summary>
    internal sealed class PointsFollowChildrenTest : ISelfTest
    {
        public string Id => "points-follow-children";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && FlightGlobals.Bodies != null;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var seen = scenario.Seen;
            if (seen.Points.Count == 0) return null;

            var problems = new List<string>();
            var catalog = ObservatoryCatalog.Build(scenario.Ledger, scenario.Hierarchy, seen.Seen);
            var showPresentation = HighLogic.LoadedScene != GameScenes.SPACECENTER;
            foreach (var point in seen.Points)
            {
                foreach (var entry in catalog)
                {
                    if (entry.BodyName == point) problems.Add(point + " is in the catalog");
                }
                if (scenario.Observatory.ActivityTargeting(point) != null) problems.Add(point + " is the target of an activity");

                var derived = PointRules.StateOf(scenario.Ledger, seen, point);
                var body = FlightGlobals.Bodies.Find(b => b != null && b.bodyName == point);
                if (showPresentation && body != null)
                {
                    var expected = BodyPresentation.For(derived);
                    if (!PresentationCache.TryGet(body, out var actual))
                        problems.Add(point + " has no presentation");
                    else if (actual.ShowOrbit != expected.ShowOrbit || actual.ShowName != expected.ShowName ||
                             actual.Focusable != expected.Focusable || actual.Targetable != expected.Targetable)
                        problems.Add($"{point} presented as {actual}, derived state {derived} gives {expected}");
                }

                var primary = seen.PrimaryOf(point);
                if (primary != null && scenario.Ledger.IsRegistered(point) &&
                    PointRules.StateOf(scenario.Ledger, seen, primary) < scenario.Ledger.Get(point))
                    problems.Add($"{point} is saved {scenario.Ledger.Get(point)} but its primary {primary} shows less");
            }
            return SelfTestResult.FailIfAny(Id, "points do not follow their children", problems);
        }
    }
}
#endif
