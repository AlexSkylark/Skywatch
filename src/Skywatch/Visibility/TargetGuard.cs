namespace Skywatch.Visibility
{
    /// <summary>
    /// Single decision point for "may this body be the vessel's target?", shared by the SetVesselTarget patch,
    /// the context-menu patch, the target safety net and the self-tests (the game has no read-only
    /// targetability flag for bodies, so this decision is what the checks read).
    /// </summary>
    internal static class TargetGuard
    {
        public static bool Allows(CelestialBody body) => !PresentationCache.BlocksTarget(body);

        /// <summary>
        /// Clears the active vessel's target if it is a body that may not be targeted. Returns true if cleared.
        /// Used on every apply and when another path set the target (OnTargetObjectChanged).
        /// </summary>
        public static bool ClearIfBlocked(string trigger)
        {
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.fetch == null) return false;
            var body = FlightGlobals.fetch.VesselTarget as CelestialBody;
            if (body == null || Allows(body)) return false;

            FlightGlobals.fetch.SetVesselTarget(null, true);
            Log.Warn($"Target cleared: {body.bodyName} is not characterized ({trigger}).");
            return true;
        }
    }
}
