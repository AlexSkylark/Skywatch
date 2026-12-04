using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Compatibility
{
    /// <summary>
    /// What other mods may show of the system. They may show everything Skywatch itself shows: a body is hidden from
    /// them only while Skywatch hides both its name and its orbit (today: visible state Unknown). Decided from
    /// <see cref="BodyPresentation"/>, never from states, so a change in what a state shows is followed here.
    /// </summary>
    public static class OtherModsView
    {
        /// <summary>True if the body's name and orbit are both hidden by Skywatch.</summary>
        public static bool IsUnknown(BodyPresentation presentation) => !presentation.ShowName && !presentation.ShowOrbit;

        /// <summary>The keys of the unknown bodies, in input order.</summary>
        public static List<T> UnknownBodies<T>(IEnumerable<KeyValuePair<T, BodyPresentation>> presentations)
        {
            var unknown = new List<T>();
            if (presentations == null) return unknown;
            foreach (var pair in presentations)
            {
                if (IsUnknown(pair.Value)) unknown.Add(pair.Key);
            }
            return unknown;
        }

        /// <summary>
        /// The bodies a reference frame selector does not draw (with their subtrees): the unknown ones, except a body
        /// that has a descendant which is not unknown, which stays so the descendant can be reached. Never a root.
        /// Decided from the whole system at once; a body not in <paramref name="unknown"/> is known.
        /// </summary>
        public static HashSet<string> FrameSelectorCut(IEnumerable<BodyDescriptor> bodies, ISet<string> unknown)
        {
            var cut = new HashSet<string>();
            if (bodies == null || unknown == null || unknown.Count == 0) return cut;

            var list = new List<BodyDescriptor>(bodies);
            var hierarchy = new BodyHierarchy(list);
            var reachable = new HashSet<string>();
            foreach (var body in list)
            {
                if (body == null || unknown.Contains(body.Name)) continue;
                // A known body keeps every ancestor on the way to the root.
                foreach (var ancestor in hierarchy.GetAncestors(body.Name)) reachable.Add(ancestor);
            }

            foreach (var body in list)
            {
                if (body == null || body.IsRoot || !unknown.Contains(body.Name)) continue;
                if (!reachable.Contains(body.Name)) cut.Add(body.Name);
            }
            return cut;
        }
    }
}
