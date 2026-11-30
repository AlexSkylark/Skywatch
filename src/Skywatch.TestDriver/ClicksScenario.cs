using System.Collections;
#if DEBUG
using System;
using System.Linq;
using System.Reflection;
using KSP.UI.Screens.Mapview;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;
using UnityEngine;
#endif

namespace Skywatch.TestDriver
{
    /// <summary>
    /// The checklist's real clicks (Debug build). Every "nothing happens" check has a control first: the same click
    /// where something must happen, so a click that never arrived cannot pass.
    /// </summary>
    internal static partial class Scenarios
    {
#if !DEBUG
        public static IEnumerator Clicks(TestContext test)
        {
            test.Check(false, "the clicks scenario needs the Debug build");
            yield break;
        }
#else
        // Offsets inside the Observatory window at UI scale 1, measured on its screenshots.
        private const float RowX = 200f;
        private const float FirstRowY = 193f; // below the level lines, the upgrade row and the survey row
        private const float RowStep = 32f;
        private const float CloseFromBottom = 23f;
        private const float TitleY = 13f;

        public static IEnumerator Clicks(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("the game window can be clicked");
            yield return RealMouse.Focus();
            if (!test.Check(RealMouse.Problem == null, "no click is sent: " + (RealMouse.Problem ?? "ready"))) yield break;
            yield return WindowClicks(test);
            yield return BuildingClickThrough(test);
            yield return TrackingStationClicks(test);
            yield return FlightMapClicks(test);
        }

        private static bool Clicked(TestContext test)
        {
            return RealMouse.Problem == null || test.Check(false, "click not made: " + RealMouse.Problem);
        }

        private static FieldInfo WindowRectField =>
            typeof(ObservatoryWindow).GetField("_windowRect", BindingFlags.Static | BindingFlags.NonPublic);

        private static void CentreWindowOn(Vector2 screenPoint)
        {
            var rect = (Rect)WindowRectField.GetValue(null);
            var scale = GameSettings.UI_SCALE;
            rect.x = Mathf.Max(0f, screenPoint.x / scale - rect.width / 2f);
            rect.y = Mathf.Max(0f, screenPoint.y / scale - rect.height / 2f);
            WindowRectField.SetValue(null, rect);
        }

        private static IEnumerator WindowClicks(TestContext test)
        {
            test.Begin("observatory window: rows, Close and drag with the mouse");
            yield return KspGame.NewGame("autotest-clicks-career", Game.Modes.CAREER);
            var scale = GameSettings.UI_SCALE;
            foreach (var wanted in new[] { 1f, 1.2f })
            {
                GameSettings.UI_SCALE = wanted;
                yield return OpenWindow(test, false, false);
                var window = ObservatoryWindow.Instance;
                for (var i = 2; i >= 0; i--)
                {
                    var rect = window.ScreenRect;
                    yield return RealMouse.Click(new Vector2(rect.x + RowX * wanted,
                        rect.y + (FirstRowY + RowStep * i) * wanted));
                    if (!Clicked(test)) yield break;
                    test.Check(window.SelectedBody == window.Rows[i].BodyName,
                        $"scale {wanted}: click on row {i} selects {window.Rows[i].BodyName}, got {window.SelectedBody}");
                }
                yield return test.Screenshot("window-clicked-" + Mathf.RoundToInt(wanted * 100));
                window.Select(null);
                CloseWindow();
                yield return Wait(1f);
            }
            GameSettings.UI_SCALE = scale;
            yield return Wait(1f);

            yield return OpenWindow(test, false, false);
            var open = ObservatoryWindow.Instance;
            var before = open.ScreenRect;
            var title = new Vector2(before.center.x, before.y + TitleY);
            yield return RealMouse.Drag(title, title + new Vector2(120f, 90f));
            if (!Clicked(test)) yield break;
            var moved = open.ScreenRect.position - before.position;
            test.Check(Vector2.Distance(moved, new Vector2(120f, 90f)) < 15f, "dragged by its title: moved " + moved);

            var closing = open.ScreenRect;
            yield return RealMouse.Click(new Vector2(closing.center.x, closing.yMax - CloseFromBottom));
            if (!Clicked(test)) yield break;
            test.Check(!open.IsOpen, "the Close button closes it");
        }

        private static int _facilitiesOpened;

        private sealed class FacilityListener
        {
            public void Opened() => _facilitiesOpened++;
        }

