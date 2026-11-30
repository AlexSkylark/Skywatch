using System.Collections;
#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using KSP.UI.Screens;
using Skywatch.Core.Activities;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Dev;
using Skywatch.Dev.SelfTests;
using Skywatch.Observatory;
using Skywatch.Visibility;
using UnityEngine;
#endif

namespace Skywatch.TestDriver
{
    /// <summary>
    /// The mechanical steps of docs/test-checklist.md that no other scenario covers (Debug build). Works on copies of
    /// the developer saves (autotest-checklist-*), made by tools/autotest.sh.
    /// </summary>
    internal static partial class Scenarios
    {
#if !DEBUG
        public static IEnumerator Checklist(TestContext test)
        {
            test.Check(false, "the checklist scenario needs the Debug build");
            yield break;
        }
#else
        private const string CheckCareer = "autotest-checklist-career";

        public static IEnumerator Checklist(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return DefaultsAndReset(test);
            yield return HidingInTrackingStation(test);
            yield return ObservatoryButtonAndWindow(test);
            yield return ObserveButtonAndOffers(test);
            yield return OldDevSaves(test);
            yield return SavedStates(test);
            yield return VesselRules(test);
            yield return ContextMenus(test);
        }

        private static DiscoveryState Own(string name) => Mod.Ledger.Get(name);

        private static DiscoveryState Seen(string name) =>
            DiscoveryVisibility.VisibleState(Mod.Ledger, Mod.Hierarchy, name);

        private static void Set(string name, DiscoveryState state) => Mod.Ledger.ForceSet(name, state);

        private static void SetEvery(DiscoveryState state)
        {
            foreach (var name in Mod.Ledger.BodyNames.ToList()) Set(name, state);
        }

        private static ObservedPresentation Observed(string name) =>
            PresentationObserver.Observe(Body(name), BodyPresentation.For(Seen(name)));

        private static IEnumerator Frames() => Wait(1f);

        private static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        private static void CheckDefaults(TestContext test, string what)
        {
            var wrong = FlightGlobals.Bodies.Select(b => b.bodyName)
                .Where(n => Own(n) != (n == "Sun" || n == "Kerbin" || n == "Mun"
                    ? DiscoveryState.Characterized
                    : DiscoveryState.Unknown)).ToArray();
            test.Check(wrong.Length == 0, what + ": Sun, Kerbin and Mun Characterized, the rest Unknown " +
                                          string.Join(",", wrong));
        }

        private static IEnumerator DefaultsAndReset(TestContext test)
        {
            test.Begin("new career: defaults and Reset to defaults");
            yield return KspGame.NewGame(CheckCareer, Game.Modes.CAREER);
            CheckDefaults(test, "new game");
            SetEvery(DiscoveryState.Unknown);
            var changed = Mod.ResetToDefaults();
            test.Check(changed > 0, "All Unknown then Reset: " + changed + " bodies changed");
            CheckDefaults(test, "after reset");
            test.Check(Mod.ResetToDefaults() == 0, "reset again: 0 bodies changed");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            KspGame.Save();
            yield return KspGame.Load(CheckCareer);
            CheckDefaults(test, "after a scene change and a reload");
        }

