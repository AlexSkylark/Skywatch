using System;
using Skywatch.Core.Discovery;
using Skywatch.Core.Settings;

namespace Skywatch.Core.Survey
{
    /// <summary>Science and reputation paid when a body reaches a stage (no funds; docs/roadmap.md).</summary>
    public readonly struct Reward
    {
        public Reward(double science, double reputation)
        {
            Science = science;
            Reputation = reputation;
        }

        public double Science { get; }
        public double Reputation { get; }
    }

    /// <summary>
    /// Discovery rewards: total science <c>scienceBase × S</c> paid 10 / 30 / 60% per stage, reputation
    /// <c>reputationBase × S</c> on Resolved, both times the difficulty gain multipliers. Career gets both, Science mode
    /// the science only, other modes nothing. Bodies revealed by the vessel rule are not paid (callers do not call this).
    /// </summary>
    public static class Rewards
    {
        /// <summary>The science value S; missing, zero, negative or NaN gives the default.</summary>
        public static double ScienceValue(double? raw, SkywatchSettings settings)
        {
            if (!raw.HasValue || double.IsNaN(raw.Value) || double.IsInfinity(raw.Value) || raw.Value <= 0)
                return settings.DefaultScienceValue;
            return raw.Value;
        }

        public static double Share(DiscoveryState stage, SkywatchSettings settings)
        {
            switch (stage)
            {
                case DiscoveryState.Resolved: return settings.ShareResolved;
                case DiscoveryState.Surveyed: return settings.ShareSurveyed;
                case DiscoveryState.Characterized: return settings.ShareCharacterized;
                default: return 0;
            }
        }

        public static Reward ForStage(DiscoveryState stage, double? rawScienceValue, GameModeKind mode,
            double scienceGainMultiplier, double reputationGainMultiplier, SkywatchSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (mode != GameModeKind.Career && mode != GameModeKind.Science) return new Reward(0, 0);

            var s = ScienceValue(rawScienceValue, settings);
            var science = Round1(settings.ScienceBase * s * Share(stage, settings) * Multiplier(scienceGainMultiplier));
            var reputation = mode == GameModeKind.Career && stage == DiscoveryState.Resolved
                ? Round1(settings.ReputationBase * s * Multiplier(reputationGainMultiplier))
                : 0;
            return new Reward(science, reputation);
        }

        private static double Multiplier(double value) =>
            double.IsNaN(value) || double.IsInfinity(value) || value < 0 ? 1 : value;

        private static double Round1(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
    }
}
