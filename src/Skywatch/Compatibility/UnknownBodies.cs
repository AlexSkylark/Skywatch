using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Skywatch.Core.Compatibility;
using Skywatch.Visibility;

namespace Skywatch.Compatibility
{
    /// <summary>
    /// What other mods may not see, published for them. Filled on the main thread whenever
    /// <see cref="VisibilityController"/> fills or clears <see cref="PresentationCache"/> (the only thing that changes the
    /// answer) and swapped in as a whole, so a mod that asks from another thread (Astrogator's transfer calculator) sees a
    /// complete set, never one being built. Bodies are compared by reference; nothing here touches Unity or Skywatch's
    /// data outside <see cref="Publish"/>. No game loaded, or no integration active: both sets are empty (fail-open).
    /// </summary>
    internal static class UnknownBodies
    {
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private static readonly ReferenceComparer Comparer = new ReferenceComparer();
        private static readonly HashSet<object> Empty = new HashSet<object>(Comparer);

        private static volatile HashSet<object> _unknown = Empty;
        private static volatile HashSet<object> _cut = Empty;

        /// <summary>True if Skywatch hides the body's name and orbit (visible state Unknown). Safe from any thread.</summary>
        public static bool IsUnknown(object body)
        {
            var set = _unknown;
            return body != null && set.Count > 0 && set.Contains(body);
        }

        /// <summary>True if a reference frame selector must not draw the body's row (main thread).</summary>
        public static bool IsCutFromFrameSelector(object body)
        {
            var set = _cut;
            return body != null && set.Count > 0 && set.Contains(body);
        }

        public static int UnknownCount => _unknown.Count;
        public static int CutCount => _cut.Count;

        /// <summary>Recomputes both sets from <see cref="PresentationCache"/>. Main thread.</summary>
        public static void Publish()
        {
            try
            {
                if (!CompatRegistry.AnyActive)
                {
                    _unknown = Empty;
                    _cut = Empty;
                    return;
                }

                var presentations = PresentationCache.Snapshot();
                var unknown = new HashSet<object>(Comparer);
                var unknownNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var body in OtherModsView.UnknownBodies(presentations))
                {
                    if (body == null) continue;
                    unknown.Add(body);
                    unknownNames.Add(body.bodyName);
                }

                var cut = new HashSet<object>(Comparer);
                if (unknownNames.Count > 0)
                {
                    var names = OtherModsView.FrameSelectorCut(SkywatchScenario.DescribeBodies(), unknownNames);
                    if (names.Count > 0)
                    {
                        foreach (var body in unknown)
                        {
                            if (names.Contains(((CelestialBody)body).bodyName)) cut.Add(body);
                        }
                    }
                }

                _unknown = unknown;
                _cut = cut;
            }
            catch (Exception e)
            {
                // Fail-open: other mods then see everything.
                _unknown = Empty;
                _cut = Empty;
                Patches.PatchRegistry.ReportError("UnknownBodies.Publish", e);
            }
        }
    }
}
