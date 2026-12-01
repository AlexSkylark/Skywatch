using System.Collections;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
#if DEBUG
using Skywatch.Dev;
#endif
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Walks the Observatory window through its states at several UI scales, listing every text that does not fit on
    /// one line (Debug builds) and taking screenshots.
    /// </summary>
    internal static partial class Scenarios
    {
        public static IEnumerator Layout(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("layout: a log with every kind of report");
            yield return NewGameWithHomeMoon(test, "autotest-layout-career", Game.Modes.CAREER);
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            yield return FinishNow(test, 1);
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return FinishNow(test, 1);
            Observatory.Level = 3;
            foreach (var name in new[] { "Duna", "Ike", "Eve", "Gilly", "Moho", "Dres", "Jool", "Laythe", "Eeloo" })
                Mod.Ledger.ForceSet(name, DiscoveryState.Resolved);
            ActivityController.Instance.StartOnBody("Moho", BodyAction.Observe);
            Mod.Ledger.TryAdvance("Moho", DiscoveryState.Characterized);
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Surveyed);
            Mod.Ledger.ForceSet("Jool", DiscoveryState.Surveyed);

            var scale = GameSettings.UI_SCALE;
            foreach (var wanted in new[] { 0.8f, 1f, 1.2f, 1.4f })
            {
                GameSettings.UI_SCALE = wanted;
                var tag = "scale" + Mathf.RoundToInt(wanted * 100);
                test.Begin("layout at UI scale " + wanted);
                yield return OpenWindow(test, false, false);
                var window = ObservatoryWindow.Instance;
#if DEBUG
                window.LayoutOverflows.Clear();
                window.MeasureLayout = true;
#endif
                foreach (var body in new[] { "Minmus", "Duna", "Ike", "Eve", "Eeloo", null })
                {
                    window.Select(body);
                    yield return new WaitForSecondsRealtime(1.2f);
                    CheckWindowOnScreen(test);
                    if (body != null && window.DetailsOverflow > 0f)
                        test.Note($"{tag} {body}: details scroll by {window.DetailsOverflow:0}");
                    yield return test.Screenshot(tag + "-" + (body ?? "none"));
                }

                ActivityController.Instance.StartOnBody("Eve", BodyAction.Observe);
                window.Select("Duna");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return test.Screenshot(tag + "-running");
                ActivityController.Instance.Cancel(Running);

                window.Select("Jool");
                window.SelectRegion(SectorNow("Jool"));
                yield return new WaitForSecondsRealtime(1.2f);
                yield return test.Screenshot(tag + "-sky-level3");
                if (window.DetailsOverflow > 0f)
                {
                    test.Note($"{tag} sky level 3: details scroll by {window.DetailsOverflow:0}");
                    window.ScrollDetailsToEnd();
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return test.Screenshot(tag + "-details-end");
                }

                Observatory.Level = 1;
                window.Select(null);
                window.SelectRegion(0);
                window.MarkDirty();
                yield return new WaitForSecondsRealtime(1.2f);
                yield return test.Screenshot(tag + "-sky-level1");
                Observatory.Level = 3;
                window.MarkDirty();

                window.Select(null);
                window.ShowSections(false, true);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return test.Screenshot(tag + "-how-it-works");
                window.ShowSections(true, false);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return test.Screenshot(tag + "-log");
                window.ScrollLogToEnd();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return test.Screenshot(tag + "-log-end");
#if DEBUG
                window.MeasureLayout = false;
                foreach (var overflow in window.LayoutOverflows.OrderBy(o => o)) test.Note("| " + overflow);
                test.Note($"| {window.LayoutOverflows.Count} texts on more than one line or clipped");
#endif
                CloseWindow();
            }
            test.Begin("layout: Tracking Station");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            foreach (var wanted in new[] { 0.8f, 1.4f })
            {
                GameSettings.UI_SCALE = wanted;
                yield return OpenWindow(test, false, false);
                var window = ObservatoryWindow.Instance;
                window.MarkDirty();
                window.Select("Jool");
                yield return new WaitForSecondsRealtime(1.5f);
                CheckWindowOnScreen(test);
                yield return test.Screenshot("tracking-station-scale" + Mathf.RoundToInt(wanted * 100));
                CloseWindow();
            }
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            GameSettings.UI_SCALE = scale;

#if DEBUG
            test.Begin("layout: developer window");
            DevWindow.Instance.Show(true);
            yield return new WaitForSecondsRealtime(1f);
            yield return test.Screenshot("dev-window");
            DevWindow.Instance.Show(false);
#endif
        }
    }
}
