using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;

namespace Skywatch.Core.Filtering
{
    public enum ReferenceSource
    {
        Field = 0,
        Text = 1,
    }

    /// <summary>A reference to a body the player has not charted enough for the contract.</summary>
    public sealed class HiddenReference
    {
        public HiddenReference(string bodyName, DiscoveryState visibleState, ReferenceSource source)
        {
            BodyName = bodyName;
            VisibleState = visibleState;
            Source = source;
        }

        public string BodyName { get; }
        public DiscoveryState VisibleState { get; }
        public ReferenceSource Source { get; }
    }

    /// <summary>What to do with one contract, and why.</summary>
    public sealed class FilterDecision
    {
        public FilterDecision(bool remove, HiddenReference hidden, IList<string> unknownBodies)
        {
            Remove = remove;
            Hidden = hidden;
            UnknownBodies = unknownBodies ?? new List<string>();
        }

        public bool Remove { get; }

        /// <summary>
        /// The first hidden body the contract references, or null. Also set for contracts that are kept because they
        /// are no longer offers.
        /// </summary>
        public HiddenReference Hidden { get; }

        /// <summary>Referenced bodies that are not registered: ignored by the rule, worth a warning.</summary>
        public IList<string> UnknownBodies { get; }
    }

    /// <summary>
    /// Which contract offers to remove: those that reference a body whose visible state is below what the contract
    /// needs. Only modes with discovery, only with the save's option on, never a contract that is no longer an offer.
    /// </summary>
    public static class ContractFilterRule
    {
        public static bool IsActive(GameModeKind mode, GameOptions options) =>
            (options ?? GameOptions.Defaults).FilterContracts && DiscoveryDefaults.HidesBodies(mode, options);

        /// <summary>Whether a Study report ends by saying that missions to the body can now be planned.</summary>
        public static bool ShowsStudyLine(GameModeKind mode, GameOptions options) =>
            mode == GameModeKind.Career && IsActive(mode, options);

        /// <param name="bodies">Every body of the game, in body order.</param>
        public static FilterDecision Decide(ContractFacts facts, DiscoveryLedger ledger, BodyHierarchy hierarchy,
            IList<FilterBody> bodies, GameModeKind mode, GameOptions options) =>
            Decide(facts, ledger, bodies, mode, options, hierarchy.Contains,
                name => DiscoveryVisibility.VisibleState(ledger, hierarchy, name));

        /// <summary>
        /// The same on the seen system: a point is judged by its derived state, so an offer naming an empty point is
        /// always removed and one naming a point whose children are Characterized passes.
        /// </summary>
        public static FilterDecision Decide(ContractFacts facts, DiscoveryLedger ledger, SeenSystem system,
            IList<FilterBody> bodies, GameModeKind mode, GameOptions options) =>
            Decide(facts, ledger, bodies, mode, options, system.RealHierarchy.Contains,
                name => PointRules.StateOf(ledger, system, name));

        private static FilterDecision Decide(ContractFacts facts, DiscoveryLedger ledger, IList<FilterBody> bodies,
            GameModeKind mode, GameOptions options, Func<string, bool> contains, Func<string, DiscoveryState> stateOf)
        {
            if (facts == null) throw new ArgumentNullException(nameof(facts));
            if (!IsActive(mode, options)) return new FilterDecision(false, null, null);

            var unknown = new List<string>();
            var hidden = FindHidden(facts, ledger, bodies, unknown, contains, stateOf);
            var remove = hidden != null && facts.Stage != ContractStage.Other;
            return new FilterDecision(remove, hidden, unknown);
        }

        /// <summary>The first hidden reference: fields before text, then the body order.</summary>
        private static HiddenReference FindHidden(ContractFacts facts, DiscoveryLedger ledger,
            IList<FilterBody> bodies, List<string> unknown, Func<string, bool> contains,
            Func<string, DiscoveryState> stateOf)
        {
            var referenced = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in facts.FieldBodies)
            {
                if (string.IsNullOrEmpty(name) || !referenced.Add(name)) continue;
                if (!contains(name) || !ledger.IsRegistered(name)) unknown.Add(name);
            }
            unknown.Sort(StringComparer.Ordinal);

            var hiddenBodies = new List<FilterBody>();
            var hiddenNames = new List<string>();
            var knownNames = new List<string>();
            foreach (var body in bodies)
            {
                if (body == null || !contains(body.Name) || !ledger.IsRegistered(body.Name)) continue;
                var visible = stateOf(body.Name);
                var isHidden = visible < facts.MinimumVisibleState;
                if (isHidden) hiddenBodies.Add(body);
                var names = isHidden ? hiddenNames : knownNames;
                names.Add(body.Name);
                if (body.DisplayName != body.Name) names.Add(body.DisplayName);
            }

            foreach (var body in hiddenBodies)
            {
                if (referenced.Contains(body.Name)) return Reference(body, stateOf, ReferenceSource.Field);
            }

            if (hiddenBodies.Count == 0 || facts.Texts.Count == 0) return null;
            var found = NameScan.Find(facts.Texts, hiddenNames, knownNames);
            foreach (var body in hiddenBodies)
            {
                if (found.Contains(body.Name) || (body.DisplayName != null && found.Contains(body.DisplayName)))
                    return Reference(body, stateOf, ReferenceSource.Text);
            }
            return null;
        }

        private static HiddenReference Reference(FilterBody body, Func<string, DiscoveryState> stateOf,
            ReferenceSource source) =>
            new HiddenReference(body.Name, stateOf(body.Name), source);
    }
}
