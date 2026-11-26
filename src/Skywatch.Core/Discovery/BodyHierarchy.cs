using System;
using System.Collections.Generic;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Parent links between bodies, built from <see cref="BodyDescriptor"/>s.
    /// Defensive by design (planet packs, odd configs): a parent that is not in the system is
    /// treated as "no parent", duplicate names keep the first entry, and parent cycles are cut.
    /// Problems are reported as warnings, never exceptions.
    /// </summary>
    public sealed class BodyHierarchy
    {
        private readonly Dictionary<string, string> _parents =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private readonly List<string> _warnings = new List<string>();

        public BodyHierarchy(IEnumerable<BodyDescriptor> bodies)
        {
            if (bodies == null) return;

            foreach (var body in bodies)
            {
                if (body == null) continue;
                if (_parents.ContainsKey(body.Name))
                {
                    _warnings.Add($"Duplicate body '{body.Name}'; keeping the first entry.");
                    continue;
                }
                _parents[body.Name] = body.IsRoot ? null : body.ParentName;
            }

            var names = new List<string>(_parents.Keys);
            foreach (var name in names)
            {
                var parent = _parents[name];
                if (parent == null) continue;
                if (!_parents.ContainsKey(parent))
                {
                    _warnings.Add($"Body '{name}' orbits '{parent}', which is not in the system; treating it as a root.");
                    _parents[name] = null;
                }
            }

            foreach (var name in names)
                BreakCycleFrom(name);
        }

        /// <summary>Problems found while building the hierarchy (to be logged by the caller).</summary>
        public IList<string> Warnings => _warnings;

        public int Count => _parents.Count;

        public bool Contains(string bodyName) => bodyName != null && _parents.ContainsKey(bodyName);

        /// <summary>Parent of a body; null for roots and for bodies not in the hierarchy.</summary>
        public string GetParent(string bodyName)
        {
            if (bodyName == null) return null;
            return _parents.TryGetValue(bodyName, out var parent) ? parent : null;
        }

        /// <summary>Ancestors of a body, nearest first (parent, grandparent, ..., root).</summary>
        public IList<string> GetAncestors(string bodyName)
        {
            var result = new List<string>();
            var current = GetParent(bodyName);
            while (current != null)
            {
                result.Add(current);
                current = GetParent(current);
            }
            return result;
        }

        private void BreakCycleFrom(string start)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { start };
            var current = start;
            while (true)
            {
                var parent = _parents[current];
                if (parent == null) return;
                if (!seen.Add(parent))
                {
                    _warnings.Add($"Parent cycle detected at '{current}' -> '{parent}'; treating '{current}' as a root.");
                    _parents[current] = null;
                    return;
                }
                current = parent;
            }
        }
    }
}
