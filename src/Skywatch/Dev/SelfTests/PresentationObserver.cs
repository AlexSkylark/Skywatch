#if DEBUG
using KSP.UI.Screens.Mapview;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Patches;
using Skywatch.Visibility;
using UnityEngine;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Reads what the game actually presents for a body, from the game objects (renderers, orbit line,
    /// map node, camera target list), never from Skywatch's cache alone.
    ///
    /// An element the game shows reads as true. An element that is off reads as false when it is expected
    /// hidden, or when Skywatch is the one keeping it off; otherwise it reads as null, because the game or a
    /// planet pack hides it on its own (distance fade, map filters, barycenters) and that is not Skywatch's
    /// call ("characterized restores, never forces").
    /// Targetability has no read-only observable in the game: it reads the guard's decision, and counts as
    /// allowed if the SetVesselTarget patch is not installed.
    /// </summary>
    internal static class PresentationObserver
    {
        public static ObservedPresentation Observe(CelestialBody body, BodyPresentation expected)
        {
            var scene = HighLogic.LoadedScene;
            var flight = HighLogic.LoadedSceneIsFlight;
            var mapShown = scene == GameScenes.TRACKSTATION || (flight && MapView.MapIsEnabled);

            var observed = new ObservedPresentation { ShowBody = ObserveBody(body, expected.ShowBody) };
            if (mapShown)
            {
                observed.ShowOrbit = ObserveOrbit(body, expected.ShowOrbit);
                observed.ShowName = ObserveName(body, expected.ShowName);
            }
            if (scene == GameScenes.TRACKSTATION || flight)
                observed.Focusable = ObserveFocus(body, expected.Focusable);
            if (flight)
                observed.Targetable = ObserveTarget(body);
            return observed;
        }

        public static bool TargetPatchInstalled() =>
            PatchRegistry.IsInstalled(FlightGlobalsSetVesselTargetPatch.Target());

        private static bool? ObserveBody(CelestialBody body, bool expectedShown)
        {
            var root = body.scaledBody;
            if (root == null || !root.activeInHierarchy) return null;

            // An enabled driver means the game decides (it turns the renderers on when close/large enough).
            foreach (var fader in root.GetComponentsInChildren<ScaledSpaceFader>(true))
            {
                if (fader != null && fader.enabled) return true;
            }
            foreach (var atmosphere in root.GetComponentsInChildren<AtmosphereFromGround>(true))
            {
                if (atmosphere != null && atmosphere.enabled) return true;
            }
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null && renderer.enabled) return true;
            }
            return Off(expectedShown, ScaledMeshHider.IsHidden(body));
        }

        private static bool? ObserveOrbit(CelestialBody body, bool expectedShown)
        {
            if (body.orbitDriver == null) return null;
            var renderer = body.orbitDriver.Renderer;
            if (renderer == null || renderer.OrbitLine == null) return null;
            if (renderer.OrbitLine.active) return true;
            return Off(expectedShown, PresentationCache.HidesOrbit(body));
        }

        private static bool? ObserveName(CelestialBody body, bool expectedShown)
        {
            var mapObject = body.MapObject;
            if (mapObject == null) return null;
            MapNode node = mapObject.uiNode;
            if (node == null) return null;
            var icon = node.VisualIconData;
            if (icon == null) return null;
            if (icon.visible && icon.iconEnabled) return true;
            return Off(expectedShown, PresentationCache.HidesName(body));
        }

        private static bool? ObserveFocus(CelestialBody body, bool expectedAllowed)
        {
            var camera = PlanetariumCamera.fetch;
            var mapObject = body.MapObject;
            if (camera == null || camera.targets == null || mapObject == null) return null;
            if (camera.targets.Contains(mapObject)) return true;
            return Off(expectedAllowed, FocusTargets.WasRemovedBySkywatch(mapObject));
        }

        private static bool? ObserveTarget(CelestialBody body)
        {
            if (!TargetPatchInstalled()) return true;
            return TargetGuard.Allows(body);
        }

        /// <summary>An element that is off: hidden as expected, hidden by Skywatch, or the game's own choice (null).</summary>
        private static bool? Off(bool expectedShown, bool hiddenBySkywatch)
        {
            if (!expectedShown || hiddenBySkywatch) return false;
            return null;
        }
    }
}
#endif
