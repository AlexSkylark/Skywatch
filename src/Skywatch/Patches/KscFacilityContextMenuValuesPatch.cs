using System;
using HarmonyLib;
using KSP.Localization;
using KSP.UI.Screens;
using Skywatch.Building;
using Skywatch.Core.Levels;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Text;
using TMPro;
using UnityEngine.UI;

namespace Skywatch.Patches
{
    /// <summary>
    /// The stock facility menu, for the Observatory only: level, stats, price and upgrade button from Core's decision
    /// (the building has no stock facility, so the menu would show level 1 and no upgrade). Without this patch the
    /// button stays disabled and the window still sells.
    /// </summary>
    [HarmonyPatch]
    internal static class KscFacilityContextMenuValuesPatch
    {
        public static System.Reflection.MethodBase Target() =>
            AccessTools.Method(typeof(KSCFacilityContextMenu), "OnFacilityValuesModified");

        [HarmonyTargetMethod]
        private static System.Reflection.MethodBase TargetMethod() => Target();

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(KSCFacilityContextMenu __instance, SpaceCenterBuilding ___host,
            Button ___UpgradeButton, TextMeshProUGUI ___UpgradeButtonText)
        {
            try
            {
                if (!(___host is ObservatoryBuilding)) return;
                var state = LevelUpgrade.CurrentState();
                if (state == null) return;
                var decision = state.Decision;

                __instance.levelFieldText.text = Localizer.Format("#autoLOC_475323", decision.Level);
                __instance.levelStatsText.text = Stats(decision.Level);

                if (___UpgradeButton == null || ___UpgradeButtonText == null) return;
                if (decision.Currency == PurchaseCurrency.None || LevelUpgrade.MenuUpgradeUnreachable)
                {
                    ___UpgradeButton.gameObject.SetActive(false);
                    return;
                }
                if (state.Project != null)
                {
                    // Pressing it again prioritises the project, then offers to cancel it.
                    ___UpgradeButton.interactable = true;
                    ___UpgradeButtonText.text = ObservatoryText.UnderConstruction(decision.BuildingLevel) + "\n" +
                                                ObservatoryText.ConstructionLeftRich(state.Remaining) +
                                                (state.Project.IsPriority
                                                    ? " · " + ObservatoryText.ConstructionPriority
                                                    : "");
                    return;
                }
                ___UpgradeButton.interactable = decision.CanBuy;
                ___UpgradeButtonText.text = decision.NextLevel == 0
                    ? ObservatoryText.PurchaseReason(decision.Block)
                    : (decision.CanBuy ? ObservatoryText.Upgrade : ObservatoryText.PurchaseReason(decision.Block)) +
                      "\n" + ObservatoryText.PriceRich(decision.Currency, decision.Price);
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(KscFacilityContextMenuValuesPatch), e);
            }
        }

        /// <summary>What a level does, one thing per line.</summary>
        internal static string Stats(int level)
        {
            var settings = SettingsLoader.Current.Level(level);
            return ObservatoryText.ReachLine(settings.Reach) + "\n" +
                   ObservatoryText.CapacityLine(settings.Capacity) + "\n" +
                   ObservatoryText.SpeedLine(settings.Speed);
        }
    }
}
