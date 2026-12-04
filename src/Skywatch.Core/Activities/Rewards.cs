using System;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;

namespace Skywatch.Core.Activities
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
    /// Discovery rewards: total science <c>scienceBase × S × rewards option</c> paid 10 / 30 / 60% per stage into one result per body
    /// (the observing campaign), reputation
    /// <c>reputationBase × S × rewards option</c> on Resolved, both times the difficulty gain multipliers. Career gets both, Science mode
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
            double scienceGainMultiplier, double reputationGainMultiplier, SkywatchSettings settings,
            GameOptions options)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (!Pays(mode, options)) return new Reward(0, 0);

            var s = ScienceValue(rawScienceValue, settings);
            var factor = Factor(options);
            var science = Round1(settings.ScienceBase * s * factor * Share(stage, settings) *
                                 Multiplier(scienceGainMultiplier));
            var reputation = mode == GameModeKind.Career && stage == DiscoveryState.Resolved
                ? Round1(settings.ReputationBase * s * factor * Multiplier(reputationGainMultiplier))
                : 0;
            return new Reward(science, reputation);
        }

        /// <summary>Discovery pays only in Career and Science, and only where the save has discovery on.</summary>
        private static bool Pays(GameModeKind mode, GameOptions options) =>
            (mode == GameModeKind.Career || mode == GameModeKind.Science) &&
            (options ?? GameOptions.Defaults).DiscoveryOn;

        private static double Factor(GameOptions options) => (options ?? GameOptions.Defaults).RewardsFactor;

        /// <summary>
        /// The whole discovery science of a body, <c>scienceBase × S × rewards option</c>: the cap of its observing
        /// campaign, before the difficulty multiplier and not rounded.
        /// </summary>
        public static double CampaignCap(double? rawScienceValue, SkywatchSettings settings, GameOptions options)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            return settings.ScienceBase * ScienceValue(rawScienceValue, settings) * Factor(options);
        }

        /// <summary>
        /// What reaching a stage adds to the campaign, before the difficulty multiplier and not rounded, so the shares
        /// fill the cap exactly. 0 in modes without discovery rewards.
        /// </summary>
        public static double CampaignShare(DiscoveryState stage, double? rawScienceValue, GameModeKind mode,
            SkywatchSettings settings, GameOptions options)
        {
            if (!Pays(mode, options)) return 0;
            return CampaignCap(rawScienceValue, settings, options) * Share(stage, settings);
        }

        /// <summary>The most a campaign can hold for a body whose own state is <paramref name="reached"/>.</summary>
        public static double CampaignCeiling(DiscoveryState reached, double? rawScienceValue, SkywatchSettings settings,
            GameOptions options)
        {
            var cap = CampaignCap(rawScienceValue, settings, options);
            double shares = 0;
            for (var stage = DiscoveryState.Resolved; stage <= reached; stage++) shares += Share(stage, settings);
            return Math.Min(cap, cap * shares);
        }

        /// <summary>Leftovers smaller than this are rounding noise of the game's single-precision science.</summary>
        private const double Negligible = 0.05;

        /// <summary>A shortfall below this is only the game's single precision: the whole amount is still owed.</summary>
        private const double Precision = 0.001;

        /// <summary>
        /// What a result that is paid only once may still pay: <c>cap − earned</c>, never above <paramref name="amount"/>
        /// and never negative. All three are in the same units (before the difficulty multiplier).
        /// </summary>
        public static double Remaining(double amount, double cap, double earned)
        {
            if (!(amount > 0) || !(cap > 0)) return 0;
            if (double.IsNaN(earned) || earned < 0) earned = 0;
            var left = cap - earned;
            if (left >= amount - Precision) return amount;
            return left < Negligible ? 0 : left;
        }

        /// <summary>The science actually added for a base amount, with the difficulty multiplier applied once.</summary>
        public static double Credited(double amount, double scienceGainMultiplier) =>
            Round1(Math.Max(0, amount) * Multiplier(scienceGainMultiplier));

        private static double Multiplier(double value) =>
            double.IsNaN(value) || double.IsInfinity(value) || value < 0 ? 1 : value;

        private static double Round1(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
    }
}
