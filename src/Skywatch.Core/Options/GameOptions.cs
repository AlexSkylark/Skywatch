using System;
using System.Collections.Generic;
using System.Globalization;

namespace Skywatch.Core.Options
{
    /// <summary>
    /// The structural rules a player chooses per save (docs/specs/v0.1-per-save-options.md). The defaults are the
    /// behaviour Skywatch had before the options existed. Immutable: the KSP layer builds a new one from the game's
    /// parameters at every use and never keeps it.
    /// </summary>
    public sealed class GameOptions
    {
        public const double MinFactor = 0.25;
        public const double MaxFactor = 3.0;
        public const double FactorStep = 0.25;

        /// <summary>Slack for factors that went through the stock slider's single precision.</summary>
        private const double StepTolerance = 1e-3;

        public static readonly GameOptions Defaults = new GameOptions(true, false, true, 1, 1);

        public GameOptions(bool discoveryOn, bool homeStarPlanetsKnown, bool filterContracts, double rewardsFactor,
            double pricesFactor)
        {
            DiscoveryOn = discoveryOn;
            HomeStarPlanetsKnown = homeStarPlanetsKnown;
            FilterContracts = filterContracts;
            RewardsFactor = rewardsFactor;
            PricesFactor = pricesFactor;
        }

        /// <summary>Off: the save behaves as Sandbox does, every body Characterized and no Observatory activity.</summary>
        public bool DiscoveryOn { get; }

        /// <summary>On: the planets of the home star start Resolved.</summary>
        public bool HomeStarPlanetsKnown { get; }

        /// <summary>On: contract offers about bodies not yet studied are removed.</summary>
        public bool FilterContracts { get; }

        /// <summary>Scales Skywatch's discovery science and reputation (0.25 to 3).</summary>
        public double RewardsFactor { get; }

        /// <summary>Scales the Observatory's activity costs and level prices (0.25 to 3).</summary>
        public double PricesFactor { get; }

        /// <summary>True for a factor the options accept: finite, in range and on a step of 25%.</summary>
        public static bool IsValidFactor(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return false;
            if (value < MinFactor - StepTolerance || value > MaxFactor + StepTolerance) return false;
            var steps = value / FactorStep;
            return Math.Abs(steps - Math.Round(steps)) * FactorStep <= StepTolerance;
        }

        /// <summary>
        /// Builds the options from raw values. A factor that is not a number, is out of range or is off its step falls
        /// back to the default (not the nearest bound), with a warning; never an exception.
        /// </summary>
        public static GameOptions Validate(bool discoveryOn, bool homeStarPlanetsKnown, bool filterContracts,
            double rewardsFactor, double pricesFactor, IList<string> warnings)
        {
            if (warnings == null) throw new ArgumentNullException(nameof(warnings));
            return new GameOptions(discoveryOn, homeStarPlanetsKnown, filterContracts,
                Factor("Discovery rewards", rewardsFactor, warnings),
                Factor("Observatory prices", pricesFactor, warnings));
        }

        private static double Factor(string name, double value, IList<string> warnings)
        {
            if (IsValidFactor(value)) return Math.Round(value / FactorStep) * FactorStep;
            warnings.Add(string.Format(CultureInfo.InvariantCulture,
                "Option '{0}' has invalid value {1}; using {2}.", name, value, Defaults.RewardsFactor));
            return Defaults.RewardsFactor;
        }

        /// <summary>One line for the log.</summary>
        public override string ToString() => string.Format(CultureInfo.InvariantCulture,
            "discovery={0}, homeStarPlanets={1}, filterContracts={2}, rewards={3:0.##}, prices={4:0.##}",
            DiscoveryOn ? "on" : "off", HomeStarPlanetsKnown ? "on" : "off", FilterContracts ? "on" : "off",
            RewardsFactor, PricesFactor);
    }
}
