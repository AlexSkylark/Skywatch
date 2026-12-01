using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;

namespace Skywatch.Core.Survey
{
    /// <summary>
    /// Distances of one body at the evaluation time, measured by the KSP layer: to its nearest star ancestor and to
    /// each instrument's observer. Core never reads positions, only these numbers.
    /// </summary>
    public sealed class BodySnapshot
    {
        public BodySnapshot(string bodyName, double starDistance, IDictionary<string, double> distanceToInstrument)
        {
            BodyName = bodyName;
            StarDistance = starDistance;
            DistanceToInstrument = distanceToInstrument ?? new Dictionary<string, double>();
        }

        public string BodyName { get; }
        public double StarDistance { get; }
        public IDictionary<string, double> DistanceToInstrument { get; }
    }

    /// <summary>The home planet and the surroundings of a planetary system (structural rules, no names).</summary>
    public sealed class HomeSystem
    {
        private readonly BodyHierarchy _hierarchy;
        private readonly Dictionary<string, BodyDescriptor> _byName = new Dictionary<string, BodyDescriptor>(StringComparer.Ordinal);
        private readonly List<BodyDescriptor> _bodies = new List<BodyDescriptor>();

        public HomeSystem(BodyHierarchy hierarchy, IEnumerable<BodyDescriptor> bodies)
        {
            _hierarchy = hierarchy ?? throw new ArgumentNullException(nameof(hierarchy));
            if (bodies == null) return;
            foreach (var body in bodies)
            {
                if (body == null || _byName.ContainsKey(body.Name)) continue;
                _byName[body.Name] = body;
                _bodies.Add(body);
            }
        }

        /// <summary>A star is a root of the hierarchy or a body flagged as a star.</summary>
        public bool IsStar(string bodyName) =>
            bodyName != null && (_hierarchy.GetParent(bodyName) == null ||
                                 (_byName.TryGetValue(bodyName, out var b) && b.IsStar));

        /// <summary>The body's nearest star ancestor; null for stars and unknown bodies.</summary>
        public string StarOf(string bodyName)
        {
            var current = _hierarchy.GetParent(bodyName);
            while (current != null)
            {
                if (IsStar(current)) return current;
                current = _hierarchy.GetParent(current);
            }
            return null;
        }

        /// <summary>
        /// The planet of a body's planetary system: the body itself if its parent is a star, else its ancestor whose
        /// parent is a star. Null for stars and bodies outside any planetary system.
        /// </summary>
        public string PlanetOf(string bodyName)
        {
            if (string.IsNullOrEmpty(bodyName) || !_byName.ContainsKey(bodyName) || IsStar(bodyName)) return null;
            var current = bodyName;
            while (current != null)
            {
                var parent = _hierarchy.GetParent(current);
                if (parent == null) return null;
                if (IsStar(parent)) return current;
                current = parent;
            }
            return null;
        }

        /// <summary>The surroundings of the system <paramref name="planet"/> heads: the planet and all its descendants, in body order.</summary>
        public IList<string> Surroundings(string planet)
        {
            var result = new List<string>();
            if (planet == null) return result;
            foreach (var body in _bodies)
            {
                if (body.Name == planet || _hierarchy.GetAncestors(body.Name).Contains(planet)) result.Add(body.Name);
            }
            return result;
        }

        public BodyDescriptor Descriptor(string bodyName) =>
            bodyName != null && _byName.TryGetValue(bodyName, out var b) ? b : null;

        public IList<BodyDescriptor> Bodies => _bodies;
    }

    /// <summary>Builds survey targets from celestial bodies (the only target kind in v0.1).</summary>
    public static class BodyTargets
    {
        public const string Kind = "body";

        /// <summary>
        /// One target per body of the region, with the candidate rules: own state Unknown and registered; parent's
        /// visible state Surveyed or above; not a root, the home world or a body hosting a vessel. Magnitudes come from
        /// the snapshots for every instrument; the moon bonus applies when the parent's visible state is Characterized.
        /// </summary>
        public static IList<SurveyTarget> Build(DiscoveryLedger ledger, BodyHierarchy hierarchy, HomeSystem system,
            IEnumerable<string> regionBodies, string homeWorldName, ICollection<string> bodiesWithVessels,
            IDictionary<string, BodySnapshot> snapshots, IList<SurveyInstrument> instruments, double homeOrbitRadius,
            SkywatchSettings settings)
        {
            var result = new List<SurveyTarget>();
            if (ledger == null || hierarchy == null || system == null || regionBodies == null || settings == null) return result;

            var order = 0;
            foreach (var name in regionBodies)
            {
                order++;
                var descriptor = system.Descriptor(name);
                if (descriptor == null) continue;

                var parent = hierarchy.GetParent(name);
                var parentVisible = parent != null
                    ? DiscoveryVisibility.VisibleState(ledger, hierarchy, parent)
                    : DiscoveryState.Unknown;
                var eligible =
                    ledger.IsRegistered(name) &&
                    ledger.Get(name) == DiscoveryState.Unknown &&
                    parent != null &&
                    parentVisible >= DiscoveryState.Surveyed &&
                    !descriptor.IsRoot &&
                    !(homeWorldName != null && name == homeWorldName) &&
                    !(bodiesWithVessels != null && bodiesWithVessels.Contains(name));

                var isStar = system.IsStar(name);
                var bonus = !isStar && parentVisible == DiscoveryState.Characterized && !system.IsStar(parent)
                    ? settings.MoonBonus
                    : 0;
                var target = new SurveyTarget(name, Kind, order, eligible, alwaysWithinReach: isStar, bonus: bonus);

                if (!isStar && snapshots != null && snapshots.TryGetValue(name, out var snapshot) && instruments != null)
                {
                    foreach (var instrument in instruments)
                    {
                        double? magnitude = null;
                        if (snapshot.DistanceToInstrument.TryGetValue(instrument.Id, out var distance))
                        {
                            magnitude = Magnitude.Rounded(Magnitude.Apparent(descriptor.Radius, distance, snapshot.StarDistance,
                                homeOrbitRadius, settings.Theta0Arcseconds));
                        }
                        target.WithMagnitude(instrument.Id, magnitude);
                    }
                }
                result.Add(target);
            }
            return result;
        }
    }
}
