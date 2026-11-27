using System;
using System.Reflection;
using HarmonyLib;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Hides the orbit line of bodies whose presentation has no orbit (Unknown).
    ///
    /// The game recomputes OrbitLine.active inside DrawOrbit every frame, and MapView / Kopernicus rewrite
    /// drawMode on map entry and every frame, so setting a field once does not stick. This prefix lets the
    /// game decide for every other body and only vetoes hidden ones; removing the veto restores exactly what
    /// the game would draw. Prefix returning false: skipping the original is the only way to keep the line
    /// from being redrawn, and it only happens for hidden bodies.
    /// </summary>
    [HarmonyPatch(typeof(OrbitRenderer), "DrawOrbit")]
    internal static class OrbitRendererDrawOrbitPatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(OrbitRenderer), "DrawOrbit", new[] { typeof(OrbitRendererBase.DrawMode) });

        private static bool Prefix(OrbitRenderer __instance)
        {
            try
            {
                var body = __instance.celestialBody;
                if (body == null || !PresentationCache.HidesOrbit(body)) return true;
                var line = __instance.OrbitLine;
                if (line != null) line.active = false;
                return false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(OrbitRendererDrawOrbitPatch), e);
                return true;
            }
        }
    }
}
