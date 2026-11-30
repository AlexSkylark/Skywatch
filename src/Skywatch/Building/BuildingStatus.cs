namespace Skywatch.Building
{
    internal enum BuildingAvailability
    {
        /// <summary>Not decided yet in this scene.</summary>
        Pending = 0,

        /// <summary>Created, shown and clickable.</summary>
        Available = 1,

        Unavailable = 2,
    }

    /// <summary>Whether the Space Center building works in the current scene; the toolbar button depends on it.</summary>
    internal static class BuildingStatus
    {
        public static BuildingAvailability Availability { get; set; } = BuildingAvailability.Pending;
    }
}
