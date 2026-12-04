using System;
using HarmonyLib;
using KSP.UI.Screens;
using Skywatch.Building;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Text;

namespace Skywatch.Patches
{
    /// <summary>
    /// While the pointer is over the upgrade button, stock shows the next level's stats and, without a stock
    /// facility, blanks the text. For the Observatory, shows what the next level changes and the current stats again.
    /// </summary>
    [HarmonyPatch]
    internal static class KscFacilityContextMenuPreviewPatch
    {
        public static System.Reflection.MethodBase Target() =>
            AccessTools.Method(typeof(KSCFacilityContextMenu), nameof(KSCFacilityContextMenu.PreviewNextLevel));

        [HarmonyTargetMethod]
        private static System.Reflection.MethodBase TargetMethod() => Target();

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(KSCFacilityContextMenu __instance, SpaceCenterBuilding ___host, bool previewState)
        {
            try
            {
                if (!(___host is ObservatoryBuilding)) return;
                var decision = LevelUpgrade.Current();
                if (decision == null) return;

                if (previewState && decision.Changes.Count > 0)
                {
                    var text = "";
                    foreach (var change in decision.Changes)
                        text += (text.Length > 0 ? "\n" : "") + ObservatoryText.Change(change);
                    __instance.levelStatsText.text =
                        "<color=" + XKCDColors.HexFormat.ElectricLime + ">" + text + "</color>";
                }
                else
                {
                    __instance.levelStatsText.text = KscFacilityContextMenuValuesPatch.Stats(decision.Level);
                }
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(KscFacilityContextMenuPreviewPatch), e);
            }
        }
    }
}
