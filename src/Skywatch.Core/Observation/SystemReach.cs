using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Observation
{
    /// <summary>
    /// The reach that finds everything in the loaded system: the faintest body at its closest, plus some headroom, up to
    /// a whole magnitude. Distances come from the orbits' semi-major axes, so the result does not depend on the date.
    /// Only the system's own data is used: no body is named.
    /// </summary>
    public static class SystemReach
    {
        public const double Headroom = 0.5;

        public sealed class Result
        {
            public Result(string faintestBody, double magnitude)
            {
                FaintestBody = faintestBody;
                Magnitude = magnitude;
            }

            public string FaintestBody { get; }

            /// <summary>The faintest body's magnitude at its closest.</summary>
            public double Magnitude { get; }

            public double Reach => Math.Ceiling(Magnitude + Headroom);
        }

        /// <summary>
        /// Null when there is no home world or no body with usable data. Stars, the home world and the bodies in
        /// <paramref name="ignored"/> (points a planet pack does not draw) do not count.
        /// </summary>
        public static Result Derive(IList<BodyDescriptor> bodies, double theta0Arcseconds,
            ICollection<string> ignored = null)
        {
            if (bodies == null) return null;
            var byName = new Dictionary<string, BodyDescriptor>(StringComparer.Ordinal);
            BodyDescriptor home = null;
            foreach (var body in bodies)
            {
                if (body == null || byName.ContainsKey(body.Name)) continue;
                byName.Add(body.Name, body);
                if (body.IsHomeWorld && home == null) home = body;
            }
            if (home == null) return null;

            var homePath = Path(byName, home);
            var homePlanet = ChildOfStar(homePath);
            if (homePlanet == null) return null;

            Result faintest = null;
            foreach (var body in byName.Values)
            {
                if (body == home || IsStar(body) || ignored != null && ignored.Contains(body.Name)) continue;
                var path = Path(byName, body);
                var planet = ChildOfStar(path);
                if (planet == null) continue;
                var magnitude = Core.Observation.Magnitude.Rounded(Core.Observation.Magnitude.Apparent(body.Radius,
                    Separation(path, homePath), planet.SemiMajorAxis, homePlanet.SemiMajorAxis, theta0Arcseconds));
                if (!magnitude.HasValue || double.IsInfinity(magnitude.Value)) continue;
                if (faintest == null || magnitude.Value > faintest.Magnitude)
                    faintest = new Result(body.Name, magnitude.Value);
            }
            return faintest;
        }

        /// <summary>
        /// The same on a system with points. Positions keep the real hierarchy and the light source is the nearest star or
        /// star point, so a planet around a pair is measured from the point it orbits and the reach is not inflated. A
        /// point is never the faintest body (docs/specs/v0.1-points.md).
        /// </summary>
        public static Result Derive(SeenSystem system, double theta0Arcseconds)
        {
            if (system == null) return null;
            BodyDescriptor home = null;
            foreach (var body in system.Real)
            {
                if (body.IsHomeWorld) { home = body; break; }
            }
            if (home == null) return null;

            var homeOrbit = system.OrbitAroundLight(home.Name);
            if (homeOrbit == null) return null;
            var homePath = Path(system, home);

            Result faintest = null;
            foreach (var body in system.Real)
            {
                if (body == home || IsStar(body) || system.IsPoint(body.Name)) continue;
                var orbit = system.OrbitAroundLight(body.Name);
                if (orbit == null) continue;
                var magnitude = Core.Observation.Magnitude.Rounded(Core.Observation.Magnitude.Apparent(body.Radius,
                    Separation(Path(system, body), homePath), orbit.SemiMajorAxis, homeOrbit.SemiMajorAxis,
                    theta0Arcseconds));
                if (!magnitude.HasValue || double.IsInfinity(magnitude.Value)) continue;
                if (faintest == null || magnitude.Value > faintest.Magnitude)
                    faintest = new Result(body.Name, magnitude.Value);
            }
            return faintest;
        }

        private static List<BodyDescriptor> Path(SeenSystem system, BodyDescriptor body)
        {
            var path = new List<BodyDescriptor>();
            foreach (var name in system.RealHierarchy.GetAncestors(body.Name))
            {
                if (path.Count == 0) path.Add(body);
                foreach (var candidate in system.Real)
                {
                    if (candidate.Name == name) { path.Add(candidate); break; }
                }
            }
            if (path.Count == 0) path.Add(body);
            return path;
        }

        private static bool IsStar(BodyDescriptor body) => body.IsStar || body.IsRoot;

        /// <summary>The body and everything it orbits, up to the root.</summary>
        private static List<BodyDescriptor> Path(Dictionary<string, BodyDescriptor> byName, BodyDescriptor body)
        {
            var path = new List<BodyDescriptor>();
            while (body != null && !path.Contains(body))
            {
                path.Add(body);
                body = body.ParentName != null && byName.TryGetValue(body.ParentName, out var parent) ? parent : null;
            }
            return path;
        }

        /// <summary>The first body of a path that orbits a star: what carries it around that star.</summary>
        private static BodyDescriptor ChildOfStar(List<BodyDescriptor> path)
        {
            for (var i = 0; i + 1 < path.Count; i++)
            {
                if (IsStar(path[i + 1])) return path[i];
            }
            return null;
        }

        /// <summary>
        /// The typical closest distance between two bodies: the difference of the orbits around the first body they
        /// share. 0 (unusable) when both orbits have the same size.
        /// </summary>
        private static double Separation(List<BodyDescriptor> path, List<BodyDescriptor> homePath)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var shared = homePath.IndexOf(path[i]);
                if (shared < 0) continue;
                var side = i > 0 ? path[i - 1].SemiMajorAxis : 0;
                var homeSide = shared > 0 ? homePath[shared - 1].SemiMajorAxis : 0;
                return Math.Abs(side - homeSide);
            }
            return 0;
        }
    }
}
