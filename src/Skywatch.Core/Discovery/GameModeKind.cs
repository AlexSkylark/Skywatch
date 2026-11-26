namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Engine-agnostic game mode. The KSP layer maps Game.Modes onto this so Core stays
    /// free of KSP references.
    /// </summary>
    public enum GameModeKind
    {
        Sandbox = 0,
        Science = 1,
        Career = 2,

        /// <summary>Any other mode (missions, scenarios, modes added by other mods). Treated like Sandbox.</summary>
        Other = 3,
    }
}
