using System.Collections.Generic;
using Skywatch.Core.Options;

namespace Skywatch.Core.Discovery
{
    /// <summary>A body whose state was set by <see cref="DiscoverySetup.ApplyDefaults"/>.</summary>
    public sealed class DefaultChange
    {
        public DefaultChange(string bodyName, DiscoveryState oldState, DiscoveryState newState, bool wasRegistered)
        {
            BodyName = bodyName;
            OldState = oldState;
            NewState = newState;
            WasRegistered = wasRegistered;
        }

        public string BodyName { get; }
        public DiscoveryState OldState { get; }
        public DiscoveryState NewState { get; }

        /// <summary>False if the body had no entry and was registered at <see cref="NewState"/>.</summary>
        public bool WasRegistered { get; }

        public override string ToString() =>
            WasRegistered ? $"Reset {BodyName}: {OldState} -> {NewState}" : $"Registered {BodyName} as {NewState}";
    }

    /// <summary>Everything <see cref="DiscoverySetup.Initialize"/> changed, in order, for the log.</summary>
    public sealed class SetupResult
    {
        public SetupResult(IList<DefaultChange> defaults, IList<RevealChange> reveals,
            IList<OptionRaise> optionRaises = null)
        {
            Defaults = defaults;
            Reveals = reveals;
            OptionRaises = optionRaises ?? new List<OptionRaise>();
        }

        /// <summary>States raised by the save's options (an edited save); empty for a normal one.</summary>
        public IList<OptionRaise> OptionRaises { get; }

        public IList<DefaultChange> Defaults { get; }

        /// <summary>Home-world reveal first, then vessel reveals.</summary>
        public IList<RevealChange> Reveals { get; }
    }

    /// <summary>
    /// The rules that run when a save is loaded (and on DevWindow "Reset to defaults"), in this order:
    /// 1. mode- and option-aware default state for every body (<see cref="DiscoveryDefaults"/>), then the raises the
    ///    save's options ask for on a ledger that already has progress (<see cref="OptionsOnLoad"/>);
    /// 2. the home world is revealed as Characterized with its ancestors, so a home world that is a moon
    ///    is never capped by an undiscovered parent;
    /// 3. every body hosting a vessel is revealed (<see cref="DiscoveryVisibility.RevealBodiesWithVessels"/>).
    /// </summary>
    public static class DiscoverySetup
    {
        public const string HomeWorldReason = "home world";

        /// <summary>
        /// Gives each body its default state. Without <paramref name="overwrite"/> only unregistered bodies
        /// are touched, so saved progress is kept; with it, every body is put back to its new-game state.
        /// </summary>
        public static IList<DefaultChange> ApplyDefaults(DiscoveryLedger ledger, IEnumerable<BodyDescriptor> bodies,
            string homeWorldName, GameModeKind mode, GameOptions options, bool overwrite)
        {
            var changes = new List<DefaultChange>();
            if (bodies == null) return changes;

            // Computed over the whole system: the home world's most prominent moon depends on its siblings.
            foreach (var pair in DiscoveryDefaults.InitialStates(bodies, homeWorldName, mode, options))
            {
                var body = pair.Key;
                var initial = pair.Value;

                if (ledger.Register(body.Name, initial))
                {
                    changes.Add(new DefaultChange(body.Name, DiscoveryState.Unknown, initial, false));
                    continue;
                }

                var current = ledger.Get(body.Name);
                if (overwrite && current != initial)
                {
                    ledger.ForceSet(body.Name, initial);
                    changes.Add(new DefaultChange(body.Name, current, initial, true));
                }
            }
            return changes;
        }

        /// <summary>Reveals the home world as Characterized (ancestors included). A no-op in stock.</summary>
        public static IList<RevealChange> RevealHomeWorld(DiscoveryLedger ledger, BodyHierarchy hierarchy,
            string homeWorldName)
        {
            if (string.IsNullOrEmpty(homeWorldName)) return new List<RevealChange>();
            return DiscoveryVisibility.Reveal(ledger, hierarchy, homeWorldName, DiscoveryState.Characterized,
                HomeWorldReason);
        }

        /// <summary>Runs the load rules in order (see the class summary).</summary>
        /// <param name="bodiesWithVessels">Bodies hosting a vessel; null or empty if none are known yet.</param>
        public static SetupResult Initialize(DiscoveryLedger ledger, BodyHierarchy hierarchy,
            IEnumerable<BodyDescriptor> bodies, string homeWorldName, GameModeKind mode, GameOptions options,
            bool overwrite, IEnumerable<string> bodiesWithVessels)
        {
            var list = bodies == null ? new List<BodyDescriptor>() : new List<BodyDescriptor>(bodies);
            var defaults = ApplyDefaults(ledger, list, homeWorldName, mode, options, overwrite);
            var raises = OptionsOnLoad.Apply(ledger, list, homeWorldName, mode, options);
            var reveals = new List<RevealChange>(RevealHomeWorld(ledger, hierarchy, homeWorldName));
            reveals.AddRange(DiscoveryVisibility.RevealBodiesWithVessels(ledger, hierarchy, bodiesWithVessels));
            return new SetupResult(defaults, reveals, raises);
        }
    }
}
