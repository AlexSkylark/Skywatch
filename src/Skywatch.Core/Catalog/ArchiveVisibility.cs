using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;

namespace Skywatch.Core.Catalog
{
    /// <summary>One body row the science archive would show, and the row it is nested under.</summary>
    public sealed class ArchiveRow
    {
        public ArchiveRow(string bodyName, int parent)
        {
            BodyName = bodyName;
            Parent = parent;
        }

        public string BodyName { get; }

        /// <summary>Index of the row this one is nested under; -1 at the top.</summary>
        public int Parent { get; }
    }

    /// <summary>What the archive may show of one body.</summary>
    public struct ArchiveBody
    {
        public ArchiveBody(bool listed, bool realIcon, bool notInHierarchy)
        {
            Listed = listed;
            RealIcon = realIcon;
            NotInHierarchy = notInHierarchy;
        }

        public bool Listed { get; }

        /// <summary>False while the body has not been seen: its picture is replaced by a neutral one.</summary>
        public bool RealIcon { get; }

        /// <summary>Not a body Skywatch knows: left as stock shows it, worth a warning.</summary>
        public bool NotInHierarchy { get; }
    }

    /// <summary>The decisions for one build of the archive, index by index of the inputs.</summary>
    public sealed class ArchiveView
    {
        internal ArchiveView(bool[] rowListed, bool[] rowRealIcon, bool[] subjectShown,
            IList<string> notInHierarchy, IList<int> unmappedSubjects)
        {
            RowListed = rowListed;
            RowRealIcon = rowRealIcon;
            SubjectShown = subjectShown;
            NotInHierarchy = notInHierarchy;
            UnmappedSubjects = unmappedSubjects;
        }

        public IList<bool> RowListed { get; }
        public IList<bool> RowRealIcon { get; }
        public IList<bool> SubjectShown { get; }

        /// <summary>Bodies of rows or subjects that are not in the hierarchy, each once.</summary>
        public IList<string> NotInHierarchy { get; }

        /// <summary>Subjects whose body could not be determined (shown).</summary>
        public IList<int> UnmappedSubjects { get; }
    }

    /// <summary>
    /// What the game's science archive shows (docs/specs/v0.1-archive-visibility.md): only bodies whose name the player
    /// knows, that is visible as Resolved or above, and only the subjects of those bodies. Anything Skywatch cannot judge
    /// stays as stock shows it. Nothing here changes any data.
    /// </summary>
    public static class ArchiveVisibility
    {
        public static ArchiveBody Judge(string bodyName, DiscoveryLedger ledger, BodyHierarchy hierarchy, GameModeKind mode,
            GameOptions options) =>
            Judge(bodyName, mode, options, hierarchy.Contains, name => DiscoveryVisibility.VisibleState(ledger, hierarchy, name));

        /// <summary>
        /// The same on the seen system: a point is judged by its derived state (no row while Unknown, a neutral icon at
        /// Resolved), never as "not in the hierarchy".
        /// </summary>
        public static ArchiveBody Judge(string bodyName, DiscoveryLedger ledger, SeenSystem system, GameModeKind mode,
            GameOptions options) =>
            Judge(bodyName, mode, options, system.RealHierarchy.Contains, name => PointRules.StateOf(ledger, system, name));

        private static ArchiveBody Judge(string bodyName, GameModeKind mode, GameOptions options,
            Func<string, bool> contains, Func<string, DiscoveryState> stateOf)
        {
            if (!DiscoveryDefaults.HidesBodies(mode, options)) return new ArchiveBody(true, true, false);
            if (!contains(bodyName)) return new ArchiveBody(true, true, true);
            var visible = stateOf(bodyName);
            return new ArchiveBody(visible >= DiscoveryState.Resolved, visible >= DiscoveryState.Surveyed, false);
        }

        /// <param name="rows">The body rows of the archive. A row nested under a removed row goes with it.</param>
        /// <param name="subjectBodies">The body of each subject; null where it could not be determined.</param>
        public static ArchiveView Evaluate(IList<ArchiveRow> rows, IList<string> subjectBodies, DiscoveryLedger ledger,
            BodyHierarchy hierarchy, GameModeKind mode, GameOptions options) =>
            Evaluate(rows, subjectBodies, mode, options, name => Judge(name, ledger, hierarchy, mode, options));

        /// <summary>The same on the seen system (points judged by their derived state).</summary>
        public static ArchiveView Evaluate(IList<ArchiveRow> rows, IList<string> subjectBodies, DiscoveryLedger ledger,
            SeenSystem system, GameModeKind mode, GameOptions options) =>
            Evaluate(rows, subjectBodies, mode, options, name => Judge(name, ledger, system, mode, options));

        private static ArchiveView Evaluate(IList<ArchiveRow> rows, IList<string> subjectBodies, GameModeKind mode,
            GameOptions options, Func<string, ArchiveBody> judge)
        {
            rows = rows ?? new List<ArchiveRow>();
            subjectBodies = subjectBodies ?? new List<string>();
            var flagged = new List<string>();
            var unmapped = new List<int>();

            var own = new bool[rows.Count];
            var realIcon = new bool[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                var body = judge(rows[i].BodyName);
                own[i] = body.Listed;
                realIcon[i] = body.RealIcon;
                if (body.NotInHierarchy) Flag(flagged, rows[i].BodyName);
            }

            var listed = new bool[rows.Count];
            for (var i = 0; i < rows.Count; i++)
            {
                var current = i;
                var steps = 0;
                // The step limit ends a malformed chain of parents.
                while (current >= 0 && current < rows.Count && own[current] && steps++ <= rows.Count)
                    current = rows[current].Parent;
                listed[i] = current < 0 || current >= rows.Count || steps > rows.Count;
            }

            var shown = new bool[subjectBodies.Count];
            var active = DiscoveryDefaults.HidesBodies(mode, options);
            for (var i = 0; i < subjectBodies.Count; i++)
            {
                var name = subjectBodies[i];
                if (name == null)
                {
                    shown[i] = true;
                    if (active) unmapped.Add(i);
                    continue;
                }
                var body = judge(name);
                shown[i] = body.Listed;
                if (body.NotInHierarchy) Flag(flagged, name);
            }

            return new ArchiveView(listed, realIcon, shown, flagged, unmapped);
        }

        /// <summary>
        /// The body a subject is about. The game's own answer wins; where it has none (vessel recovery subjects), the
        /// bodies the game says the subject is from are compared, and the longest name in the id wins, because that test
        /// also matches a body whose name begins another's. Null if there is no candidate.
        /// </summary>
        /// <param name="stockBody">The body the game reads from the subject id, or null.</param>
        /// <param name="matches">For each body the game says the subject is from: its name in ids, and its body name.</param>
        public static string SubjectBody(string stockBody, IEnumerable<KeyValuePair<string, string>> matches)
        {
            if (!string.IsNullOrEmpty(stockBody)) return stockBody;
            if (matches == null) return null;

            string bestId = null;
            string best = null;
            foreach (var match in matches)
            {
                var id = match.Key ?? "";
                if (bestId == null || id.Length > bestId.Length ||
                    (id.Length == bestId.Length && string.CompareOrdinal(id, bestId) < 0))
                {
                    bestId = id;
                    best = match.Value;
                }
            }
            return best;
        }

        private static void Flag(List<string> flagged, string name)
        {
            if (!flagged.Contains(name)) flagged.Add(name);
        }
    }
}
