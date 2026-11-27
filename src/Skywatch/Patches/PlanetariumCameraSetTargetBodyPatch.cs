using System;
using System.Reflection;
using HarmonyLib;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Ignores requests to focus a non-focusable body by CelestialBody (clicking a Resolved body's icon in the
    /// Tracking Station calls this). The stock method looks the body up by name in PlanetariumCamera.targets;
    /// Skywatch removed it from that list, so the lookup fails and the game falls back to the active vessel,
    /// which does not exist in the Tracking Station (NullReferenceException). The SetTarget(MapObject) patch is
    /// never reached on this path.
    /// Prefix returning false: the request must not reach the name lookup. The result is the current target's
    /// index, as if the camera had stayed where it was. Low priority so other mods' prefixes run first.
    /// </summary>
    [HarmonyPatch(typeof(PlanetariumCamera), nameof(PlanetariumCamera.SetTarget), new[] { typeof(CelestialBody) })]
    internal static class PlanetariumCameraSetTargetBodyPatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(PlanetariumCamera), nameof(PlanetariumCamera.SetTarget), new[] { typeof(CelestialBody) });

        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(PlanetariumCamera __instance, CelestialBody body, ref int __result)
        {
            try
            {
                if (body == null || !PresentationCache.BlocksFocus(body)) return true;
                __result = __instance.targets != null ? __instance.targets.IndexOf(__instance.target) : -1;
                Log.Debug($"Focus on {body.bodyName} ignored: not focusable.");
                return false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(PlanetariumCameraSetTargetBodyPatch), e);
                return true;
            }
        }
    }
}
