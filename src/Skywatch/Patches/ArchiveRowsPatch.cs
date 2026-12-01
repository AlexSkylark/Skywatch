using System;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Screens;
using Skywatch.Archive;

namespace Skywatch.Patches
{
    /// <summary>
    /// The R&amp;D science archive lists every body of the system. After it has made its rows, those of bodies the player
    /// does not know are removed. A postfix: nothing is drawn yet, and a mod that rebuilds the list calls this method
    /// again.
    /// </summary>
    [HarmonyPatch(typeof(RDArchivesController), MethodName)]
    internal static class ArchiveRowsPatch
    {
        private const string MethodName = "AddPlanets";

        public static MethodBase Target() => AccessTools.Method(typeof(RDArchivesController), MethodName);

        [HarmonyPriority(Priority.Low)]
        private static void Postfix(RDArchivesController __instance)
        {
            try
            {
                ArchiveFilter.FilterRows(__instance);
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(ArchiveRowsPatch), e);
            }
        }
    }
}
