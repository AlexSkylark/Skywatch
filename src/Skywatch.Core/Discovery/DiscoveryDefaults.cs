namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Decides the state a body starts in when a new game begins (or when a body is first
    /// seen, e.g. after installing a planet pack mid-save).
    /// Rule: the root star, the home world and the home world's moons start Characterized;
    /// everything else starts Unknown. No stock names are hardcoded.
    /// </summary>
    public static class DiscoveryDefaults
    {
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
