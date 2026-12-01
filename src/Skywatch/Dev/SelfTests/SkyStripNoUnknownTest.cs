#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Everything the sky is drawn from is known: every body drawn on the band and the eyepiece, and in the
    /// models behind them: every body on the strip, in its moon marks (and so in "Known
    /// here") and in the eyepiece is visible Resolved or above; the strip holds nothing of the home system, whose only view is the home planet's; faint
    /// companions mark only bodies visible Surveyed or above. Skipped while the window
    /// has not built a strip.
    /// </summary>
    internal sealed class SkyStripNoUnknownTest : ISelfTest
    {
        public string Id => "sky-strip-no-unknown";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION) &&
            SkywatchScenario.Instance != null && ObservatoryWindow.Instance != null;

        public SelfTestResult Run()
        {
            var window = ObservatoryWindow.Instance;
            var strip = window.Strip;
            if (strip == null || window.IsDirty) return null;

            var problems = new List<string>();
            var homeSystem = new HashSet<string>(new Core.Survey.HomeSystem(SkywatchScenario.Instance.Hierarchy,
                SkywatchScenario.DescribeBodies()).Surroundings(strip.HomePlanet));

            foreach (var mark in strip.Marks)
            {
                Known(mark.Name, "strip", problems);
                if (homeSystem.Contains(mark.Name)) problems.Add(mark.Name + " of the home system on the strip");
                foreach (var moon in mark.Moons) Known(moon.Name, "moon mark", problems);
            }
            foreach (var moon in strip.HomeMoons) Known(moon.Name, "home moons", problems);

            foreach (var name in window.DrawnNames) Known(name, "drawing", problems);

            var eyepiece = window.Eyepiece;
            if (eyepiece != null)
            {
                Known(eyepiece.Planet, "eyepiece", problems);
                if (homeSystem.Contains(eyepiece.Planet) && eyepiece.Planet != strip.HomePlanet)
                    problems.Add("eyepiece of a home moon");
                foreach (var moon in eyepiece.Moons) Known(moon.Name, "eyepiece", problems);
            }

            foreach (var name in window.Companions)
            {
                if (Visible(name) < DiscoveryState.Surveyed) problems.Add(name + " marked with companions before Surveyed");
            }
            return SelfTestResult.FailIfAny(Id, $"{strip.Marks.Count} bodies on the strip", problems);
        }

        private static DiscoveryState Visible(string name) => DiscoveryVisibility.VisibleState(
            SkywatchScenario.Instance.Ledger, SkywatchScenario.Instance.Hierarchy, name);

        private static void Known(string name, string where, List<string> problems)
        {
            if (Visible(name) < DiscoveryState.Resolved) problems.Add($"{name} in the {where} but not known");
        }
    }
}
#endif
