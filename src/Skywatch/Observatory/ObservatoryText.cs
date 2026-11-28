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

        // Observatory panel and survey reasons (v0.1 slice 1)
        public const string NoGame = "No game is loaded.";
        public const string Unavailable = "Observatory unavailable in this system.";
        public const string Busy = "The Observatory is busy.";
        public const string NotEnoughFunds = "Not enough funds.";
        public const string Cancel = "Cancel";
        public const string ObservationLog = "Observation log";
        public const string NoReports = "No observations yet.";
        public const string HowItWorks = "How it works";

        public static readonly string[] HowItWorksLines =
        {
            "Magnitude measures how bright a body looks from here: higher means fainter.",
            "The Observatory reaches a magnitude: anything fainter stays out of sight.",
            "A survey looks for moving objects in the surroundings of the home planet and determines their orbits.",
            "Some bodies are too faint for this instrument: they need a better one.",
            "Resolved means the orbit is determined: name and orbit are known, nothing more yet.",
        };

        public static string LevelLine(int level) => "Observatory level " + level;
        public static string ReachLine(double reach) => "Reaches magnitude " + Number(reach);
        public static string SpeedLine(double speed) => "Speed " + speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "×";
        public static string CapacityLine(int capacity) =>
            capacity == 1 ? "Confirms up to 1 object per survey" : $"Confirms up to {capacity} objects per survey";
        public static string SurveyButton(string homePlanet) => "Survey the surroundings of " + homePlanet;

        public static string SurveyCostAndDuration(double cost, double seconds) =>
            (cost > 0 ? cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " funds, " : "") +
            KSPUtil.PrintDateDelta(seconds, false);

        public static string Running(string homePlanet, double remainingSeconds, double progress) =>
            $"Surveying the surroundings of {homePlanet}: {(progress * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture)}%, " +
            $"{KSPUtil.PrintDateDelta(System.Math.Max(0, remainingSeconds), true)} left";

        public static string MagnitudeNow(double? magnitude)
        {
            if (!magnitude.HasValue) return "";
            if (magnitude.Value < -5) return "very bright";
            return "magnitude " + Number(magnitude.Value) + " now";
        }

        private static string Number(double value) =>
            System.Math.Round(value).ToString("0", System.Globalization.CultureInfo.InvariantCulture).Replace("-", "−");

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
