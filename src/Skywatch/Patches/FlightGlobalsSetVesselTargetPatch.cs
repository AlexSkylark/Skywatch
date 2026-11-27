using System;
using System.Reflection;
using HarmonyLib;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Blocks setting a body that is not Characterized as the vessel's target. Every stock path (context menu,
    /// saved-target restore, Kopernicus' barycenter menu) goes through SetVesselTarget. Null (clearing the
    /// target) always passes. Prefix returning false: the only way to refuse a target before the game applies
    /// it. Low priority so other mods' prefixes on this method run first.
    /// Known limit: mods that write Vessel.targetObject directly bypass this; VisibilityController clears such
    /// targets on OnTargetObjectChanged and on every apply.
    /// </summary>
    [HarmonyPatch(typeof(FlightGlobals), nameof(FlightGlobals.SetVesselTarget))]
    internal static class FlightGlobalsSetVesselTargetPatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(FlightGlobals), nameof(FlightGlobals.SetVesselTarget),
                new[] { typeof(ITargetable), typeof(bool) });

        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(ITargetable tgt)
        {
            try
            {
                var body = tgt as CelestialBody;
                if (body == null || TargetGuard.Allows(body)) return true;
                Log.Info($"Target refused: {body.bodyName} is not characterized yet.");
                return false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(FlightGlobalsSetVesselTargetPatch), e);
                return true;
            }
        }
    }
}
