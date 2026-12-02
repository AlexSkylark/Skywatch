using System;
using Skywatch.Core.Levels;
using Skywatch.Core.Survey;
using UnityEngine;

namespace Skywatch.Observatory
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

        /// <summary>The current offer, or null when no game is loaded.</summary>
        public static PurchaseDecision Current()
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || scenario.Observatory == null || HighLogic.CurrentGame == null) return null;

            var mode = scenario.Mode;
            var level = scenario.Observatory.Level;
            var settings = SettingsLoader.Current;
            var currency = LevelPurchase.CurrencyOf(mode);
            var price = ModifiedPrice(currency, ChargeBase(currency, LevelPurchase.BasePrice(mode, level, settings)));
            return LevelPurchase.Decide(mode, level, settings, Balance(currency), price);
        }

        /// <summary>The amount handed to the game, which then applies strategies by itself: difficulty included.</summary>
        private static double ChargeBase(PurchaseCurrency currency, double configured)
        {
            // The difficulty setting is about losing funds; stock prices nothing of this kind in science.
            return currency == PurchaseCurrency.Funds
                ? configured * HighLogic.CurrentGame.Parameters.Career.FundsLossMultiplier
                : configured;
        }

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

        /// <summary>Asks the player to confirm the next level; does nothing if it cannot be bought.</summary>
        public static void Request()
        {
            try
            {
                if (_dialog != null) return;
                var decision = Current();
                if (decision == null) return;
                if (!decision.CanBuy)
                {
                    Post(ObservatoryText.PurchaseReason(decision.Block));
                    return;
                }

                var message = ObservatoryText.Price(decision.Currency, decision.Price) + "\n\n" +
                              ObservatoryText.ChangesText(decision.Changes);
                var nextLevel = decision.NextLevel;
                InputLockManager.SetControlLock(DialogLocks(), ConfirmLockId);
                _dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("SkywatchUpgrade", message, ObservatoryText.UpgradeTitle(nextLevel),
                        HighLogic.UISkin,
                        new DialogGUIButton(ObservatoryText.Upgrade, () => Confirm(nextLevel)),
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
                var decision = Current();
                if (decision == null || decision.Level >= expectedLevel) return;
                if (!decision.CanBuy || decision.NextLevel != expectedLevel)
                {
                    Post(ObservatoryText.PurchaseReason(decision.Block));
                    return;
                }
                Buy(decision);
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
            var amount = ChargeBase(decision.Currency,
                LevelPurchase.BasePrice(scenario.Mode, scenario.Observatory.Level, settings));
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

        private static void Post(string message) =>
            ScreenMessages.PostScreenMessage(message, 5f, ScreenMessageStyle.UPPER_CENTER);
    }
}
