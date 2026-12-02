using System;
using System.Collections.Generic;
using Skywatch.Core.Options;

namespace Skywatch.PerSave
{
    /// <summary>
    /// The current game's options, as Core sees them. Built from the game's parameters at every call and kept nowhere:
    /// the options dialog replaces the whole parameters object when it closes, and loading another save replaces it too.
    /// </summary>
    internal static class OptionsReader
    {
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The options of the game being played; the defaults where there is no game or no values.</summary>
        public static GameOptions Current()
        {
            try
            {
                var game = HighLogic.CurrentGame;
                if (game == null || game.Parameters == null) return GameOptions.Defaults;
                return From(game.Parameters.CustomParams<SkywatchParams>());
            }
            catch (Exception e)
            {
                Log.Exception(e, "OptionsReader.Current");
                return GameOptions.Defaults;
            }
        }

        /// <summary>
        /// The game's funds penalty (stock FundsLossMultiplier, 0.5 to 2 in the presets), read from the current game every
        /// time; 1 when there is none.
        /// </summary>
        public static double FundsPenalty()
        {
            var game = HighLogic.CurrentGame;
            var career = game != null && game.Parameters != null ? game.Parameters.Career : null;
            return career != null ? career.FundsLossMultiplier : 1;
        }

        /// <summary>The options of a parameters object (the dialog's working copy included).</summary>
        public static GameOptions From(SkywatchParams node)
        {
            if (node == null) return GameOptions.Defaults;
            // The usual case allocates nothing but the options themselves.
            if (GameOptions.IsValidFactor(node.rewards) && GameOptions.IsValidFactor(node.prices))
                return new GameOptions(node.discovery, node.homeStarPlanets, node.filterContracts, node.rewards,
                    node.prices);

            var warnings = new List<string>();
            var options = GameOptions.Validate(node.discovery, node.homeStarPlanets, node.filterContracts, node.rewards,
                node.prices, warnings);
            foreach (var warning in warnings)
            {
                if (Reported.Add(warning)) Log.Warn("Options: " + warning);
            }
            return options;
        }
    }
}
