using System;
using Skywatch.ContractFiltering;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Window;
using UnityEngine;

namespace Skywatch.PerSave
{
    /// <summary>
    /// Applies the options the player changes in a running game. The stock difficulty dialog replaces the game's
    /// parameters when it closes and fires <c>OnDifficultySettingsDismiss</c> after that (it never fires
    /// <c>OnGameSettingsApplied</c>), so OK is the moment to apply: every offer is checked again, the cap of every
    /// campaign subject is written again and the Observatory window redraws with the new prices. Cancel changes nothing:
    /// the game restores the previous values by itself.
    ///
    /// Added by SkywatchScenario.OnAwake in every scene. Keeps no options: they are read from the game when needed.
    /// </summary>
    internal sealed class OptionsController : MonoBehaviour
    {
        private void Awake()
        {
            try
            {
                GameEvents.OnDifficultySettingsDismiss.Add(OnDismiss);
            }
            catch (Exception e)
            {
                Log.Exception(e, "OptionsController.Awake");
            }
        }

        private void OnDestroy()
        {
            GameEvents.OnDifficultySettingsDismiss.Remove(OnDismiss);
        }

        private void OnDismiss(DifficultyOptionsMenu menu, bool commitChanges)
        {
            try
            {
                if (!commitChanges || SkywatchScenario.Instance == null) return;
                Apply();
            }
            catch (Exception e)
            {
                Log.Exception(e, "OptionsController.OnDismiss");
            }
        }

        /// <summary>Applies the game's current options to what depends on them while the game runs.</summary>
        internal static void Apply()
        {
            var options = OptionsReader.Current();
            var changed = CampaignSubjects.RefreshCaps(SettingsLoader.Current, options);
            if (ContractFilterController.Instance != null) ContractFilterController.Instance.RequestSweep();
            if (ObservatoryWindow.Instance != null) ObservatoryWindow.Instance.MarkDirty();
            Log.Info($"Options applied ({options}): {changed} campaign caps rewritten.");
        }
    }
}
