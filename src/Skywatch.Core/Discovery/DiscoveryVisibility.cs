using System.Collections.Generic;

namespace Skywatch.Core.Discovery
{
    /// <summary>One state change made by a reveal, with the reason, for logging.</summary>
    public sealed class RevealChange
    {
        public RevealChange(string bodyName, DiscoveryState oldState, DiscoveryState newState, bool wasRegistered, string reason)
        {
            BodyName = bodyName;
            OldState = oldState;
            NewState = newState;
            WasRegistered = wasRegistered;
            Reason = reason;
        }

        public string BodyName { get; }
        public DiscoveryState OldState { get; }
        public DiscoveryState NewState { get; }

        /// <summary>False if the body was not in the ledger before the reveal (e.g. planet pack added mid-save).</summary>
        public bool WasRegistered { get; }

        public string Reason { get; }

        public override string ToString() =>
            $"{BodyName}: {OldState} -> {NewState}{(WasRegistered ? "" : " (newly registered)")} ({Reason})";
    }

    /// <summary>
    /// Visibility rules (docs/roadmap.md, "Visibility rules"):
    /// - What the player sees is min(own state, parent's visible state), recursively.
    /// - Revealing a body raises its ancestors to at least the same state.
    /// - Bodies with vessels must be visible as Characterized.
    /// The saved state of each body is never lowered by these rules.
    /// </summary>
    public static class DiscoveryVisibility
    {
        public const string VesselPresentReason = "vessel present";

        /// <summary>
        /// State shown to the player: the body's own state capped by every ancestor.
        /// Allocation-free, safe to call every frame. Unregistered bodies count as Unknown.
        /// </summary>
        public static DiscoveryState VisibleState(DiscoveryLedger ledger, BodyHierarchy hierarchy, string bodyName)
        {
            var visible = ledger.Get(bodyName);
            var current = hierarchy.GetParent(bodyName);
            // The hierarchy has no cycles, so this always ends at a root.
            while (current != null && visible > DiscoveryState.Unknown)
            {
                var parentState = ledger.Get(current);
                if (parentState < visible) visible = parentState;
                current = hierarchy.GetParent(current);
            }
            return visible;
        }

        /// <summary>
        /// Raises the body and all its ancestors to at least <paramref name="target"/>.
        /// Ancestors change first (root down to the body), so listeners of StateChanged never see
        /// a moon revealed before its planet. Bodies not yet in the ledger are registered at the target.
        /// Never lowers a state.
        /// </summary>
        /// <returns>Every change made, in the order it was made.</returns>
        public static IList<RevealChange> Reveal(DiscoveryLedger ledger, BodyHierarchy hierarchy,
            string bodyName, DiscoveryState target, string reason)
        {
            var changes = new List<RevealChange>();
            if (string.IsNullOrEmpty(bodyName)) return changes;

            var chain = hierarchy.GetAncestors(bodyName);
            for (var i = chain.Count - 1; i >= 0; i--)
                RaiseOne(ledger, chain[i], target, reason, changes);
            RaiseOne(ledger, bodyName, target, reason, changes);

            return changes;
        }

        /// <summary>
        /// Makes every body that hosts a vessel visible as Characterized (propagating to its
        /// ancestors), so an old save or another mod can never leave a vessel at a hidden body.
        /// </summary>
        public static IList<RevealChange> RevealBodiesWithVessels(DiscoveryLedger ledger, BodyHierarchy hierarchy,
            IEnumerable<string> bodiesWithVessels)
        {
            var changes = new List<RevealChange>();
            if (bodiesWithVessels == null) return changes;

            foreach (var body in bodiesWithVessels)
            {
                if (string.IsNullOrEmpty(body)) continue;
                if (VisibleState(ledger, hierarchy, body) == DiscoveryState.Characterized) continue;
                changes.AddRange(Reveal(ledger, hierarchy, body, DiscoveryState.Characterized, VesselPresentReason));
            }

            return changes;
        }

        private static void RaiseOne(DiscoveryLedger ledger, string bodyName, DiscoveryState target,
            string reason, List<RevealChange> changes)
        {
            if (!ledger.IsRegistered(bodyName))
            {
                ledger.ForceSet(bodyName, target);
                changes.Add(new RevealChange(bodyName, DiscoveryState.Unknown, target, false, reason));
                return;
            }

            var old = ledger.Get(bodyName);
            if (ledger.TryAdvance(bodyName, target))
                changes.Add(new RevealChange(bodyName, old, target, true, reason));
        }
    }
}