        private static IEnumerator HidingInTrackingStation(TestContext test)
        {
            test.Begin("tracking station: what each state shows");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            var camera = PlanetariumCamera.fetch;
            foreach (var name in new[] { "Minmus", "Duna", "Jool" })
            {
                var o = Observed(name);
                test.Check(o.ShowBody != true && o.ShowOrbit != true && o.ShowName != true &&
                           !camera.targets.Contains(Body(name).MapObject), name + " hidden and not in the Tab cycle");
            }
            RunSelfTests();
            yield return test.Screenshot("ts-new-career");

            Set("Duna", DiscoveryState.Resolved);
            // From the Sun, so that the orbit and its label are on screen.
            camera.SetTarget(Body("Sun").MapObject);
            camera.SetDistance(camera.maxDistance);
            yield return Wait(3f);
            var duna = Observed("Duna");
            test.Note($"| Duna observed: body={duna.ShowBody} orbit={duna.ShowOrbit} name={duna.ShowName}, distance {camera.Distance:0}");
            test.Check(duna.ShowBody != true && duna.ShowOrbit == true && duna.ShowName == true,
                "Duna Resolved: orbit and name, no body");
            test.Check(!camera.targets.Contains(Body("Duna").MapObject), "Resolved: not in the Tab cycle");
            var before = camera.target;
            var tracking = UnityEngine.Object.FindObjectOfType<SpaceTracking>();
            var click = typeof(SpaceTracking).GetMethod("onCBIconClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            click.Invoke(tracking, new object[] { Body("Duna") });
            yield return Frames();
            test.Check(camera.target == before, "icon click handler on a Resolved body: focus unchanged");
            RunSelfTests();
            yield return test.Screenshot("ts-duna-resolved");

            Set("Duna", DiscoveryState.Surveyed);
            yield return Frames();
            test.Check(Observed("Duna").ShowBody == true && camera.targets.Contains(Body("Duna").MapObject),
                "Surveyed: body drawn, focusable");
            click.Invoke(tracking, new object[] { Body("Duna") });
            yield return Wait(2f);
            test.Check(camera.target == Body("Duna").MapObject, "icon click handler on a Surveyed body: focused");
            test.Check(InfoPanelShown(), "the info panel buttons are shown for the focused body");
            RunSelfTests();
            yield return test.Screenshot("ts-duna-surveyed");
            Set("Duna", DiscoveryState.Unknown);
            yield return Wait(2f);
            test.Check(camera.target == Body("Kerbin").MapObject, "hidden while focused: camera on the home world, was " + camera.target.name);

            test.Begin("moons are capped by their planet");
            Set("Duna", DiscoveryState.Resolved);
            Set("Ike", DiscoveryState.Characterized);
            foreach (var state in new[] { DiscoveryState.Resolved, DiscoveryState.Surveyed, DiscoveryState.Characterized })
            {
                Set("Duna", state);
                yield return Frames();
                test.Check(Seen("Ike") == state && Own("Ike") == DiscoveryState.Characterized,
                    $"Duna {state}: Ike shows as {Seen("Ike")}");
                RunSelfTests();
            }

            test.Begin("states after scene changes, Space Center sky");
            Set("Duna", DiscoveryState.Resolved);
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            test.Check(!Body("Duna").scaledBody.GetComponentsInChildren<Renderer>().Any(r => r.enabled),
                "Space Center: Duna's mesh is not drawn");
            yield return NoFlashWhileLoading(test);
            duna = Observed("Duna");
            test.Check(Own("Duna") == DiscoveryState.Resolved && duna.ShowOrbit == true && duna.ShowBody != true,
                "still Resolved after the scene changes");
            Set("Duna", DiscoveryState.Unknown);
            Set("Ike", DiscoveryState.Unknown);
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
        }

        private static string RowStates() => string.Join(", ",
            ObservatoryWindow.Instance.Rows.Select(r => r.BodyName + "=" + r.VisibleState).ToArray());

        private static bool HasRow(string name) => ObservatoryWindow.Instance.Rows.Any(r => r.BodyName == name);

        private static IEnumerator ObservatoryButtonAndWindow(TestContext test)
        {
            test.Begin("observatory button per scene");
            for (var i = 0; i < 3; i++)
            {
                foreach (var scene in new[] { GameScenes.TRACKSTATION, GameScenes.SPACECENTER })
                {
                    yield return KspGame.GoTo(scene);
                    if (scene == GameScenes.SPACECENTER)
                    {
                        yield return AwaitBuilding();
                        test.Check(Skywatch.Building.BuildingStatus.Availability ==
                                   Skywatch.Building.BuildingAvailability.Available &&
                                   ObservatoryWindow.Instance != null && ObservatoryWindow.Instance.Button == null,
                            $"round {i + 1}: the building and no button in {scene}");
                    }
                    else
                    {
                        test.Check(ObservatoryWindow.Instance != null && ObservatoryWindow.Instance.Button != null,
                            $"round {i + 1}: button in {scene}");
                    }
                    RunSelfTests();
                }
            }
            yield return KspGame.GoTo(GameScenes.EDITOR);
            test.Check(ObservatoryWindow.Instance == null || ObservatoryWindow.Instance.Button == null, "no button in the Editor");
            yield return KspGame.GoTo(GameScenes.SPACECENTER);

            test.Begin("observatory catalog");
            yield return OpenWindow(test, false, false);
            var window = ObservatoryWindow.Instance;
            test.Check(string.Join(",", window.Rows.Select(r => r.BodyName).ToArray()) == "Sun,Kerbin,Mun",
                "new game rows: " + RowStates());
            foreach (var row in window.Rows) test.Note("| " + row.Label + " [" + row.StateText + "]");
            yield return test.Screenshot("window-new-career");

            Set("Duna", DiscoveryState.Resolved);
            yield return Frames();
            window.Select("Duna");
            yield return Frames();
            test.Check(HasRow("Duna"), "Duna appears without reopening: " + RowStates());
            test.Note("| Duna details: " + string.Join(" | ", window.DetailLines.ToArray()));
            yield return test.Screenshot("window-duna-resolved");
            Set("Ike", DiscoveryState.Characterized);
            yield return Frames();
            test.Check(window.Rows.Any(r => r.BodyName == "Ike" && r.VisibleState == DiscoveryState.Resolved),
                "Ike listed as Resolved under Duna: " + RowStates());
            Set("Duna", DiscoveryState.Characterized);
            yield return Frames();
            test.Check(window.Rows.Any(r => r.BodyName == "Ike" && r.VisibleState == DiscoveryState.Characterized),
                "Ike becomes Characterized with Duna");
            Set("Duna", DiscoveryState.Unknown);
            Set("Ike", DiscoveryState.Unknown);
            yield return Frames();
            test.Check(!HasRow("Duna") && !HasRow("Ike") && window.SelectedBody == null,
                "Duna and Ike disappear and the selection is cleared");
            RunSelfTests();
            DevWindow.LogCatalog(Mod);
            SetEvery(DiscoveryState.Unknown);
            yield return Frames();
            test.Note("| rows after All Unknown: " + RowStates());
            yield return test.Screenshot("window-all-unknown");
            RunSelfTests();
            Mod.ResetToDefaults();
            yield return Frames();
            test.Check(window.Rows.Count == 3, "Reset to defaults restores the list: " + RowStates());

            test.Begin("UI scale keeps the top-left corner");
            var scale = GameSettings.UI_SCALE;
            GameSettings.UI_SCALE = 1f;
            yield return Wait(1.5f);
            var corner = window.ScreenRect.position;
            var width = window.ScreenRect.width;
            GameSettings.UI_SCALE = 1.2f;
            yield return Wait(1.5f);
            var rect = window.ScreenRect;
            test.Check(Vector2.Distance(rect.position, corner) < 2f && rect.width > width,
                $"at 120%: corner {corner} -> {rect.position}, width {width:0} -> {rect.width:0}");
            CheckWindowOnScreen(test);
            GameSettings.UI_SCALE = scale;
            yield return Wait(1.5f);

            test.Begin("a building screen over the window");
            GameEvents.onGUIRnDComplexSpawn.Fire();
            yield return Wait(3f);
            yield return test.Screenshot("window-under-rnd");
            GameEvents.onGUIRnDComplexDespawn.Fire();
            yield return Wait(2f);
            yield return test.Screenshot("window-after-rnd");
            CloseWindow();
            test.Check(!window.IsOpen, "the toolbar button closes the window");
        }

        private static IEnumerator ObserveButtonAndOffers(TestContext test)
        {
            test.Begin("offers after a few days");
            TimeWarp.fetch.WarpTo(Now + 8 * Day);
            yield return Until(() => TimeWarp.CurrentRate <= 1.01f && TimeWarp.CurrentRateIndex == 0, 90f);
            yield return Wait(5f);
            test.Check(Offers().Count > 0 && Offers().All(PassesRule) && !Offers().Any(c => Mentions(c, Moon)),
                $"{Offers().Count} offers, none about {Moon}");
            foreach (var offer in Offers()) test.Note("| " + offer.Title);

            test.Begin("observe button after finding the home moon");
            var candidates = Candidates();
            var next = Observatory.NextActivityNumber;
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, next, candidates)));
            Funding.Instance.AddFunds(100000, TransactionReasons.Cheating);
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            yield return OpenWindow(test, false, false);
            var window = ObservatoryWindow.Instance;
            window.Select(Moon);
            yield return Wait(1.5f);
            test.Check(window.ActionLabel == "Observe " + Moon && window.ActionDetail != null &&
                       window.ActionDetail.Contains("1,000 funds") && window.ActionDetail.Contains("6 days"),
                $"button: {window.ActionLabel} / {window.ActionDetail}");
            test.Note("| " + string.Join(" | ", window.DetailLines.ToArray()));
            yield return test.Screenshot("window-observe-moon");
            CloseWindow();
        }

        private static IEnumerator OldDevSaves(TestContext test)
        {
            test.Begin("an old Career dev save");
            yield return KspGame.Load("autotest-checklist-early");
            test.Note($"| loaded: {Moon}={Own(Moon)}, Duna={Own("Duna")}");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            RunSelfTests();
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            var changed = Mod.ResetToDefaults();
            test.Note("| reset changed " + changed);
            test.Check(Mod.ResetToDefaults() == 0, "reset twice: 0 bodies changed");

            test.Begin("an old Sandbox dev save, loaded after a game that hides bodies");
            yield return KspGame.Load("autotest-checklist-sandbox");
            test.Note($"| loaded: {FlightGlobals.Bodies.Count(b => Own(b.bodyName) != DiscoveryState.Characterized)} bodies below Characterized");
            Mod.ResetToDefaults();
            test.Check(FlightGlobals.Bodies.All(b => Own(b.bodyName) == DiscoveryState.Characterized),
                "Reset to defaults: every body Characterized");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            var hidden = new[] { "Minmus", "Duna", "Jool", "Eeloo" }.Where(n => Observed(n).ShowBody == false).ToArray();
            test.Check(hidden.Length == 0, "nothing hidden carried over " + string.Join(",", hidden));
            RunSelfTests();
            yield return KspGame.GoTo(GameScenes.SPACECENTER);

            test.Begin("new sandbox game");
            yield return KspGame.NewGame("autotest-checklist-newsandbox", Game.Modes.SANDBOX);
            test.Check(FlightGlobals.Bodies.All(b => Own(b.bodyName) == DiscoveryState.Characterized), "every body Characterized");
            yield return OpenWindow(test, false, false);
            test.Check(ObservatoryWindow.Instance.Rows.Count == FlightGlobals.Bodies.Count,
                "the window lists every body: " + ObservatoryWindow.Instance.Rows.Count);
            yield return test.Screenshot("window-sandbox");
            CloseWindow();
        }

        private static string SaveText(string folder) =>
            File.ReadAllText(Path.Combine(KSPUtil.ApplicationRootPath, "saves/" + folder + "/persistent.sfs"));

        private static IEnumerator SavedStates(TestContext test)
        {
            test.Begin("science mode defaults");
            yield return KspGame.NewGame("autotest-checklist-science", Game.Modes.SCIENCE_SANDBOX);
            CheckDefaults(test, "science");

            test.Begin("a state survives scene changes and the main menu");
            Set("Duna", DiscoveryState.Surveyed);
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            test.Check(Own("Duna") == DiscoveryState.Surveyed, "still Surveyed after the tracking station");
            KspGame.Save();
            HighLogic.LoadScene(GameScenes.MAINMENU);
            yield return Until(() => HighLogic.LoadedScene == GameScenes.MAINMENU, 60f);
            yield return Wait(5f);
            yield return KspGame.Load("autotest-checklist-science");
            test.Check(Own("Duna") == DiscoveryState.Surveyed, "still Surveyed after the main menu");
            var text = SaveText("autotest-checklist-science");
            test.Check(text.Contains("SkywatchScenario") && text.Contains("Duna = Surveyed"), "the save has Duna = Surveyed");

            test.Begin("a save without Skywatch data");
            yield return KspGame.RemoveSkywatchData();
            CheckDefaults(test, "defaults applied");
        }

        private static IEnumerator Orbit(string body)
        {
            var target = Body(body);
            FlightGlobals.fetch.SetShipOrbit(target.flightGlobalsIndex, 0, target.Radius + 40000, 0, 0, 0, 0, 0);
            yield return Wait(8f);
        }

        private static IEnumerator VesselRules(TestContext test)
        {
            test.Begin("flight: hidden bodies");
            yield return KspGame.NewGame("autotest-checklist-flight", Game.Modes.CAREER);
            yield return KspGame.Launch("Ships/VAB/Jumping Flea.craft");
            yield return Until(() => FlightGlobals.ready && FlightGlobals.ActiveVessel != null, 60f);
            yield return Wait(5f);
            test.Check(ObservatoryWindow.Instance == null || ObservatoryWindow.Instance.Button == null, "no button in flight");
            Set("Duna", DiscoveryState.Resolved);
            MapView.EnterMapView();
            yield return Wait(3f);
            var duna = Observed("Duna");
            test.Check(duna.ShowBody != true && duna.ShowOrbit == true && Observed("Jool").ShowOrbit != true,
                "map view: Duna orbit only, Jool nothing");
            RunSelfTests();
            yield return test.Screenshot("flight-map");
            MapView.ExitMapView();
            yield return Wait(2f);
            Set("Duna", DiscoveryState.Unknown);

            test.Begin("a vessel entering a hidden sphere of influence");
            yield return Orbit("Ike");
            test.Check(FlightGlobals.ActiveVessel.mainBody == Body("Ike"), "orbiting Ike");
            test.Check(Own("Ike") == DiscoveryState.Characterized && Own("Duna") == DiscoveryState.Characterized,
                $"revealed: Duna={Own("Duna")}, Ike={Own("Ike")}");
            Set("Ike", DiscoveryState.Unknown);
            yield return Wait(2f);
            test.Check(Own("Ike") == DiscoveryState.Characterized, "set to Unknown: comes straight back");
            RunSelfTests();

            test.Begin("a save with a vessel at a hidden body, at load time");
            const string folder = "autotest-checklist-flight";
            KspGame.Save();
            yield return Wait(2f);
            yield return KspGame.Load(folder);
            yield return KspGame.RewriteSkywatchData(scenario =>
            {
                scenario.GetNode("BODIES").SetValue("Duna", "Unknown", true);
                scenario.GetNode("BODIES").SetValue("Ike", "Unknown", true);
            });
            test.Check(Own("Ike") == DiscoveryState.Characterized && Own("Duna") == DiscoveryState.Characterized,
                "revealed on load");

            test.Begin("a save without Skywatch data with a vessel at Ike");
            yield return KspGame.RemoveSkywatchData();
            test.Check(Own("Ike") == DiscoveryState.Characterized && Own("Duna") == DiscoveryState.Characterized &&
                       Own("Jool") == DiscoveryState.Unknown, "vessel bodies revealed, others at their defaults");
        }
#endif
    }
}
