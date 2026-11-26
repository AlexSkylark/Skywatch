namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Progressive discovery stages of a celestial body (see docs/roadmap.md).
    /// The numeric order matters: discovery only moves forward.
    /// </summary>
    public enum DiscoveryState
    {
        /// <summary>Hidden from the player entirely.</summary>
        Unknown = 0,

        /// <summary>Name revealed, only the orbit is shown in the tracking station.</summary>
        Resolved = 1,

        /// <summary>Body appears in the tracking station with biome count and surface traits.</summary>
        Surveyed = 2,

        /// <summary>Body available in flight; science multipliers active.</summary>
        Characterized = 3,
    }
}
