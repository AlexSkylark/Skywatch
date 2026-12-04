using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Catalog
{
    /// <summary>What a body is, by structure only (no stock names).</summary>
    public enum BodyRole
    {
        /// <summary>A root of the hierarchy, or a body the game marks as a star.</summary>
        Star = 0,

        /// <summary>A body whose parent is a star.</summary>
        Planet = 1,

        /// <summary>Anything else. A point (a barycenter) is not in the seen hierarchy, so what orbits one has the right role.</summary>
        Moon = 2,
    }

    /// <summary>
    /// One row of the Observatory catalog. Deliberately has nothing that could be computed from hidden bodies
    /// (no child count, no index among all siblings): the window must never hint at an Unknown body.
    /// </summary>
    public sealed class CatalogEntry
    {
        public CatalogEntry(string bodyName, string parentName, int depth, DiscoveryState visibleState,
            bool isHomeWorld, BodyRole role)
        {
            BodyName = bodyName;
            ParentName = parentName;
            Depth = depth;
            VisibleState = visibleState;
            IsHomeWorld = isHomeWorld;
            Role = role;
        }

        public string BodyName { get; }

        /// <summary>The parent's name if the parent is listed too; null for top-level entries.</summary>
        public string ParentName { get; }

        /// <summary>0 for top-level entries, parent's depth + 1 otherwise.</summary>
        public int Depth { get; }

        /// <summary>Always Resolved or above: the state the map presents, never the raw ledger state.</summary>
        public DiscoveryState VisibleState { get; }

        public bool IsHomeWorld { get; }

        public BodyRole Role { get; }

        public override string ToString() => $"{BodyName} depth={Depth} visible={VisibleState} role={Role}";
    }

    /// <summary>
    /// The Observatory window's catalog (v0.01): every body whose visible state is Resolved or above, as a tree under
    /// its parent, depth-first. Siblings are ordered by semi-major axis (inner orbit first); unknown semi-major axes
    /// (0) come after known ones; ties keep the input order. Top-level entries keep the input order. See
    /// docs/specs/v0.01-observatory-ui.md, "What the window shows" and "What must never appear".
    /// </summary>
    public static class ObservatoryCatalog
    {
        public static IList<CatalogEntry> Build(DiscoveryLedger ledger, BodyHierarchy hierarchy,
            IEnumerable<BodyDescriptor> descriptors)
        {
            var result = new List<CatalogEntry>();
            if (ledger == null || hierarchy == null || descriptors == null) return result;

            // Input order, first occurrence of each name (the hierarchy also keeps the first duplicate).
            var bodies = new List<BodyDescriptor>();
            var byName = new Dictionary<string, BodyDescriptor>(StringComparer.Ordinal);
            var inputIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var body in descriptors)
            {
                if (body == null || byName.ContainsKey(body.Name)) continue;
                byName[body.Name] = body;
                inputIndex[body.Name] = bodies.Count;
                bodies.Add(body);
            }

            // Listed bodies: visible state (own state capped by every ancestor) Resolved or above.
            var visible = new Dictionary<string, DiscoveryState>(StringComparer.Ordinal);
            foreach (var body in bodies)
            {
                var state = DiscoveryVisibility.VisibleState(ledger, hierarchy, body.Name);
                if (state >= DiscoveryState.Resolved) visible[body.Name] = state;
            }

            // Tree over listed bodies only, so a hidden sibling leaves no gap in the order.
            var topLevel = new List<BodyDescriptor>();
            var children = new Dictionary<string, List<BodyDescriptor>>(StringComparer.Ordinal);
            foreach (var body in bodies)
            {
                if (!visible.ContainsKey(body.Name)) continue;
                var parent = hierarchy.GetParent(body.Name);
                if (parent == null || !visible.ContainsKey(parent))
                {
                    topLevel.Add(body);
                    continue;
                }
                if (!children.TryGetValue(parent, out var list))
                {
                    list = new List<BodyDescriptor>();
                    children[parent] = list;
                }
                list.Add(body);
            }

            var roleCache = new Dictionary<string, BodyRole>(StringComparer.Ordinal);
            foreach (var body in topLevel)
                Emit(body, null, 0, visible, children, inputIndex, byName, hierarchy, roleCache, result);
            return result;
        }

        /// <summary>
        /// Role by structure: Star if the body is a root of the hierarchy or flagged as a star; Planet if its parent
        /// is a Star; Moon otherwise.
        /// </summary>
        public static BodyRole RoleOf(string bodyName, BodyHierarchy hierarchy, IDictionary<string, BodyDescriptor> byName)
        {
            return RoleOf(bodyName, hierarchy, byName, new Dictionary<string, BodyRole>(StringComparer.Ordinal));
        }

        private static BodyRole RoleOf(string bodyName, BodyHierarchy hierarchy, IDictionary<string, BodyDescriptor> byName,
            Dictionary<string, BodyRole> cache)
        {
            if (cache.TryGetValue(bodyName, out var cached)) return cached;

            BodyRole role;
            var parent = hierarchy.GetParent(bodyName);
            if (parent == null || (byName.TryGetValue(bodyName, out var body) && body.IsStar))
                role = BodyRole.Star;
            else
                role = RoleOf(parent, hierarchy, byName, cache) == BodyRole.Star ? BodyRole.Planet : BodyRole.Moon;

            cache[bodyName] = role;
            return role;
        }

        private static void Emit(BodyDescriptor body, string parentName, int depth,
            Dictionary<string, DiscoveryState> visible, Dictionary<string, List<BodyDescriptor>> children,
            Dictionary<string, int> inputIndex, Dictionary<string, BodyDescriptor> byName, BodyHierarchy hierarchy,
            Dictionary<string, BodyRole> roleCache, List<CatalogEntry> result)
        {
            result.Add(new CatalogEntry(body.Name, parentName, depth, visible[body.Name], body.IsHomeWorld,
                RoleOf(body.Name, hierarchy, byName, roleCache)));

            if (!children.TryGetValue(body.Name, out var kids)) return;
            var ordered = new List<BodyDescriptor>(kids);
            ordered.Sort((a, b) => CompareSiblings(a, b, inputIndex));
            foreach (var child in ordered)
                Emit(child, body.Name, depth + 1, visible, children, inputIndex, byName, hierarchy, roleCache, result);
        }

        /// <summary>Known semi-major axis first, inner first; unknown (not positive) after; ties by input order.</summary>
        private static int CompareSiblings(BodyDescriptor a, BodyDescriptor b, Dictionary<string, int> inputIndex)
        {
            var aKnown = a.SemiMajorAxis > 0;
            var bKnown = b.SemiMajorAxis > 0;
            if (aKnown != bKnown) return aKnown ? -1 : 1;
            if (aKnown)
            {
                var bySma = a.SemiMajorAxis.CompareTo(b.SemiMajorAxis);
                if (bySma != 0) return bySma;
            }
            return inputIndex[a.Name].CompareTo(inputIndex[b.Name]);
        }
    }
}