        private static IEnumerator BuildingClickThrough(TestContext test)
        {
            test.Begin("space center: clicks over a building do not reach it through the window");
            var listener = new FacilityListener();
            GameEvents.onGUIAdministrationFacilitySpawn.Add(listener.Opened);
            GameEvents.onGUIRnDComplexSpawn.Add(listener.Opened);
            GameEvents.onGUIMissionControlSpawn.Add(listener.Opened);
            GameEvents.onGUIAstronautComplexSpawn.Add(listener.Opened);

            // A building that opens one of those screens, found by clicking it with the window closed.
            var point = Vector2.zero;
            var found = false;
            var view = FlightCamera.fetch != null && FlightCamera.fetch.mainCamera != null
                ? FlightCamera.fetch.mainCamera
                : Camera.main;
            var tried = new System.Collections.Generic.HashSet<string>();
            foreach (var part in UnityEngine.Object.FindObjectsOfType<SpaceCenterBuildingCollider>())
            {
                if (part.building == null || view == null) continue;
                var kind = part.building.GetType().Name;
                if (!(kind.StartsWith("Administration") || kind.StartsWith("RnD") || kind.StartsWith("MissionControl") ||
                      kind.StartsWith("AstronautComplex"))) continue;
                var collider = part.GetComponent<Collider>();
                if (collider == null) continue;
                var screen = view.WorldToScreenPoint(collider.bounds.center);
                if (screen.z <= 0 || screen.x < 100 || screen.x > Screen.width - 100 || screen.y < 100 ||
                    screen.y > Screen.height - 100) continue;
                if (!tried.Add(kind)) continue; // one try per kind of building
                test.Note($"| trying {kind} at {screen.x:0}, {Screen.height - screen.y:0}");
                var candidate = new Vector2(screen.x, Screen.height - screen.y);
                var count = _facilitiesOpened;
                yield return RealMouse.Click(candidate);
                if (!Clicked(test)) break;
                yield return Wait(2f);
                if (_facilitiesOpened == count) continue;
                test.Note($"| control: {kind} opens with a click at {candidate}");
                point = candidate;
                found = true;
                GameEvents.onGUIAdministrationFacilityDespawn.Fire();
                GameEvents.onGUIRnDComplexDespawn.Fire();
                GameEvents.onGUIMissionControlDespawn.Fire();
                GameEvents.onGUIAstronautComplexDespawn.Fire();
                yield return Wait(3f);
                break;
            }

            if (test.Check(found, "control: a building opens with a real click"))
            {
                yield return OpenWindow(test, false, false);
                CentreWindowOn(point);
                yield return Wait(1f);
                test.Check(ObservatoryWindow.Instance.ScreenRect.Contains(point), "the window covers the building");
                var count = _facilitiesOpened;
                yield return RealMouse.Click(point);
                Clicked(test);
                yield return Wait(2f);
                test.Check(_facilitiesOpened == count, "with the window over it, nothing opens");
                yield return test.Screenshot("window-over-building");
                CloseWindow();
                yield return Wait(1f);
                yield return RealMouse.Click(point);
                Clicked(test);
                yield return Wait(2f);
                test.Check(_facilitiesOpened > count, "closed again: the building opens (no stuck input lock)");
                GameEvents.onGUIAdministrationFacilityDespawn.Fire();
                GameEvents.onGUIRnDComplexDespawn.Fire();
                GameEvents.onGUIMissionControlDespawn.Fire();
                GameEvents.onGUIAstronautComplexDespawn.Fire();
                yield return Wait(3f);
            }

            GameEvents.onGUIAdministrationFacilitySpawn.Remove(listener.Opened);
            GameEvents.onGUIRnDComplexSpawn.Remove(listener.Opened);
            GameEvents.onGUIMissionControlSpawn.Remove(listener.Opened);
            GameEvents.onGUIAstronautComplexSpawn.Remove(listener.Opened);
        }

        private static Vector2? OnScreen(Vector3d worldPosition)
        {
            var screen = PlanetariumCamera.Camera.WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(worldPosition));
            if (screen.z <= 0 || screen.x < 400 || screen.x > Screen.width - 150 || screen.y < 100 ||
                screen.y > Screen.height - 100) return null;
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        /// <summary>Looks at the Sun from far enough to have Duna on screen, apart from the Sun's own icon.</summary>
        private static IEnumerator FrameDuna(TestContext test)
        {
            var camera = PlanetariumCamera.fetch;
            camera.SetTarget(Body("Sun").MapObject);
            foreach (var distance in new[] { 8e6f, 1.5e7f, 3e7f, 6e7f })
            {
                camera.SetDistance(distance);
                yield return Wait(2f);
                var duna = OnScreen(Body("Duna").position);
                var sun = PlanetariumCamera.Camera.WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(Body("Sun").position));
                if (duna.HasValue &&
                    Vector2.Distance(duna.Value, new Vector2(sun.x, Screen.height - sun.y)) > 60f) yield break;
            }
            test.Note("| no camera distance puts Duna on screen apart from the Sun");
        }

