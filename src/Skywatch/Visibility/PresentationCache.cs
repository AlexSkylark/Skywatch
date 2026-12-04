using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Visibility
{
    /// <summary>
    /// The presentation of every body for the current game, read by the Harmony patches every frame.
    /// Filled by <see cref="VisibilityController.ApplyVisibility"/>; empty when no game is loaded.
    ///
    /// Fail-open by design: a body that is not in the cache is never hidden or blocked. Showing too
    /// much is the safer failure (a player must never lose access to a body because of a stale cache).
    /// </summary>
    internal static class PresentationCache
    {
        private static readonly Dictionary<CelestialBody, BodyPresentation> Presentations =
            new Dictionary<CelestialBody, BodyPresentation>();

        public static int Count => Presentations.Count;

        public static void Set(CelestialBody body, BodyPresentation presentation)
        {
            if (body != null) Presentations[body] = presentation;
        }

        public static void Clear()
        {
            Presentations.Clear();
            Compatibility.UnknownBodies.Publish();
        }

        /// <summary>The presentations as a list, for the code that publishes what other mods may see.</summary>
        public static List<KeyValuePair<CelestialBody, BodyPresentation>> Snapshot() =>
            new List<KeyValuePair<CelestialBody, BodyPresentation>>(Presentations);

        public static bool TryGet(CelestialBody body, out BodyPresentation presentation)
        {
            if (body == null)
            {
                presentation = default;
                return false;
            }
            return Presentations.TryGetValue(body, out presentation);
        }

        public static bool HidesBody(CelestialBody body) => TryGet(body, out var p) && !p.ShowBody;

        public static bool HidesOrbit(CelestialBody body) => TryGet(body, out var p) && !p.ShowOrbit;

        public static bool HidesName(CelestialBody body) => TryGet(body, out var p) && !p.ShowName;

        public static bool BlocksFocus(CelestialBody body) => TryGet(body, out var p) && !p.Focusable;

        public static bool BlocksTarget(CelestialBody body) => TryGet(body, out var p) && !p.Targetable;
    }
}
