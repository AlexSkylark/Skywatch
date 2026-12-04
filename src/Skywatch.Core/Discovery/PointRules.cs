using System.Collections.Generic;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// What discovery does with a point (a planet pack's barycenter; docs/specs/v0.1-points.md, "The state of a point").
    /// A point has no state of its own: the one it shows is <see cref="DerivedState"/>, from the bodies that orbit it.
    /// It stays registered in the ledger, but no rule writes its entry and none lowers it. Revealing a point reveals its
    /// primary. Every reader that takes a body name from the game goes through <see cref="StateOf"/>.
    /// </summary>
    public static class PointRules
    {
        /// <summary>Reason logged when a save that found a point (taken for a body before) moves the find to its primary.</summary>
        public const string FoundPointReason = "point found";

        /// <summary>
        /// The state a point shows: the highest visible state among its real children (a child point counts with its
        /// own derived state). An empty point is Unknown, whatever its saved value says.
        /// </summary>
        public static DiscoveryState DerivedState(DiscoveryLedger ledger, SeenSystem system, string point)
        {
            var best = DiscoveryState.Unknown;
            foreach (var child in system.RealChildren(point))
            {
                var state = system.IsPoint(child)
                    ? DerivedState(ledger, system, child)
                    : DiscoveryVisibility.VisibleState(ledger, system.SeenHierarchy, child);
                if (state > best) best = state;
            }
            return best;
        }

        /// <summary>
        /// The state shown for any body of the game: the derived state for a point, the visible state (own state capped
        /// by its seen ancestors) for everything else. Allocation-free for bodies that are not points.
        /// </summary>
        public static DiscoveryState StateOf(DiscoveryLedger ledger, SeenSystem system, string bodyName)
        {
            if (system.IsPoint(bodyName)) return DerivedState(ledger, system, bodyName);
            return DiscoveryVisibility.VisibleState(ledger, system.SeenHierarchy, bodyName);
        }

        /// <summary>
        /// Raises a body and its seen ancestors to at least <paramref name="target"/>. For a point it is the primary that
        /// is raised: the point itself is never written. An empty point reveals nothing.
        /// </summary>
        public static IList<RevealChange> Reveal(DiscoveryLedger ledger, SeenSystem system, string bodyName,
            DiscoveryState target, string reason)
        {
            if (system.IsPoint(bodyName))
            {
                var primary = system.PrimaryOf(bodyName);
                return primary == null
                    ? new List<RevealChange>()
                    : DiscoveryVisibility.Reveal(ledger, system.SeenHierarchy, primary, target, reason);
            }
            return DiscoveryVisibility.Reveal(ledger, system.SeenHierarchy, bodyName, target, reason);
        }

        /// <summary>
        /// The vessel rule on the seen system: every body that hosts a vessel (a point included, through its primary)
        /// becomes visible as Characterized.
        /// </summary>
        public static IList<RevealChange> RevealBodiesWithVessels(DiscoveryLedger ledger, SeenSystem system,
            IEnumerable<string> bodiesWithVessels)
        {
            var changes = new List<RevealChange>();
            if (bodiesWithVessels == null) return changes;

            foreach (var body in bodiesWithVessels)
            {
                if (string.IsNullOrEmpty(body)) continue;
                if (StateOf(ledger, system, body) == DiscoveryState.Characterized) continue;
                changes.AddRange(Reveal(ledger, system, body, DiscoveryState.Characterized,
                    DiscoveryVisibility.VesselPresentReason));
            }
            return changes;
        }

        /// <summary>
        /// The load rule, safe on every load: a point whose saved state is above Unknown raises its primary to that
        /// state (a reveal, no reward). It keeps what a player found in a save where the point was taken for a body: the
        /// find moves to the body the point stood for. Never lowers anything; an empty point raises nothing.
        /// </summary>
        public static IList<RevealChange> ApplyLoadRule(DiscoveryLedger ledger, SeenSystem system)
        {
            var changes = new List<RevealChange>();
            foreach (var point in system.Points)
            {
                if (!ledger.IsRegistered(point)) continue;
                var saved = ledger.Get(point);
                if (saved <= DiscoveryState.Unknown) continue;
                var primary = system.PrimaryOf(point);
                if (primary == null) continue;
                changes.AddRange(DiscoveryVisibility.Reveal(ledger, system.SeenHierarchy, primary, saved, FoundPointReason));
            }
            return changes;
        }
    }
}