        private static IEnumerator TrackingStationClicks(TestContext test)
        {
            test.Begin("tracking station: clicking Duna");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            var camera = PlanetariumCamera.fetch;
            var duna = Body("Duna");

            Set("Duna", DiscoveryState.Surveyed);
            yield return Frames();
            yield return FrameDuna(test);
            var point = OnScreen(duna.position);
            if (!test.Check(point.HasValue, "Duna is on screen")) yield break;
            yield return test.Screenshot("ts-before-click");
            yield return RealMouse.Click(point.Value);
            if (!Clicked(test)) yield break;
            yield return Wait(2f);
            test.Check(camera.target == duna.MapObject, "Surveyed: a real click focuses Duna, focus is " + camera.target.name);
            yield return test.Screenshot("ts-clicked-surveyed");

            Set("Duna", DiscoveryState.Resolved);
            yield return Frames();
            yield return FrameDuna(test);
            point = OnScreen(duna.position);
            if (!test.Check(point.HasValue, "Duna's label is on screen")) yield break;
            yield return RealMouse.Click(point.Value);
            if (!Clicked(test)) yield break;
            yield return Wait(2f);
            test.Check(camera.target == Body("Sun").MapObject, "Resolved: a click on the label focuses nothing new, " + camera.target.name);
            var elsewhere = OnScreen(duna.orbit.getPositionAtUT(Planetarium.GetUniversalTime() + duna.orbit.period / 8));
            if (test.Check(elsewhere.HasValue, "a point of the orbit line is on screen"))
            {
                yield return RealMouse.Click(elsewhere.Value);
                Clicked(test);
                yield return Wait(2f);
                test.Check(camera.target == Body("Sun").MapObject, "Resolved: a click on the orbit line focuses nothing, " + camera.target.name);
            }
            yield return test.Screenshot("ts-clicked-resolved");

            test.Begin("tracking station: clicks do not reach a body through the window");
            Set("Duna", DiscoveryState.Surveyed);
            yield return Frames();
            yield return FrameDuna(test);
            point = OnScreen(duna.position);
            if (!test.Check(point.HasValue, "Duna is on screen")) yield break;
            yield return OpenWindow(test, false, false);
            CentreWindowOn(point.Value);
            yield return Wait(1f);
            var covered = ObservatoryWindow.Instance.ScreenRect.Contains(point.Value);
            yield return RealMouse.Click(point.Value);
            Clicked(test);
            yield return Wait(2f);
            test.Check(covered && camera.target == Body("Sun").MapObject,
                "with the window over Duna, the click focuses nothing, " + camera.target.name);
            CloseWindow();
        }

        /// <summary>Where the map menu is drawn, every time the interface is about to render.</summary>
        private sealed class MenuWatcher
        {
            private readonly OrbitTargeter _targeter;
            private Vector3? _last;

            public MenuWatcher(OrbitTargeter targeter) => _targeter = targeter;

            public int Frames { get; private set; }
            public float LargestJump { get; private set; }

            public void OnWillRender()
            {
                var menu = OpenMenu(_targeter);
                var dialog = menu != null ? DialogOf(menu) : null;
                if (dialog == null || dialog.popupWindow == null) return;
                var position = dialog.popupWindow.transform.position;
                if (_last.HasValue) LargestJump = Mathf.Max(LargestJump, Vector3.Distance(_last.Value, position));
                _last = position;
                Frames++;
            }
        }

        private static IEnumerator FlightMapClicks(TestContext test)
        {
            test.Begin("flight map: clicking Duna opens the context menu");
            yield return KspGame.NewGame("autotest-clicks-flight", Game.Modes.SANDBOX);
            yield return KspGame.Launch("Ships/VAB/Jumping Flea.craft");
            yield return Until(() => FlightGlobals.ready && FlightGlobals.ActiveVessel != null, 60f);
            yield return Wait(5f);
            yield return Orbit("Kerbin");
            MapView.EnterMapView();
            yield return Wait(3f);
            var targeter = FlightGlobals.ActiveVessel.orbitTargeter;

            foreach (var state in new[] { DiscoveryState.Characterized, DiscoveryState.Surveyed, DiscoveryState.Resolved })
            {
                Set("Duna", state);
                yield return Frames();
                yield return FrameDuna(test);
                var point = OnScreen(Body("Duna").position);
                if (!test.Check(point.HasValue, state + ": Duna is on screen")) yield break;
                var watcher = new MenuWatcher(targeter);
                Canvas.willRenderCanvases += watcher.OnWillRender;
                yield return RealMouse.Click(point.Value);
                Canvas.willRenderCanvases -= watcher.OnWillRender;
                if (!Clicked(test)) yield break;
                var menu = OpenMenu(targeter);
                var options = menu != null ? OptionsOf(menu).Length : 0;
                var expected = state == DiscoveryState.Characterized ? 2 : state == DiscoveryState.Surveyed ? 1 : 0;
                test.Check(options == expected, $"{state}: a click gives a menu with {options} option(s), expected {expected}");
                yield return test.Screenshot("flight-click-" + state);
                if (menu != null)
                {
                    // The menu follows its body, so small steps are normal; a flicker is a jump.
                    test.Check(watcher.Frames > 5 && watcher.LargestJump < 20f,
                        $"{state}: the menu does not jump: {watcher.LargestJump:0.0} units over {watcher.Frames} frames");
                    SetMenuMode(targeter, 0, null);
                    yield return Wait(1f);
                }
            }
            MapView.ExitMapView();
        }
#endif
    }
}
