using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using Skywatch.Visibility;
using Skywatch.Config;
using Skywatch.Observatory.Instrument;

namespace Skywatch.Observatory.Activities
{
    /// <summary>The survey targets and body snapshots Core is handed, read from the game.</summary>
    internal sealed partial class ActivityController
    {
        /// <summary>
        /// Survey targets of a region at time <paramref name="ut"/> (the activity's end, or now for the DevWindow odds).
        /// Reads data of hidden bodies only to hand it to Core.
        /// </summary>
        internal static IList<SurveyTarget> BuildTargets(SkywatchScenario scenario, string region,
            IList<SurveyInstrument> instruments, double ut, out IList<string> regionBodies)
        {
            scenario.EnsureAllBodiesKnown();
            var system = new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen);
            regionBodies = system.Surroundings(region);
            return Targets(scenario, system, regionBodies, instruments, ut);
        }

        /// <summary>Survey targets of one sector, with each body's sector taken at time <paramref name="ut"/>.</summary>
        internal static IList<SurveyTarget> BuildSectorTargets(SkywatchScenario scenario, int sector,
            IList<SurveyInstrument> instruments, double ut, out ISurveyRegion region)
        {
            scenario.EnsureAllBodiesKnown();
            var sky = new Sky(scenario);
            var map = SkyPositions.At(sky, scenario, ut).Map;
            if (map == null) throw new InvalidOperationException("The system has no usable ecliptic.");
            region = new SectorRegion(sector, map);
            return Targets(scenario, sky.System, map.BodiesIn(sector), instruments, ut);
        }

        private static IList<SurveyTarget> Targets(SkywatchScenario scenario, HomeSystem system, IList<string> regionBodies,
            IList<SurveyInstrument> instruments, double ut)
        {
            var snapshots = Snapshots(scenario.Seen, regionBodies, instruments, ut);
            var vessels = new HashSet<string>(VesselBodies.Current());
            var home = FlightGlobals.GetHomeBody();
            return BodyTargets.Build(scenario.Ledger, scenario.Hierarchy, system, regionBodies,
                home != null ? home.bodyName : null, vessels, snapshots, instruments,
                HomeOrbitRadius(scenario), SettingsLoader.Current);
        }

        /// <summary>Distances at time <paramref name="ut"/>, from orbits, all in one pass (one frame of reference).</summary>
        private static Dictionary<string, BodySnapshot> Snapshots(SeenSystem seen, IList<string> regionBodies,
            IList<SurveyInstrument> instruments, double ut)
        {
            var bodies = new Dictionary<string, CelestialBody>(StringComparer.Ordinal);
            foreach (var b in FlightGlobals.Bodies)
            {
                if (b != null && !bodies.ContainsKey(b.bodyName)) bodies[b.bodyName] = b;
            }

            var positions = new Dictionary<string, Vector3d>(StringComparer.Ordinal);
            Vector3d PositionOf(string name)
            {
                if (!positions.TryGetValue(name, out var p))
                {
                    p = bodies[name].getTruePositionAtUT(ut);
                    positions[name] = p;
                }
                return p;
            }

            var observerOf = new Dictionary<string, string>(StringComparer.Ordinal);
            var home = FlightGlobals.GetHomeBody();
            foreach (var i in instruments)
                observerOf[i.Id] = i.Id == KscObservatory.Id && home != null ? home.bodyName : null;

            var result = new Dictionary<string, BodySnapshot>(StringComparer.Ordinal);
            foreach (var name in regionBodies)
            {
                if (!bodies.ContainsKey(name)) continue;
                // The light source on the real hierarchy: a star, or the point of a pair of stars (physics ignores the seen system).
                var star = seen.LightSourceOf(name);
                if (star == null || !bodies.ContainsKey(star)) continue;
                var position = PositionOf(name);
                var distances = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var pair in observerOf)
                {
                    if (pair.Value == null || !bodies.ContainsKey(pair.Value)) continue;
                    distances[pair.Key] = (position - PositionOf(pair.Value)).magnitude;
                }
                result[name] = new BodySnapshot(name, (position - PositionOf(star)).magnitude, distances);
            }
            return result;
        }
    }
}
