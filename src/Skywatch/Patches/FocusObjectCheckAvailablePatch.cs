using System;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Screens.Mapview.MapContextMenuOptions;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Removes "Focus" from the map context menu of bodies that cannot be focused (the
    /// PlanetariumCamera.SetTarget patch is the actual guard). Postfix: only turns "available" into
    /// "unavailable".
    /// </summary>
    [HarmonyPatch(typeof(FocusObject), nameof(FocusObject.CheckAvailable))]
    internal static class FocusObjectCheckAvailablePatch
    {
        private static readonly AccessTools.FieldRef<FocusObject, CelestialBody> BodyField =
            AccessTools.FieldRefAccess<FocusObject, CelestialBody>("celestialBody");

        /// <summary>The option's body (private field "celestialBody"); null for vessels.</summary>
        internal static CelestialBody BodyOf(FocusObject option) => BodyField(option);

        public static MethodBase Target() =>
            AccessTools.Method(typeof(FocusObject), nameof(FocusObject.CheckAvailable), Type.EmptyTypes);

        private static void Postfix(FocusObject __instance, ref bool __result)
        {
            try
            {
                if (!__result) return;
                var body = BodyField(__instance);
                if (body != null && PresentationCache.BlocksFocus(body)) __result = false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(FocusObjectCheckAvailablePatch), e);
            }
        }
    }
}
