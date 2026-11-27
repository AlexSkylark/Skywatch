using System;
using System.Reflection;
using HarmonyLib;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Hides the map node of bodies whose presentation has no name (Unknown): the body icon, its name
    /// label and its AN/DN/Ap/Pe nodes all depend on CanDrawAnyIcons, which MapNode asks every frame.
    /// Postfix: the game decides first and Skywatch only turns a "yes" into a "no" for hidden bodies.
    /// </summary>
    [HarmonyPatch(typeof(OrbitRenderer), "CanDrawAnyIcons")]
    internal static class OrbitRendererCanDrawAnyIconsPatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(OrbitRenderer), "CanDrawAnyIcons", Type.EmptyTypes);

        private static void Postfix(OrbitRenderer __instance, ref bool __result)
        {
            try
            {
                if (!__result) return;
                var body = __instance.celestialBody;
                if (body != null && PresentationCache.HidesName(body)) __result = false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(OrbitRendererCanDrawAnyIconsPatch), e);
            }
        }
    }
}
