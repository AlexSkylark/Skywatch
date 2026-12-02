using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Options
{
    /// <summary>A state raised by the save's options when it loaded.</summary>
    public sealed class OptionRaise
    {
        public const string DiscoveryOffReason = "discovery off";
        public const string HomeStarPlanetReason = "home star planet";

        public OptionRaise(string bodyName, DiscoveryState oldState, DiscoveryState newState, string reason)
        {
            BodyName = bodyName;
            OldState = oldState;
            NewState = newState;
            Reason = reason;
        }

        public string BodyName { get; }
        public DiscoveryState OldState { get; }
        public DiscoveryState NewState { get; }
        public string Reason { get; }

        public override string ToString() => $"{BodyName}: {OldState} -> {NewState} ({Reason})";
    }

    /// <summary>
    /// What the options of a save add to a ledger that is already loaded (an edited save, a body a pack added later):
    /// discovery off raises every body to Characterized, home star planets known raises the Unknown ones to Resolved.
    /// Only ever raises, like the vessel reveal: a write to the ledger, so turning an option back on hides nothing.
    /// Sandbox and other modes ignore the options.
    /// </summary>
    public static class OptionsOnLoad
    {
        public static IList<OptionRaise> Apply(DiscoveryLedger ledger, IEnumerable<BodyDescriptor> bodies,
            string homeWorldName, GameModeKind mode, GameOptions options)
        {
            var raises = new List<OptionRaise>();
            if (ledger == null || bodies == null) return raises;
            if (mode != GameModeKind.Career && mode != GameModeKind.Science) return raises;
            options = options ?? GameOptions.Defaults;

            var list = new List<BodyDescriptor>(bodies);
            if (!options.DiscoveryOn)
            {
                foreach (var body in list)
                    Raise(ledger, raises, body, DiscoveryState.Characterized, OptionRaise.DiscoveryOffReason);
                return raises;
            }

            if (!options.HomeStarPlanetsKnown) return raises;
            var byName = new Dictionary<string, BodyDescriptor>(System.StringComparer.Ordinal);
            foreach (var body in list)
            {
                if (body != null && !byName.ContainsKey(body.Name)) byName.Add(body.Name, body);
            }
            foreach (var name in DiscoveryDefaults.HomeStarPlanets(list, homeWorldName))
                Raise(ledger, raises, byName[name], DiscoveryState.Resolved, OptionRaise.HomeStarPlanetReason);
            return raises;
        }

        private static void Raise(DiscoveryLedger ledger, List<OptionRaise> raises, BodyDescriptor body,
            DiscoveryState target, string reason)
        {
            if (body == null || !ledger.IsRegistered(body.Name)) return;
            var old = ledger.Get(body.Name);
            if (ledger.TryAdvance(body.Name, target)) raises.Add(new OptionRaise(body.Name, old, target, reason));
        }
    }
}
