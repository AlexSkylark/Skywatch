using System;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Screens;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Ignores Tracking Station clicks on the icon of a non-focusable body (Resolved shows its icon). The stock
    /// handler calls PlanetariumCamera.SetTarget(CelestialBody), which looks the body up by name in the camera's
    /// target list; Skywatch removed it from that list, and the stock fallback then dereferences the missing active
    /// vessel (NullReferenceException found in game). PlanetariumCameraSetTargetBodyPatch covers the same call, but
    /// SetTarget(CelestialBody) is a one-line method the Mono JIT may inline into this handler; the handler itself
    /// is invoked through an event delegate and cannot be inlined.
    /// Prefix returning false: the click must not reach the lookup. Low priority so other mods' prefixes run first.
    /// </summary>
    [HarmonyPatch(typeof(SpaceTracking), "onCBIconClicked")]
    internal static class SpaceTrackingOnCBIconClickedPatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(SpaceTracking), "onCBIconClicked", new[] { typeof(CelestialBody) });

        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(CelestialBody data)
        {
            try
            {
                if (data == null || !PresentationCache.BlocksFocus(data)) return true;
                Log.Debug($"Tracking Station click on {data.bodyName} ignored: not focusable.");
                return false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(SpaceTrackingOnCBIconClickedPatch), e);
                return true;
            }
        }
    }
}
