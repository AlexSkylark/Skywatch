using System;
using System.Collections;
using System.Linq;
using KSP.UI.Screens;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;
using Skywatch.Visibility;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>Activities completing while a vessel is flown, and targeting the body they chart.</summary>
    internal static partial class Scenarios
    {
        public static IEnumerator Flight(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("flight: launch while an observation runs");
            yield return NewGameWithHomeMoon(test, "autotest-flight-career", Game.Modes.CAREER);
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            yield return KspGame.Launch("Ships/VAB/Jumping Flea.craft");
            yield return Until(() => FlightGlobals.ready && FlightGlobals.ActiveVessel != null, 60f);
            yield return new WaitForSecondsRealtime(5f);
            test.Check(HighLogic.LoadedScene == GameScenes.FLIGHT && FlightGlobals.ActiveVessel != null, "a vessel is on the pad");
            test.Check(Running != null, "the observation is still running");
            yield return CheckTarget(test, false);

            yield return CompleteInFlight(test, DiscoveryState.Surveyed, "Observation complete");
            yield return CheckTarget(test, false);

            test.Begin("flight: study completes, then the body can be targeted");
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return CompleteInFlight(test, DiscoveryState.Characterized, "Study complete");
            yield return CheckTarget(test, true);

            MapView.EnterMapView();
            yield return new WaitForSecondsRealtime(3f);
            test.Check(MapView.MapIsEnabled, "map view open");
            test.Check(ReferenceEquals(FlightGlobals.fetch.VesselTarget, Body("Minmus")), "the target stays set in the map view");
            RunSelfTests();
            yield return test.Screenshot("flight-map-target");
            MapView.ExitMapView();
        }

        private static IEnumerator CompleteInFlight(TestContext test, DiscoveryState expected, string messageTitle)
        {
            var reports = Observatory.Log.Count;
            yield return WarpToEnd(test);
            yield return new WaitForSecondsRealtime(2f);
            test.Check(HighLogic.LoadedScene == GameScenes.FLIGHT, "still in flight");
            test.Check(Mod.Ledger.Get("Minmus") == expected, "Minmus is " + Mod.Ledger.Get("Minmus"));
            test.Check(Observatory.Log.Count == reports + 1, "exactly one new report");
            test.Check(MessageSystem.Instance != null &&
                       MessageSystem.Instance.FindMessages(m => m.messageTitle == messageTitle).Count == 1,
                $"one \"{messageTitle}\" entry in the message app");
            var dialogs = UnityEngine.Object.FindObjectsOfType<PopupDialog>();
            test.Check(dialogs.Length == 0, "no dialog on screen: " + string.Join(", ", dialogs.Select(d => d.name).ToArray()));
        }

        /// <summary>Tries to target the home moon as the map's "Set as target" does.</summary>
        private static IEnumerator CheckTarget(TestContext test, bool allowed)
        {
            var moon = Body("Minmus");
            FlightGlobals.fetch.SetVesselTarget(moon);
            yield return new WaitForSecondsRealtime(1f);
            var targeted = ReferenceEquals(FlightGlobals.fetch.VesselTarget, moon);
            test.Check(targeted == allowed && TargetGuard.Allows(moon) == allowed,
                allowed ? "Minmus is the vessel's target" : "targeting Minmus is refused");
        }
    }
}
