using System.Collections.Generic;
using Skywatch.Core.Options;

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
        /// True if the mode hides bodies. Only Career and Science do, and only with the save's discovery option on;
        /// unknown modes do not, because hiding bodies in a mode we did not plan for is the riskier failure.
        /// </summary>
        public static bool HidesBodies(GameModeKind mode, GameOptions options)
        {
            return (options ?? GameOptions.Defaults).DiscoveryOn &&
                   (mode == GameModeKind.Career || mode == GameModeKind.Science);
        }

        /// <summary>
        /// The planets of the home star, in body order: bodies whose parent is the home star (the nearest star among the
        /// home world's ancestors), other than the home world, stars and points the system does not draw. Their moons
        /// are not included. Empty if the home world or its star cannot be found.
        /// </summary>
        public static IList<string> HomeStarPlanets(IEnumerable<BodyDescriptor> bodies, string homeWorldName)
        {
            var result = new List<string>();
            if (bodies == null || string.IsNullOrEmpty(homeWorldName)) return result;

            var byName = new Dictionary<string, BodyDescriptor>(System.StringComparer.Ordinal);
            var list = new List<BodyDescriptor>();
            foreach (var body in bodies)
            {
                if (body == null || byName.ContainsKey(body.Name)) continue;
                byName.Add(body.Name, body);
                list.Add(body);
            }
            if (!byName.TryGetValue(homeWorldName, out var home)) return result;

            // Bounded walk: a malformed chain of parents must not loop.
            BodyDescriptor star = null;
            var current = home;
            for (var steps = 0; steps <= list.Count && current != null; steps++)
            {
                if (current.IsRoot || current.ParentName == null ||
                    !byName.TryGetValue(current.ParentName, out var parent)) break;
                if (parent.IsStar || parent.IsRoot)
                {
                    star = parent;
                    break;
                }
                current = parent;
            }
            if (star == null) return result;

            foreach (var body in list)
            {
                if (body.IsRoot || body.ParentName != star.Name || body.IsHomeWorld || body.IsStar || body.IsPoint)
                    continue;
                result.Add(body.Name);
            }
            return result;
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
        /// <param name="homeCompanionStars">Stars that share a star point with the home world's lineage
        /// (<see cref="SeenSystem.HomeCompanionStars"/>); they start Characterized like the home star. Null if none.</param>
        public static IList<KeyValuePair<BodyDescriptor, DiscoveryState>> InitialStates(
            IEnumerable<BodyDescriptor> bodies, string homeWorldName, GameModeKind mode, GameOptions options,
            ISet<string> homeCompanionStars = null)
        {
            var result = new List<KeyValuePair<BodyDescriptor, DiscoveryState>>();
            if (bodies == null) return result;

            var list = new List<BodyDescriptor>(bodies);
            var prominentMoon = MostProminentHomeMoon(list, homeWorldName);
            options = options ?? GameOptions.Defaults;
            var known = options.HomeStarPlanetsKnown
                ? new HashSet<string>(HomeStarPlanets(list, homeWorldName), System.StringComparer.Ordinal)
                : null;
            foreach (var body in list)
            {
                if (body == null) continue;
                result.Add(new KeyValuePair<BodyDescriptor, DiscoveryState>(
                    body, InitialState(body, homeWorldName, mode, prominentMoon, options, known, homeCompanionStars)));
            }
            return result;
        }

        /// <param name="prominentMoonName">Result of <see cref="MostProminentHomeMoon"/> for the same system.</param>
        /// <param name="homeStarPlanets">Names from <see cref="HomeStarPlanets"/> when the save starts with them
        /// known; null otherwise.</param>
        public static DiscoveryState InitialState(BodyDescriptor body, string homeWorldName, GameModeKind mode,
            string prominentMoonName, GameOptions options, ISet<string> homeStarPlanets = null,
            ISet<string> homeCompanionStars = null)
        {
            if (!HidesBodies(mode, options))
                return DiscoveryState.Characterized;

            if (body.IsRoot || body.IsHomeWorld)
                return DiscoveryState.Characterized;

            if (homeCompanionStars != null && homeCompanionStars.Contains(body.Name))
                return DiscoveryState.Characterized;

            if (!string.IsNullOrEmpty(homeWorldName) && body.ParentName == homeWorldName &&
                body.Name == prominentMoonName)
                return DiscoveryState.Characterized;

            if (homeStarPlanets != null && homeStarPlanets.Contains(body.Name))
                return DiscoveryState.Resolved;

            return DiscoveryState.Unknown;
        }
    }
}
