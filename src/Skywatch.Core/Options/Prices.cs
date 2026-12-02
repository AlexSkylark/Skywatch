using System;

namespace Skywatch.Core.Options
{
    /// <summary>
    /// The one place that turns a configured Observatory price into the number shown, checked and charged:
    /// Career <c>base × funds penalty × prices</c>, Science mode <c>base × prices</c> (stock has no science multiplier),
    /// rounded to whole units. Strategies are applied afterwards by the game, to the level purchase only.
    /// </summary>
    public static class Prices
    {
        /// <param name="fundsPenalty">The game's FundsLossMultiplier; an unusable value counts as 1.</param>
        public static double Funds(double configured, double fundsPenalty, GameOptions options) =>
            Round(configured * Penalty(fundsPenalty) * Factor(options));

        public static double Science(double configured, GameOptions options) =>
            Round(configured * Factor(options));

        public static double Round(double value) =>
            double.IsNaN(value) || double.IsInfinity(value) || value <= 0
                ? 0
                : Math.Round(value, 0, MidpointRounding.AwayFromZero);

        private static double Penalty(double value) =>
            double.IsNaN(value) || double.IsInfinity(value) || value < 0 ? 1 : value;

        private static double Factor(GameOptions options) => (options ?? GameOptions.Defaults).PricesFactor;
    }
}
