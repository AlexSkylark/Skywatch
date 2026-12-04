using System;
using System.Collections.Generic;

namespace Skywatch.Compatibility.Mods.Principia
{
    /// <summary>
    /// Patches the three private methods of <c>ReferenceFrameSelector&lt;T&gt;</c> that walk the body tree (prefixes on
    /// <c>RenderSubtree</c>, <c>MeasureSubtree</c> and <c>RenderSubtreeToggleGrid</c>), on the plotting and the
    /// manoeuvring selector alike. A body Skywatch hides from other mods is not drawn, with its subtree, unless it
    /// has a descendant that is not hidden (Core decides, see <see cref="UnknownBodies.IsCutFromFrameSelector"/>).
    /// Every other part of Principia, and every body list, stays whole.
    ///
    /// These prefixes return false to skip a row: the only way to leave a row out of Principia's own drawing code,
    /// and only for bodies the player has not discovered. The three methods must always agree on which bodies they
    /// skip (Principia keeps the tree on the left and the grid of toggles on the right aligned), which is why they
    /// read the same published set. The type arguments are classes, so both selectors share one compiled body.
    /// </summary>
    internal static class PrincipiaFrameSelector
    {
        /// <summary>The methods patched, with their parameter types.</summary>
        public static readonly Dictionary<string, Type[]> RowMethods = new Dictionary<string, Type[]>
        {
            { nameof(RenderSubtree), new[] { typeof(CelestialBody), typeof(int) } },
            { nameof(MeasureSubtree), new[] { typeof(CelestialBody), typeof(int) } },
            { nameof(RenderSubtreeToggleGrid), new[] { typeof(CelestialBody) } },
        };

        /// <summary>The closed selector types that were patched.</summary>
        public static IList<Type> ClosedTypes { get; private set; } = new List<Type>();

        public static void Bind(IList<Type> closedTypes) => ClosedTypes = closedTypes;

#if DEBUG
        /// <summary>Rows skipped per closed selector type since the session started (Debug: shows the patch runs).</summary>
        public static readonly Dictionary<string, int> Skipped = new Dictionary<string, int>();
#endif

        private static bool Skip(object selector, CelestialBody celestial)
        {
            if (!UnknownBodies.IsCutFromFrameSelector(celestial)) return false;
#if DEBUG
            var arguments = selector != null ? selector.GetType().GetGenericArguments() : null;
            var key = arguments != null && arguments.Length == 1 ? arguments[0].Name : "?";
            Skipped[key] = (Skipped.TryGetValue(key, out var n) ? n : 0) + 1;
#endif
            return true;
        }

        private static bool RenderSubtree(object __instance, CelestialBody celestial)
        {
            try
            {
                return !Skip(__instance, celestial);
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(PrincipiaFrameSelector) + "." + nameof(RenderSubtree), e);
                return true;
            }
        }

        private static bool MeasureSubtree(object __instance, CelestialBody celestial, ref float __result)
        {
            try
            {
                if (!Skip(__instance, celestial)) return true;
                __result = 0f;
                return false;
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(PrincipiaFrameSelector) + "." + nameof(MeasureSubtree), e);
                return true;
            }
        }

        private static bool RenderSubtreeToggleGrid(object __instance, CelestialBody celestial)
        {
            try
            {
                return !Skip(__instance, celestial);
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(PrincipiaFrameSelector) + "." + nameof(RenderSubtreeToggleGrid), e);
                return true;
            }
        }
    }
}
