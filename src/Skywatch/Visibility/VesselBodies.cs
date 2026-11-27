using System.Collections.Generic;

namespace Skywatch.Visibility
{
    /// <summary>
    /// Names of the bodies that host a vessel, for the "vessels at hidden bodies" rule.
    /// Every vessel counts (ships, debris, EVA kerbals, flags...) except space objects
    /// (asteroids and comets are both VesselType.SpaceObject): they are not the player's doing.
    /// </summary>
    internal static class VesselBodies
    {
        /// <summary>
        /// From the save's protovessels. The only complete source while the scenario loads: the game
        /// creates Vessel objects after ScenarioModule.OnLoad, and never in the Editor.
        /// </summary>
        public static List<string> FromProtoVessels()
        {
            var result = new List<string>();
            var game = HighLogic.CurrentGame;
            if (game == null || game.flightState == null || game.flightState.protoVessels == null) return result;

            var bodies = FlightGlobals.Bodies;
            if (bodies == null) return result;

            foreach (var pv in game.flightState.protoVessels)
            {
                if (pv == null || pv.vesselType == VesselType.SpaceObject || pv.orbitSnapShot == null) continue;
                var index = pv.orbitSnapShot.ReferenceBodyIndex;
                if (index < 0 || index >= bodies.Count) continue;
                var body = bodies[index];
                if (body != null) AddOnce(result, body.bodyName);
            }
            return result;
        }

        /// <summary>From live Vessel objects (Space Center, Tracking Station, Flight), falling back to protovessels.</summary>
        public static List<string> Current()
        {
            if (FlightGlobals.fetch == null || FlightGlobals.Vessels == null || FlightGlobals.Vessels.Count == 0)
                return FromProtoVessels();

            var result = new List<string>();
            foreach (var vessel in FlightGlobals.Vessels)
            {
                var body = BodyOf(vessel);
                if (body != null) AddOnce(result, body.bodyName);
            }
            return result;
        }

        /// <summary>The body a vessel orbits or is landed on; null for space objects and vessels without an orbit.</summary>
        public static CelestialBody BodyOf(Vessel vessel)
        {
            if (vessel == null || vessel.vesselType == VesselType.SpaceObject) return null;
            if (vessel.orbitDriver == null || vessel.orbit == null) return null;
            var body = vessel.mainBody;
            return body != null ? body : null;
        }

        private static void AddOnce(List<string> list, string name)
        {
            if (!string.IsNullOrEmpty(name) && !list.Contains(name)) list.Add(name);
        }
    }
}
