using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Every player-facing string of the Observatory window, in one place so localization can replace them later.
    /// </summary>
    internal static class ObservatoryText
    {
        public const string WindowTitle = "Observatory";
        public const string Close = "Close";
        public const string NoBodiesKnown = "No bodies are known yet.";
        public const string DiscoveryOff = "Discovery is off in this game mode: every body starts known.";
        public const string SelectHint = "Select a body to see its details.";
        public const string HomeTag = "home";
        public const string StateLabel = "State";
        public const string RoleLabel = "Type";

        public static string Orbits(string parentDisplayName) => "Orbits " + parentDisplayName;

        public static string State(DiscoveryState state)
        {
            switch (state)
            {
                case DiscoveryState.Resolved: return "Resolved";
                case DiscoveryState.Surveyed: return "Surveyed";
                case DiscoveryState.Characterized: return "Characterized";
                default: return "Unknown"; // never shown: the catalog has no Unknown entry
            }
        }

        public static string Role(BodyRole role)
        {
            switch (role)
            {
                case BodyRole.Star: return "Star";
                case BodyRole.Planet: return "Planet";
                default: return "Moon";
            }
        }
    }
}
