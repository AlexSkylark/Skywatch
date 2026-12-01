using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Screens;
using Skywatch.Archive;

namespace Skywatch.Patches
{
    /// <summary>
    /// The archive's results, filters, counts and instructor all come from the screen's own list of science subjects.
    /// Before it is read, subjects about bodies the player does not know are left out of it. A prefix that never skips the
    /// game's method; the R&amp;D data keeps every subject.
    /// </summary>
    [HarmonyPatch(typeof(RDArchivesController), MethodName)]
    internal static class ArchiveSubjectsPatch
    {
        private const string MethodName = "CacheReportLists";

        public static MethodBase Target() => AccessTools.Method(typeof(RDArchivesController), MethodName);

        [HarmonyPriority(Priority.Low)]
        private static void Prefix(RDArchivesController __instance, ref List<ScienceSubject> ___subjects)
        {
            try
            {
                ___subjects = ArchiveFilter.FilterSubjects(__instance, ___subjects);
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(ArchiveSubjectsPatch), e);
            }
        }
    }
}
