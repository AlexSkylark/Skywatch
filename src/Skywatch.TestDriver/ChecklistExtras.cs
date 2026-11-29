#if DEBUG
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using KSP.UI.Screens;
using KSP.UI.Screens.Mapview;
using KSP.UI.Screens.Mapview.MapContextMenuOptions;
using Skywatch.Core.Discovery;
using Skywatch.Dev.SelfTests;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Checklist steps that reach into stock UI: the info panel, scene loading and the map context menu. Private stock
    /// members are read by reflection; these are tests only.
    /// </summary>
    internal static partial class Scenarios
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static bool InfoPanelShown()
        {
            var panel = KnowledgeBase.Instance;
            return panel != null && (bool)typeof(KnowledgeBase).GetField("showing", Private).GetValue(panel);
        }

        /// <summary>Counts the frames of a scene in which something that must stay hidden is about to be drawn.</summary>
        private sealed class FlashWatcher
        {
            private int _lastFrame = -1;
            private int _lastDrawn = -1;

            public int Frames { get; private set; }
            public int Drawn { get; private set; }

            public void OnPreRender(Camera camera)
            {
                if (HighLogic.LoadedScene != GameScenes.TRACKSTATION || FlightGlobals.fetch == null) return;
                var frame = Time.frameCount;
                if (frame != _lastFrame)
                {
                    _lastFrame = frame;
                    Frames++;
                }
                if (frame == _lastDrawn) return;
                try
                {
                    var hidden = BodyPresentation.For(DiscoveryState.Unknown);
                    var duna = PresentationObserver.Observe(Body("Duna"), hidden);
                    var jool = PresentationObserver.Observe(Body("Jool"), hidden);
                    if (duna.ShowBody != true && jool.ShowBody != true && jool.ShowOrbit != true) return;
                    _lastDrawn = frame;
                    Drawn++;
                }
                catch (Exception)
                {
                    // Bodies not set up yet in the first frames of the scene: nothing to observe.
                }
            }
        }

        /// <summary>Enters the Tracking Station with Duna Resolved and Jool Unknown, watching every rendered frame.</summary>
        private static IEnumerator NoFlashWhileLoading(TestContext test)
        {
            var watcher = new FlashWatcher();
            Camera.onPreRender += watcher.OnPreRender;
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            Camera.onPreRender -= watcher.OnPreRender;
            test.Check(watcher.Frames > 0 && watcher.Drawn == 0,
                $"hidden bodies never drawn while the scene loads: {watcher.Drawn} of {watcher.Frames} frames");
        }

        private static MapContextMenu OpenMenu(OrbitTargeter targeter) =>
            (MapContextMenu)typeof(OrbitTargeter).GetField("ContextMenu", Private).GetValue(targeter);

        /// <summary>Calls the method a left click on a body's orbit or icon ends in (2 opens, 0 closes).</summary>
        private static void SetMenuMode(OrbitTargeter targeter, int mode, string body)
        {
            var method = typeof(OrbitTargeter).GetMethod("SetMenuMode", Private);
            var driver = body != null ? Body(body).orbitDriver : null;
            if (driver != null)
            {
                var hit = new OrbitRendererBase.OrbitCastHit
                {
                    or = driver.Renderer,
                    driver = driver,
                    orbitScreenPoint = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f),
                };
                typeof(OrbitTargeter).GetField("orbitCastHit", Private).SetValue(targeter, hit);
            }
            method.Invoke(targeter, new object[] { Enum.ToObject(method.GetParameters()[0].ParameterType, mode), driver });
        }

        private static PopupDialog DialogOf(MapContextMenu menu) =>
            (PopupDialog)typeof(MapContextMenu).GetField("dialog", Private).GetValue(menu);

        // The menu never fills its own options field: the buttons are only in the dialog.
        private static MapContextMenuOption[] OptionsOf(MapContextMenu menu) =>
            DialogOf(menu).dialogToDisplay.Options.OfType<MapContextMenuOption>().ToArray();

        private static float HeightOf(MapContextMenu menu) =>
            DialogOf(menu).popupWindow.GetComponent<RectTransform>().rect.height;

        private static IEnumerator ContextMenus(TestContext test)
        {
            test.Begin("map context menu in flight, per state");
            yield return KspGame.NewGame("autotest-checklist-menu", Game.Modes.SANDBOX);
            yield return KspGame.Launch("Ships/VAB/Jumping Flea.craft");
            yield return Until(() => FlightGlobals.ready && FlightGlobals.ActiveVessel != null, 60f);
            yield return Wait(5f);
            yield return Orbit("Kerbin");
            MapView.EnterMapView();
            yield return Wait(3f);
            var targeter = FlightGlobals.ActiveVessel.orbitTargeter;
            if (!test.Check(targeter != null, "the vessel has an orbit targeter")) yield break;

            Set("Duna", DiscoveryState.Resolved);
            yield return Frames();
            SetMenuMode(targeter, 2, "Duna");
            yield return Frames();
            test.Check(OpenMenu(targeter) == null, "Resolved: no menu");

            Set("Duna", DiscoveryState.Surveyed);
            yield return Frames();
            SetMenuMode(targeter, 2, "Duna");
            yield return Frames();
            var menu = OpenMenu(targeter);
            if (!test.Check(menu != null, "Surveyed: a menu opens")) yield break;
            var options = OptionsOf(menu);
            test.Check(options.Length == 1 && options[0] is FocusObject, "Surveyed: only Focus View, " + options.Length);
            var small = HeightOf(menu);
            yield return test.Screenshot("menu-surveyed");
            SetMenuMode(targeter, 0, null);
            yield return Frames();

            Set("Duna", DiscoveryState.Characterized);
            yield return Frames();
            SetMenuMode(targeter, 2, "Duna");
            yield return Frames();
            menu = OpenMenu(targeter);
            if (!test.Check(menu != null, "Characterized: a menu opens")) yield break;
            options = OptionsOf(menu);
            test.Check(options.Length == 2 && options.Any(o => o is SetAsTarget) && options.Any(o => o is FocusObject),
                "Characterized: Set as Target and Focus View");
            var full = HeightOf(menu);
            test.Check(small < full, $"the one-button menu is sized for one button: {small:0} px against {full:0} px");
            yield return test.Screenshot("menu-characterized");
            SetMenuMode(targeter, 0, null);

            test.Begin("a target that stops being Characterized is cleared");
            FlightGlobals.fetch.SetVesselTarget(Body("Duna"));
            yield return Frames();
            test.Check(ReferenceEquals(FlightGlobals.fetch.VesselTarget, Body("Duna")), "Duna targeted");
            Set("Duna", DiscoveryState.Surveyed);
            yield return Wait(2f);
            test.Check(FlightGlobals.fetch.VesselTarget == null, "target cleared");
            MapView.ExitMapView();
        }

        /// <summary>Every body known: the window lists a tree, inner orbits first, with the roles the game implies.</summary>
        private static IEnumerator CatalogOrderAndRoles(TestContext test)
        {
            test.Begin("catalog order and roles");
            SetEvery(DiscoveryState.Characterized);
            yield return OpenWindow(test, false, false);
            var rows = Observatory_Rows();
            test.Check(rows.Count == FlightGlobals.Bodies.Count, $"{rows.Count} rows for {FlightGlobals.Bodies.Count} bodies");

            var wrong = 0;
            for (var i = 0; i < rows.Count; i++)
            {
                var body = Body(rows[i]);
                var parent = body.referenceBody;
                if (parent == null || parent == body) continue;
                var at = rows.IndexOf(parent.bodyName);
                // Depth-first: between a body and its parent there are only descendants of that parent, and any
                // earlier sibling has an inner (or equal) orbit.
                var ok = at >= 0 && at < i;
                for (var j = at + 1; ok && j < i; j++)
                {
                    var other = Body(rows[j]);
                    if (other.referenceBody == parent) ok = other.orbit.semiMajorAxis <= body.orbit.semiMajorAxis;
                    else ok = other.HasParent(parent);
                }
                if (ok) continue;
                wrong++;
                test.Note("| out of order: " + body.bodyName);
            }
            test.Check(wrong == 0, "every body is listed under its parent, inner orbits first");

            var entries = Core.Catalog.ObservatoryCatalog.Build(Mod.Ledger, Mod.Hierarchy, SkywatchScenario.DescribeBodies());
            var roles = entries.Where(e =>
            {
                var body = Body(e.BodyName);
                var root = body.referenceBody == null || body.referenceBody == body;
                var expected = root || body.isStar ? Core.Catalog.BodyRole.Star
                    : body.referenceBody.isStar ? Core.Catalog.BodyRole.Planet
                    : Core.Catalog.BodyRole.Moon;
                return e.Role != expected;
            }).Select(e => e.BodyName + "=" + e.Role).ToArray();
            test.Check(roles.Length == 0, "roles match the game " + string.Join(", ", roles));
            yield return test.Screenshot("catalog-all-bodies");
            CloseWindow();
        }

        private static System.Collections.Generic.List<string> Observatory_Rows() =>
            Skywatch.Observatory.ObservatoryWindow.Instance.Rows.Select(r => r.BodyName).ToList();
    }
}
#endif
