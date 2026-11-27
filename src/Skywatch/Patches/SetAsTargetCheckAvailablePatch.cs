using System;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Screens.Mapview.MapContextMenuOptions;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Removes "Set as Target" from the map context menu of bodies that cannot be targeted, so the player
    /// does not get an option that silently does nothing (the SetVesselTarget patch is the actual guard).
    /// Postfix: only turns an available option into an unavailable one.
    /// </summary>
    [HarmonyPatch(typeof(SetAsTarget), nameof(SetAsTarget.CheckAvailable))]
    internal static class SetAsTargetCheckAvailablePatch
    {
        private static readonly AccessTools.FieldRef<SetAsTarget, ITargetable> TargetField =
            AccessTools.FieldRefAccess<SetAsTarget, ITargetable>("tgt");

        /// <summary>The option's target (private field "tgt").</summary>
        internal static ITargetable TargetOf(SetAsTarget option) => TargetField(option);

        public static MethodBase Target() =>
            AccessTools.Method(typeof(SetAsTarget), nameof(SetAsTarget.CheckAvailable), Type.EmptyTypes);

        private static void Postfix(SetAsTarget __instance, ref bool __result)
        {
            try
            {
                if (!__result) return;
                var body = TargetField(__instance) as CelestialBody;
                if (body != null && !TargetGuard.Allows(body)) __result = false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(SetAsTargetCheckAvailablePatch), e);
            }
        }
    }
}
