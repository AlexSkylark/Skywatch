using System;
using System.Reflection;
using HarmonyLib;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Keeps the map camera from focusing a non-focusable body (Unknown, Resolved). Every focus path ends in
    /// SetTarget(MapObject): clicks, Tab, the context menu "Focus", maneuver nodes, map entry. The request is
    /// redirected to a visible target before the game posts its "Focus: name" message.
    /// Low priority so other mods' prefixes run first; returning false (skip) only happens when no visible
    /// fallback exists, so the camera never ends up on a hidden body.
    /// </summary>
    [HarmonyPatch(typeof(PlanetariumCamera), nameof(PlanetariumCamera.SetTarget), new[] { typeof(MapObject) })]
    internal static class PlanetariumCameraSetTargetPatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(PlanetariumCamera), nameof(PlanetariumCamera.SetTarget), new[] { typeof(MapObject) });

        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(PlanetariumCamera __instance, ref MapObject tgt)
        {
            try
            {
                if (tgt == null) return true;
                var body = tgt.celestialBody;
                if (body == null || !PresentationCache.BlocksFocus(body)) return true;

                var fallback = Fallback(__instance, tgt);
                Log.Debug($"Focus on {body.bodyName} redirected to {(fallback != null ? fallback.name : "nothing")}.");
                if (fallback == null) return false;
                tgt = fallback;
                return true;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(PlanetariumCameraSetTargetPatch), e);
                return true;
            }
        }

        /// <summary>The current target if it is still focusable, else the active vessel, else the home world.</summary>
        internal static MapObject Fallback(PlanetariumCamera camera, MapObject rejected)
        {
            var current = camera != null ? camera.target : null;
            if (IsFocusable(current) && current != rejected) return current;

            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.fetch != null)
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel != null && vessel.mapObject != null) return vessel.mapObject;
            }

            var home = FlightGlobals.GetHomeBody();
            if (home != null && IsFocusable(home.MapObject)) return home.MapObject;
            return null;
        }

        private static bool IsFocusable(MapObject mapObject)
        {
            if (mapObject == null) return false;
            var body = mapObject.celestialBody;
            return body == null || !PresentationCache.BlocksFocus(body);
        }
    }
}
