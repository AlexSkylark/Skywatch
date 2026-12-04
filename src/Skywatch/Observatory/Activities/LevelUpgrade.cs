using System;
using Skywatch.Core.Levels;
using Skywatch.Core.Survey;
using UnityEngine;
using Skywatch.PerSave;
using Skywatch.Config;
using Skywatch.Observatory.Text;
using Skywatch.Observatory.Window;

namespace Skywatch.Observatory.Activities
{
    /// <summary>
    /// Buying an Observatory level in the running game. The decision is Core's; this applies the game's price
    /// modifiers, asks for confirmation, charges with the reason stock uses for facility upgrades and saves.
    /// </summary>
    internal static class LevelUpgrade
    {
        private const string ConfirmLockId = "SkywatchUpgradeConfirm";

        private static PopupDialog _dialog;

        /// <summary>True while the confirmation is on screen.</summary>
        public static bool Confirming => _dialog != null;

        /// <summary>
        /// The construction budget of the integration that provides one, or null. Written by that integration only
        /// while it is active.
        /// </summary>
        public static ILevelConstruction Construction { get; set; }

        /// <summary>
        /// True when a mod that takes over the stock upgrade button is installed but its integration is off: the
        /// stock menu then cannot reach Skywatch, so it shows no upgrade button (the window sells directly).
        /// </summary>
        public static bool MenuUpgradeUnreachable { get; set; }

        /// <summary>The offer with the construction project that shapes it.</summary>
        public sealed class State
        {
            public PurchaseDecision Decision;
            public ConstructionProject Project;

            /// <summary>Funds left to pay of <see cref="Project"/>.</summary>
            public double Remaining;

            /// <summary>True when the level is paid by the construction budget.</summary>
            public bool Budget;
        }

        /// <summary>The current offer, or null when no game is loaded.</summary>
        public static PurchaseDecision Current()
        {
            var state = CurrentState();
            return state != null ? state.Decision : null;
        }

        /// <summary>The current offer and its construction project, or null when no game is loaded.</summary>
        public static State CurrentState()
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || scenario.Observatory == null || HighLogic.CurrentGame == null) return null;

