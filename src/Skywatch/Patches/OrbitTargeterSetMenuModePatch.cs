using System;
using System.Reflection;
using HarmonyLib;
using Skywatch.Visibility;

namespace Skywatch.Patches
{
    /// <summary>
    /// Keeps the flight map from opening a body's context menu when Skywatch removes every option in it
    /// (a Resolved body can be neither focused nor targeted). Without this the player gets an empty popup with
    /// only the body's name. The menu holds exactly two options, "Set as Target" and "Focus View".
    /// Prefix returning false: the menu must not be created; the targeter simply stays as it was. Low priority so
    /// other mods' prefixes run first.
    /// </summary>
    [HarmonyPatch(typeof(OrbitTargeter), "SetMenuMode")]
    internal static class OrbitTargeterSetMenuModePatch
    {
        private const int TargetMenuMode = 2; // OrbitTargeter.MenuDrawMode.TARGET (private enum: OFF, PATCH, TARGET)

        public static MethodBase Target() => AccessTools.Method(typeof(OrbitTargeter), "SetMenuMode");

        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length < 2 || Convert.ToInt32(__args[0]) != TargetMenuMode) return true;
                var driver = __args[1] as OrbitDriver;
                if (driver == null) return true;
                var body = driver.celestialBody;
                if (body == null) return true;
                if (!PresentationCache.BlocksFocus(body) || TargetGuard.Allows(body)) return true;
                Log.Debug($"Context menu for {body.bodyName} not opened: no option available.");
                return false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(OrbitTargeterSetMenuModePatch), e);
                return true;
            }
        }
    }
}
