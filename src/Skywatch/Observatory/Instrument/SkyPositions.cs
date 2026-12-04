using System;
using System.Collections.Generic;
using Skywatch.Core.Sectors;

namespace Skywatch.Observatory.Instrument
{
    /// <summary>
    /// The positions of every body at one time, in the frame Core's sky sectors use. The game's world axes turn with
    /// the home world (differently in each scene and session), so every vector is converted to the inertial frame the
    /// orbits are defined in (right-handed, z up, longitude of the ascending node measured from +x), in one pass.
    /// </summary>
    internal sealed class SkyPositions
    {
        private readonly Dictionary<string, SkyVector> _positions = new Dictionary<string, SkyVector>(StringComparer.Ordinal);

        private SkyPositions()
        {
        }

        /// <summary>The sector map of this moment; null when the system has no usable ecliptic.</summary>
        public SectorMap Map { get; private set; }

        public SkyVector? Position(string body) =>
            body != null && _positions.TryGetValue(body, out var p) ? p : (SkyVector?)null;

        public static SkyPositions At(Sky sky, SkywatchScenario scenario, double ut)
        {
            var result = new SkyPositions();
            var home = sky.Home;
            var planet = sky.HomePlanet;
            if (home == null || planet == null || planet.orbitDriver == null || planet.orbit == null) return result;
            var star = sky.Body(sky.System.StarOf(planet.bodyName));
            if (star == null) return result;

            var origin = home.getTruePositionAtUT(ut);
            foreach (var descriptor in sky.System.Bodies)
            {
                var body = sky.Body(descriptor.Name);
                if (body != null) result._positions[descriptor.Name] = Inertial(body.getTruePositionAtUT(ut) - origin);
            }

            var normal = planet.orbit.OrbitFrame.Z;
            var atTimeZero = Inertial(planet.getTruePositionAtUT(0) - star.getTruePositionAtUT(0));
            var frame = SkyFrame.Create(new SkyVector(normal.x, normal.y, normal.z), new SkyVector(1, 0, 0), atTimeZero);
            if (frame != null)
                result.Map = new SectorMap(scenario.Hierarchy, sky.System, home.bodyName, frame, result.Position);
            return result;
        }

        /// <summary>From a difference of the game's world positions (y up, turning frame) to the inertial frame.</summary>
        private static SkyVector Inertial(Vector3d worldDifference)
        {
            var v = Planetarium.Zup.LocalToWorld(worldDifference.xzy);
            return new SkyVector(v.x, v.y, v.z);
        }
    }
}
