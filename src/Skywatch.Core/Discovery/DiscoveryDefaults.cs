namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Decides the state a body starts in when a new game begins (or when a body is first
    /// seen, e.g. after installing a planet pack mid-save).
    /// Rule: in modes that hide bodies, the root star, the home world and the home world's moons
    /// start Characterized and everything else starts Unknown. In modes that do not hide bodies,
    /// everything starts Characterized. No stock names are hardcoded.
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

        public static DiscoveryState InitialState(BodyDescriptor body, string homeWorldName, GameModeKind mode)
        {
            if (!HidesBodies(mode))
                return DiscoveryState.Characterized;

            return InitialState(body, homeWorldName);
        }

        /// <summary>Initial state for a mode that hides bodies (Career/Science).</summary>
        public static DiscoveryState InitialState(BodyDescriptor body, string homeWorldName)
        {
            if (body.IsRoot || body.IsHomeWorld)
                return DiscoveryState.Characterized;

            if (!string.IsNullOrEmpty(homeWorldName) && body.ParentName == homeWorldName)
                return DiscoveryState.Characterized;

            return DiscoveryState.Unknown;
        }
    }
}
