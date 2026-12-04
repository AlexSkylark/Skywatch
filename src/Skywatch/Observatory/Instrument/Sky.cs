using System;
using System.Collections.Generic;
using Skywatch.Core.Observation;
using Skywatch.Core.Activities;
using Skywatch.Core.Survey;
using Skywatch.Config;

namespace Skywatch.Observatory.Instrument
{
    /// <summary>
    /// The sky as the KSC Observatory (the home world, from its centre) sees it: magnitudes, orbital periods and the
    /// next closest approach, read from the game and handed to Core. Build one per use; it only caches lookups.
    /// Callers ask only about bodies the player may know.
    /// </summary>
    internal sealed class Sky
    {
        private readonly SkywatchScenario _scenario;
        private readonly Dictionary<string, CelestialBody> _bodies = new Dictionary<string, CelestialBody>(StringComparer.Ordinal);

        public Sky(SkywatchScenario scenario)
        {
            _scenario = scenario;
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && !_bodies.ContainsKey(body.bodyName)) _bodies[body.bodyName] = body;
            }
            System = new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen);
            Home = FlightGlobals.GetHomeBody();
            var planet = Home != null ? System.PlanetOf(Home.bodyName) : null;
            HomePlanet = Body(planet);
            // Physics keeps the real hierarchy: the orbit that carries the home world around its light source.
            var radius = Home != null ? scenario.Seen.LightOrbitRadius(Home.bodyName) : 0;
            HomeOrbitRadius = radius > 0 && !double.IsInfinity(radius) ? radius : 0;
        }

        public HomeSystem System { get; }
        public CelestialBody Home { get; }
        public CelestialBody HomePlanet { get; }

        /// <summary>The home planet's orbit radius around its star; 0 if missing (Observatory unavailable).</summary>
        public double HomeOrbitRadius { get; }

        public CelestialBody Body(string name) => name != null && _bodies.TryGetValue(name, out var b) ? b : null;

        public bool IsStar(string name) => System.IsStar(name);

        public string ParentOf(string name) => _scenario.Hierarchy.GetParent(name);

        /// <summary>The orbital period of a body around its parent; 0 if it has no orbit.</summary>
        public static double Period(CelestialBody body) =>
            body != null && body.orbitDriver != null && body.orbit != null ? body.orbit.period : 0;

        /// <summary>
        /// Magnitude seen from the KSC at a time; null for stars, the home world and bodies with unusable data.
        /// </summary>
        public double? Magnitude(string bodyName, double ut)
        {
            var body = Body(bodyName);
            if (body == null || Home == null || body == Home || HomeOrbitRadius <= 0 || System.IsStar(bodyName))
                return null;
            var star = Body(_scenario.Seen.LightSourceOf(bodyName));
            if (star == null) return null;
            var position = body.getTruePositionAtUT(ut);
            return Core.Observation.Magnitude.Rounded(Core.Observation.Magnitude.Apparent(body.Radius,
                (position - Home.getTruePositionAtUT(ut)).magnitude,
                (position - star.getTruePositionAtUT(ut)).magnitude, HomeOrbitRadius,
                SettingsLoader.Current.Theta0Arcseconds));
        }

        /// <summary>The next closest approach; null when there is nothing to say (or it cannot be computed).</summary>
        public ApproachOutlook? Outlook(string bodyName, double now)
        {
            try
            {
                var magnitude = Magnitude(bodyName, now);
                if (!magnitude.HasValue) return null;
                var chosen = ClosestApproach.Select(_scenario.Seen.RealHierarchy, Home.bodyName, bodyName);
                var delay = Delay(chosen, now);
                if (!delay.HasValue) return null;
                return ClosestApproach.Describe(magnitude, Magnitude(bodyName, now + delay.Value), delay,
                    KSPUtil.dateTimeFormatter.Day);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Closest approach of " + bodyName);
                return null;
            }
        }

        private double? Delay(ApproachCase chosen, double now)
        {
            var target = Body(chosen.TargetSide);
            if (target == null || target.orbitDriver == null) return null;
            switch (chosen.Kind)
            {
                case ApproachKind.Alignment:
                    var observer = Body(chosen.ObserverSide);
                    if (observer == null || observer.orbitDriver == null) return null;
                    return ClosestApproach.AlignmentDelay(Motion(observer), Motion(target), now);
                case ApproachKind.Periapsis:
                    var period = Period(target);
                    if (!Core.Activities.ActivityRules.IsPeriod(period)) return null;
                    return ClosestApproach.PeriapsisDelay(target.orbit.getObtAtUT(now), period);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Longitude around the parent from orbital elements, in the game's reference plane (z up, no axis swap). The
        /// frame turns with the home world, so values are only compared within one call.
        /// </summary>
        private static OrbitMotion Motion(CelestialBody body)
        {
            var orbit = body.orbit;
            return new OrbitMotion(Period(body), Math.Cos(orbit.inclination * Math.PI / 180) < 0, ut =>
            {
                var r = orbit.getRelativePositionAtUT(ut);
                return Math.Atan2(r.y, r.x);
            });
        }
    }
}
