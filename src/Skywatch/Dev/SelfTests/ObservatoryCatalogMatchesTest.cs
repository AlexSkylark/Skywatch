#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Observatory.Window;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// The Observatory window's rows (what it actually draws) are exactly the bodies whose visible state is Resolved
    /// or above, at that state, each right under its parent; nothing comes from an Unknown body; the selection is a
    /// listed body. Expected values are recomputed here from the ledger, the hierarchy and FlightGlobals.Bodies with
    /// VisibleState, not taken from ObservatoryCatalog, so a bug in the catalog or a stale window both fail.
    /// </summary>
    internal sealed class ObservatoryCatalogMatchesTest : ISelfTest
    {
        public string Id => "observatory-catalog-matches";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION) &&
            SkywatchScenario.Instance != null && ObservatoryWindow.Instance != null && FlightGlobals.Bodies != null;

        public SelfTestResult Run()
        {
            var window = ObservatoryWindow.Instance;
            if (window.IsDirty) return SelfTestResult.Fail(Id, "stale rows: the catalog changed and was not rebuilt");

            var scenario = SkywatchScenario.Instance;
            var expected = new Dictionary<string, DiscoveryState>();
            foreach (var body in FlightGlobals.Bodies)
            {
                // A point is never listed in the window, whatever it shows on the map.
                if (body == null || scenario.Seen.IsPoint(body.bodyName)) continue;
                var state = PointRules.StateOf(scenario.Ledger, scenario.Seen, body.bodyName);
                if (state >= DiscoveryState.Resolved) expected[body.bodyName] = state;
            }

            var problems = new List<string>();
            var seen = new HashSet<string>();
            var path = new List<string>(); // ancestors of the current row, by depth
            foreach (var row in window.Rows)
            {
                seen.Add(row.BodyName);
                if (!expected.TryGetValue(row.BodyName, out var state))
                    problems.Add(row.BodyName + " listed but not visible");
                else if (state != row.VisibleState)
                    problems.Add($"{row.BodyName} shown as {row.VisibleState}, visible state is {state}");

                if (row.Depth > path.Count) problems.Add(row.BodyName + " deeper than its previous row");
                if (row.Depth < path.Count) path.RemoveRange(row.Depth, path.Count - row.Depth);
                if (row.Depth > 0 && path.Count >= row.Depth)
                {
                    var listedParent = path[row.Depth - 1];
                    if (scenario.Hierarchy.GetParent(row.BodyName) != listedParent)
                        problems.Add($"{row.BodyName} listed under {listedParent}, which is not its parent");
                }
                if (path.Count == row.Depth) path.Add(row.BodyName);
            }

            foreach (var name in expected.Keys)
            {
                if (!seen.Contains(name)) problems.Add(name + " visible but not listed");
            }
            if (window.SelectedBody != null && !seen.Contains(window.SelectedBody))
                problems.Add("selection " + window.SelectedBody + " is not listed");

            return SelfTestResult.FailIfAny(Id, $"{window.Rows.Count} rows", problems);
        }
    }
}
#endif
