using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Levels
{
    /// <summary>What a level is paid with.</summary>
    public enum PurchaseCurrency
    {
        None = 0,
        Funds = 1,
        Science = 2,
    }

    /// <summary>Why the next level cannot be bought, in the order the rule checks.</summary>
    public enum PurchaseBlock
    {
        None = 0,
        DiscoveryOff = 1,
        HighestLevel = 2,
        NotEnoughFunds = 3,
        NotEnoughScience = 4,

        /// <summary>A construction project for a level is open; no level is sold while it is.</summary>
        UnderConstruction = 5,
    }

    /// <summary>How a purchase is paid, as the caller's game setup says.</summary>
    public enum PurchaseRoute
    {
        /// <summary>The funds or science are taken at once (the default).</summary>
        Direct = 0,

        /// <summary>
        /// A construction budget pays the level over time, so having the funds now does not matter. Only funds can take
        /// this route; science is always paid directly.
        /// </summary>
        ConstructionBudget = 1,
    }

    /// <summary>The construction project of another mod's budget for the next level, as the layer reads it.</summary>
    public sealed class ConstructionProject
    {
        public ConstructionProject(int level, bool isPriority)
        {
            Level = level;
            IsPriority = isPriority;
        }

        /// <summary>The level being built.</summary>
        public int Level { get; }

        public bool IsPriority { get; }
    }

    /// <summary>What a request to upgrade does.</summary>
    public enum RequestAction
    {
        /// <summary>Ask the player to confirm, then start the project (or buy, on the direct route).</summary>
        Confirm = 0,

        /// <summary>Say why the level cannot be bought.</summary>
        ShowReason = 1,

        /// <summary>Make the open project the priority one.</summary>
        Prioritise = 2,

        /// <summary>Open the construction budget's own cancel dialog.</summary>
        OfferCancel = 3,
    }

    /// <summary>The result of a finished construction project meeting the saved level.</summary>
    public enum CompletionResult
    {
        Applied = 0,
        DiscoveryOff = 1,
        AlreadyAtLevel = 2,
        NotTheNextLevel = 3,
    }

    /// <summary>What a level can add over the one before.</summary>
    public enum LevelFeature
    {
        Reach = 0,
        Capacity = 1,
        Speed = 2,

        /// <summary>The level starts surveying the sky in sectors.</summary>
        Sectors = 3,
    }

    public sealed class LevelChange
    {
        public LevelChange(LevelFeature feature, double from, double to)
        {
            Feature = feature;
            From = from;
            To = to;
        }

        public LevelFeature Feature { get; }
        public double From { get; }
        public double To { get; }
    }

    public sealed class PurchaseDecision
    {
        internal PurchaseDecision(PurchaseBlock block, int level, int nextLevel, PurchaseCurrency currency, double price,
            IList<LevelChange> changes, int buildingLevel = 0)
        {
            Block = block;
            Level = level;
            NextLevel = nextLevel;
            Currency = currency;
            Price = price;
            Changes = changes;
            BuildingLevel = buildingLevel;
        }

        public bool CanBuy => Block == PurchaseBlock.None;
        public PurchaseBlock Block { get; }

        /// <summary>The level the game works at now (the highest of the list when discovery is off).</summary>
        public int Level { get; }

        /// <summary>The level on offer, or 0 when there is none.</summary>
        public int NextLevel { get; }

        public PurchaseCurrency Currency { get; }

        /// <summary>The final price of <see cref="NextLevel"/>, as the game charges it.</summary>
        public double Price { get; }

        /// <summary>What <see cref="NextLevel"/> changes; empty when there is no next level.</summary>
        public IList<LevelChange> Changes { get; }

        /// <summary>The level a construction project is building, or 0 when none is open.</summary>
        public int BuildingLevel { get; }
    }

    /// <summary>
    /// The one rule for buying Observatory levels, used by every place that sells them: only the next level, never down,
    /// paid in funds (Career) or science (Science mode). Price modifiers are the game's: the caller passes the price it
    /// will actually take.
    /// </summary>
    public static class LevelPurchase
    {
        private static readonly LevelChange[] NoChanges = new LevelChange[0];

        public static PurchaseCurrency CurrencyOf(GameModeKind mode)
        {
            switch (mode)
            {
                case GameModeKind.Career: return PurchaseCurrency.Funds;
                case GameModeKind.Science: return PurchaseCurrency.Science;
                default: return PurchaseCurrency.None;
            }
        }

        /// <summary>A saved level brought into the list. The saved value itself is never changed.</summary>
        public static int EffectiveLevel(int savedLevel, SkywatchSettings settings) =>
            Math.Max(1, Math.Min(savedLevel, settings.LevelCount));

        /// <summary>The level shown: the saved one where there is discovery, otherwise the highest.</summary>
        public static int DisplayLevel(GameModeKind mode, int savedLevel, SkywatchSettings settings,
            GameOptions options) =>
            DiscoveryDefaults.HidesBodies(mode, options) ? EffectiveLevel(savedLevel, settings) : settings.LevelCount;

        /// <summary>The configured price of the next level for this mode, before the game's modifiers; 0 if none.</summary>
        public static double BasePrice(GameModeKind mode, int savedLevel, SkywatchSettings settings)
        {
            var level = EffectiveLevel(savedLevel, settings);
            var currency = CurrencyOf(mode);
            if (currency == PurchaseCurrency.None || level >= settings.LevelCount) return 0;
            var next = settings.Level(level + 1);
            return currency == PurchaseCurrency.Funds ? next.UpgradeFunds : next.UpgradeScience;
        }

        /// <summary>
        /// The amount handed to the game for the next level: <see cref="BasePrice"/> times the funds penalty (Career) and
        /// the save's price option, rounded. The game then applies strategies to it by itself.
        /// </summary>
        public static double ChargeBase(GameModeKind mode, int savedLevel, SkywatchSettings settings, double fundsPenalty,
            GameOptions options)
        {
            var configured = BasePrice(mode, savedLevel, settings);
            switch (CurrencyOf(mode))
            {
                case PurchaseCurrency.Funds: return Prices.Funds(configured, fundsPenalty, options);
                case PurchaseCurrency.Science: return Prices.Science(configured, options);
                default: return 0;
            }
        }

        /// <param name="balance">Funds or science the player has, matching the mode.</param>
        /// <param name="finalPrice">What the game would actually take for the next level.</param>
        /// <param name="route">How the level is paid; the construction budget lifts the "not enough funds" block.</param>
        /// <param name="project">The open construction project, or null. It blocks every purchase.</param>
        public static PurchaseDecision Decide(GameModeKind mode, int savedLevel, SkywatchSettings settings,
            GameOptions options, double balance, double finalPrice, PurchaseRoute route = PurchaseRoute.Direct,
            ConstructionProject project = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var currency = CurrencyOf(mode);
            var level = DisplayLevel(mode, savedLevel, settings, options);
            if (currency == PurchaseCurrency.None || !DiscoveryDefaults.HidesBodies(mode, options))
                return new PurchaseDecision(PurchaseBlock.DiscoveryOff, level, 0, currency, 0, NoChanges);
            if (project != null)
            {
                var building = project.Level;
                var changes = building >= 2 && building <= settings.LevelCount
                    ? Changes(settings.Level(building - 1), settings.Level(building))
                    : NoChanges;
                return new PurchaseDecision(PurchaseBlock.UnderConstruction, level, building, currency, finalPrice,
                    changes, building);
            }
            if (level >= settings.LevelCount)
                return new PurchaseDecision(PurchaseBlock.HighestLevel, level, 0, currency, 0, NoChanges);

            var block = PurchaseBlock.None;
            var budget = route == PurchaseRoute.ConstructionBudget && currency == PurchaseCurrency.Funds;
            if (!budget && !(balance >= finalPrice))
            {
                block = currency == PurchaseCurrency.Funds
                    ? PurchaseBlock.NotEnoughFunds
                    : PurchaseBlock.NotEnoughScience;
            }
            return new PurchaseDecision(block, level, level + 1, currency, finalPrice,
                Changes(settings.Level(level), settings.Level(level + 1)));
        }

        /// <summary>
        /// What a request to upgrade does: with a project open it prioritises it, then offers to cancel it; with none it
        /// asks to confirm when the level can be bought and says why otherwise.
        /// </summary>
        public static RequestAction Request(PurchaseDecision decision, ConstructionProject project)
        {
            if (project != null) return project.IsPriority ? RequestAction.OfferCancel : RequestAction.Prioritise;
            return decision != null && decision.CanBuy ? RequestAction.Confirm : RequestAction.ShowReason;
        }

        /// <summary>
        /// A finished construction project meets the saved level. The level is raised only if discovery is on and the
        /// requested level is still the next one; the same completion applied twice raises once.
        /// </summary>
        public static CompletionResult Complete(ObservatoryState state, int requestedLevel, GameModeKind mode,
            GameOptions options, SkywatchSettings settings)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (!DiscoveryDefaults.HidesBodies(mode, options)) return CompletionResult.DiscoveryOff;
            var current = EffectiveLevel(state.Level, settings);
            if (requestedLevel <= current) return CompletionResult.AlreadyAtLevel;
            if (requestedLevel != current + 1 || requestedLevel > settings.LevelCount)
                return CompletionResult.NotTheNextLevel;
            state.Level = requestedLevel;
            return CompletionResult.Applied;
        }

        /// <summary>Only what differs between the two levels.</summary>
        public static IList<LevelChange> Changes(LevelSettings from, LevelSettings to)
        {
            var changes = new List<LevelChange>();
            Add(changes, LevelFeature.Reach, from.Reach, to.Reach);
            Add(changes, LevelFeature.Capacity, from.Capacity, to.Capacity);
            Add(changes, LevelFeature.Speed, from.Speed, to.Speed);
            if (!from.Sectors && to.Sectors) changes.Add(new LevelChange(LevelFeature.Sectors, 0, 1));
            return changes;
        }

        private static void Add(List<LevelChange> changes, LevelFeature feature, double from, double to)
        {
            if (from != to) changes.Add(new LevelChange(feature, from, to));
        }

        /// <summary>
        /// Saves the bought level. Does nothing unless the decision allows it and still matches the saved level, so one
        /// decision cannot be applied twice. Activities already running keep the capability they started with.
        /// </summary>
        public static bool Apply(ObservatoryState state, PurchaseDecision decision, SkywatchSettings settings)
        {
            if (state == null || decision == null || !decision.CanBuy) return false;
            if (decision.NextLevel != EffectiveLevel(state.Level, settings) + 1) return false;
            state.Level = decision.NextLevel;
            return true;
        }
    }
}
