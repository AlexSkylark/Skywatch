using System.Collections.Generic;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Decides the state a body starts in when a new game begins (or when a body is first
    /// seen, e.g. after installing a planet pack mid-save).
    /// Rule: in modes that hide bodies, the root star, the home world and the home world's most prominent
    /// moon start Characterized and everything else starts Unknown. In modes that do not hide bodies,
    /// everything starts Characterized. No stock names are hardcoded.
    ///
    /// The most prominent moon is the one with the largest apparent diameter seen from the home world
    /// (radius / semi-major axis). Ties go to the moon that comes first in the body order, so the choice is
    /// deterministic. The other moons start Unknown (not Resolved, which would already show name and orbit):
    /// finding them is the Observatory's first objective.
    /// </summary>
    public static class DiscoveryDefaults
    {
        /// <summary>
        /// True if the mode hides bodies. Only Career and Science do; unknown modes do not,
        /// because hiding bodies in a mode we did not plan for is the riskier failure.
        /// </summary>
        public static bool HidesBodies(GameModeKind mode)
        {
            return mode == GameModeKind.Career || mode == GameModeKind.Science;
        }

        /// <summary>
        /// Apparent size of a body seen from its parent: radius / semi-major axis (proportional to its
        /// angular diameter for small angles). 0 if either value is missing or not a positive number.
        /// </summary>
        public static double ApparentSize(BodyDescriptor body)
        {
            if (body == null) return 0;
            var radius = body.Radius;
            var distance = body.SemiMajorAxis;
            if (!(radius > 0) || !(distance > 0) || double.IsInfinity(radius) || double.IsInfinity(distance)) return 0;
            return radius / distance;
        }

        /// <summary>
        /// Name of the home world's moon with the largest apparent size, in body order on ties;
        /// null if the home world has no moons or is unknown.
        /// </summary>
        public static string MostProminentHomeMoon(IEnumerable<BodyDescriptor> bodies, string homeWorldName)
        {
            if (bodies == null || string.IsNullOrEmpty(homeWorldName)) return null;

            string best = null;
            var bestSize = -1.0;
            foreach (var body in bodies)
            {
                if (body == null || body.IsRoot || body.ParentName != homeWorldName) continue;
                var size = ApparentSize(body);
                if (size > bestSize) // strict: the first of equal moons wins
                {
                    best = body.Name;
                    bestSize = size;
                }
            }
            return best;
        }

        /// <summary>Initial state of every body, in input order.</summary>
        public static IList<KeyValuePair<BodyDescriptor, DiscoveryState>> InitialStates(
            IEnumerable<BodyDescriptor> bodies, string homeWorldName, GameModeKind mode)
        {
            var result = new List<KeyValuePair<BodyDescriptor, DiscoveryState>>();
            if (bodies == null) return result;

            var list = new List<BodyDescriptor>(bodies);
            var prominentMoon = MostProminentHomeMoon(list, homeWorldName);
            foreach (var body in list)
            {
                if (body == null) continue;
                result.Add(new KeyValuePair<BodyDescriptor, DiscoveryState>(
                    body, InitialState(body, homeWorldName, mode, prominentMoon)));
            }
            return result;
        }

        /// <param name="prominentMoonName">Result of <see cref="MostProminentHomeMoon"/> for the same system.</param>
        public static DiscoveryState InitialState(BodyDescriptor body, string homeWorldName, GameModeKind mode,
            string prominentMoonName)
        {
            if (!HidesBodies(mode))
                return DiscoveryState.Characterized;

            if (body.IsRoot || body.IsHomeWorld)
                return DiscoveryState.Characterized;

            if (!string.IsNullOrEmpty(homeWorldName) && body.ParentName == homeWorldName &&
                body.Name == prominentMoonName)
                return DiscoveryState.Characterized;

            return DiscoveryState.Unknown;
        }
    }
}