            var mode = scenario.Mode;
            var level = scenario.Observatory.Level;
            var settings = SettingsLoader.Current;
            var options = OptionsReader.Current();
            var currency = LevelPurchase.CurrencyOf(mode);
            // The amount handed to the game, which then applies strategies by itself. The funds penalty is the
            // difficulty setting about losing funds; stock prices nothing of this kind in science.
            var charge = LevelPurchase.ChargeBase(mode, level, settings, OptionsReader.FundsPenalty(), options);
            var state = new State();
            var construction = Construction;
            if (construction != null)
            {
                try
                {
                    // A project that exists blocks every purchase, even if the budget stopped handling upgrades since.
                    state.Project = construction.Project(out state.Remaining);
                    state.Budget = construction.Handles;
                }
                catch (Exception e)
                {
                    PatchRegistryReport("LevelUpgrade.Construction", e);
                    state.Project = null;
                    state.Budget = false;
                }
            }
            var route = state.Budget ? PurchaseRoute.ConstructionBudget : PurchaseRoute.Direct;
            state.Decision = LevelPurchase.Decide(mode, level, settings, options, Balance(currency),
                ModifiedPrice(currency, charge), route, state.Project);
            return state;
        }

        private static void PatchRegistryReport(string name, Exception e) => Patches.PatchRegistry.ReportError(name, e);

        /// <summary>What the game will actually take for <paramref name="amount"/> (strategies applied).</summary>
        private static double ModifiedPrice(PurchaseCurrency currency, double amount)
        {
            if (currency == PurchaseCurrency.None || amount <= 0) return 0;
            var funds = currency == PurchaseCurrency.Funds;
            var query = CurrencyModifierQuery.RunQuery(TransactionReasons.StructureConstruction,
                funds ? -(float)amount : 0f, funds ? 0f : -(float)amount, 0f);
            return -query.GetTotal(funds ? Currency.Funds : Currency.Science);
        }

        private static double Balance(PurchaseCurrency currency)
        {
            if (currency == PurchaseCurrency.Funds) return Funding.Instance != null ? Funding.Instance.Funds : 0;
            if (currency == PurchaseCurrency.Science)
                return ResearchAndDevelopment.Instance != null ? ResearchAndDevelopment.Instance.Science : 0;
            return 0;
        }

        /// <summary>
        /// A request to upgrade (the building's button or the window), decided by Core: confirm and buy or start a
        /// project, give the reason, prioritise the open project, or offer to cancel it.
        /// </summary>
        public static void Request()
        {
            try
            {
                if (_dialog != null) return;
                var state = CurrentState();
                if (state == null) return;
                var decision = state.Decision;
                switch (LevelPurchase.Request(decision, state.Project))
                {
                    case RequestAction.ShowReason:
                        Post(ObservatoryText.PurchaseReason(decision.Block, decision.BuildingLevel));
                        return;
                    case RequestAction.Prioritise:
                        Construction.Prioritise();
                        Post(ObservatoryText.ConstructionPrioritised);
                        Refresh();
                        return;
                    case RequestAction.OfferCancel:
                        Construction.OfferCancel();
                        return;
                }

                var message = (state.Budget
                                  ? ObservatoryText.ConstructionCost(decision.Price)
                                  : ObservatoryText.PriceRich(decision.Currency, decision.Price)) + "\n\n" +
                              ObservatoryText.ChangesText(decision.Changes);
                var nextLevel = decision.NextLevel;
                var budget = state.Budget;
                InputLockManager.SetControlLock(DialogLocks(), ConfirmLockId);
                _dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("SkywatchUpgrade", message,
                        budget ? ObservatoryText.ConstructionTitle(nextLevel) : ObservatoryText.UpgradeTitle(nextLevel),
                        HighLogic.UISkin,
                        new DialogGUIButton(budget ? ObservatoryText.ConstructionStart : ObservatoryText.Upgrade,
                            () => Confirm(nextLevel)),
                        new DialogGUIButton(ObservatoryText.Cancel, Closed)),
                    false, HighLogic.UISkin);
                _dialog.OnDismiss = Closed;
            }
            catch (Exception e)
            {
                Closed();
                Log.Exception(e, "LevelUpgrade.Request");
            }
        }

        private static void Refresh()
        {
            if (ObservatoryWindow.Instance != null) ObservatoryWindow.Instance.MarkDirty();
        }

        private static ControlTypes DialogLocks() => HighLogic.LoadedScene == GameScenes.SPACECENTER
            ? ControlTypes.KSC_FACILITIES | ControlTypes.KSC_UI
            : ControlTypes.MAP_UI | ControlTypes.TARGETING | ControlTypes.TRACKINGSTATION_UI;

        private static void Closed()
        {
            _dialog = null;
            InputLockManager.RemoveControlLock(ConfirmLockId);
            if (ObservatoryWindow.Instance != null) ObservatoryWindow.Instance.MarkDirty();
        }

        /// <summary>Closes an open confirmation without buying (scene change).</summary>
        public static void Abandon()
        {
            if (_dialog != null) _dialog.Dismiss();
            Closed();
        }

        /// <summary>The dialog's Upgrade button. Decides again: funds or science may have changed.</summary>
        internal static void Confirm(int expectedLevel)
        {
            try
            {
                var state = CurrentState();
                if (state == null || state.Decision.Level >= expectedLevel) return;
                var decision = state.Decision;
                if (!decision.CanBuy || decision.NextLevel != expectedLevel)
                {
                    Post(ObservatoryText.PurchaseReason(decision.Block, decision.BuildingLevel));
                    return;
                }
                if (state.Budget) StartConstruction(decision);
                else Buy(decision);
            }
            catch (Exception e)
            {
                Log.Exception(e, "LevelUpgrade.Confirm");
            }
            finally
            {
                Closed();
            }
        }

        private static void Buy(PurchaseDecision decision)
        {
            var scenario = SkywatchScenario.Instance;
            var settings = SettingsLoader.Current;
            var amount = LevelPurchase.ChargeBase(scenario.Mode, scenario.Observatory.Level, settings,
                OptionsReader.FundsPenalty(), OptionsReader.Current());
            if (!LevelPurchase.Apply(scenario.Observatory, decision, settings)) return;

            if (amount > 0)
            {
                if (decision.Currency == PurchaseCurrency.Funds)
                    Funding.Instance.AddFunds(-amount, TransactionReasons.StructureConstruction);
                else
                    ResearchAndDevelopment.Instance.AddScience(-(float)amount,
                        TransactionReasons.StructureConstruction);
            }

            Post(ObservatoryText.Upgraded(decision.NextLevel));
            // The log stays English whatever the player's language: it writes its own numbers.
            Log.Info($"Observatory upgraded to level {decision.NextLevel} " +
                     $"({decision.Price.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} " +
                     $"{(decision.Currency == PurchaseCurrency.Science ? "science" : "funds")})");
            // As stock does after a facility upgrade.
            GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);
        }

        /// <summary>Opens a project in the construction budget at Skywatch's final price. No funds are taken.</summary>
        private static void StartConstruction(PurchaseDecision decision)
        {
            Construction.Start(decision.NextLevel, decision.Price);
            Post(ObservatoryText.ConstructionStarted(decision.NextLevel));
            Log.Info($"Observatory construction of level {decision.NextLevel} requested " +
                     $"({decision.Price.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} funds)");
            SaveSoon();
        }

        /// <summary>
        /// A construction project for <paramref name="level"/> has been paid off: raises the level if Core's rule allows
        /// it, through the same path as a purchase without the charge. False when there is no game to apply it to
        /// (no scenario): the caller then leaves the project open.
        /// </summary>
        public static bool CompleteConstruction(int level)
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || scenario.Observatory == null || HighLogic.CurrentGame == null) return false;
            try
            {
                var result = LevelPurchase.Complete(scenario.Observatory, level, scenario.Mode, OptionsReader.Current(),
                    SettingsLoader.Current);
                if (result == CompletionResult.Applied)
                {
                    Post(ObservatoryText.Upgraded(level));
                    Log.Info($"Observatory upgraded to level {level} (construction)");
                    Refresh();
                    SaveSoon();
                }
                else
                {
                    Log.Info($"Observatory construction of level {level} closed without a change: {result}");
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "LevelUpgrade.CompleteConstruction");
            }
            return true;
        }

        /// <summary>
        /// Saves in the next frame, not now: the budget finishes closing the project (and records the day it
        /// progressed) after the code that called us returns, and the saved game must not hold the new level with the
        /// project still open.
        /// </summary>
        private static void SaveSoon() => SaveLater.Run();

        private static void Post(string message) =>
            ScreenMessages.PostScreenMessage(message, 5f, ScreenMessageStyle.UPPER_CENTER);
    }
}
