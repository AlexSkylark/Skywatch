namespace Skywatch.Core.Levels
{
    /// <summary>The <c>toolbarButton</c> setting.</summary>
    public enum ToolbarButtonMode
    {
        /// <summary>No button where the building works.</summary>
        Auto = 0,
        Always = 1,
    }

    /// <summary>Where the player can be when opening the Observatory window.</summary>
    public enum ObservatoryScene
    {
        SpaceCenter = 0,
        TrackingStation = 1,
        Other = 2,
    }

    /// <summary>
    /// How the Observatory window is reached. The building is never the only way: where it is not available the
    /// toolbar button takes its place.
    /// </summary>
    public static class EntryPoints
    {
        public static bool ShowsToolbarButton(ObservatoryScene scene, bool buildingAvailable, ToolbarButtonMode mode)
        {
            switch (scene)
            {
                case ObservatoryScene.TrackingStation: return true;
                case ObservatoryScene.SpaceCenter: return !buildingAvailable || mode == ToolbarButtonMode.Always;
                default: return false;
            }
        }
    }
}
