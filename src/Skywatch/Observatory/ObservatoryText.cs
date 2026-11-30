using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Levels;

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

        // Body details (v0.1 slice 2)
        public const string Legend = "Legend";
        public const string Star = "Star";

        public static readonly string[] LegendLines =
        {
            "First letter: R is rocky (a solid surface), G is gaseous (no solid surface).",
            "Digit: size on a scale where the home world is 5; each step doubles or halves the radius.",
            "a: an atmosphere was detected.",
            "o: an ocean was detected.",
        };

        // Observatory panel and action reasons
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
            "Magnitude measures how bright a body looks from here (higher is fainter); the Observatory reaches a magnitude.",
            "A survey finds moving objects near the home planet and determines their orbits (Resolved).",
            "Observing a body tells what kind of world it is (Surveyed); studying it charts it for flights (Characterized).",
            "Faint bodies take longer; each body has a best time to look, when it comes closest.",
            "Some bodies are beyond this instrument: they need a better one.",
        };

        // The building and buying levels
        public const string BuildingName = "KSC Observatory";
        public const string BuildingDescription = "Surveys the sky and keeps track of what has been found.";
        public const string Upgrade = "Upgrade";

        public static string UpgradeButton(int level) => "Upgrade to level " + level;
        public static string UpgradeTitle(int level) => $"Upgrade the KSC Observatory to level {level}?";
        public static string Upgraded(int level) => $"KSC Observatory upgraded to level {level}.";

        public static string Price(PurchaseCurrency currency, double amount) =>
            amount.ToString("N0", CultureInfo.InvariantCulture) +
            (currency == PurchaseCurrency.Science ? " science" : " funds");

        public static string PurchaseReason(PurchaseBlock block)
        {
            switch (block)
            {
                case PurchaseBlock.DiscoveryOff: return "Discovery is off in this game.";
                case PurchaseBlock.HighestLevel: return "The Observatory is at its highest level.";
                case PurchaseBlock.NotEnoughFunds: return NotEnoughFunds;
                case PurchaseBlock.NotEnoughScience: return "Not enough science.";
                default: return "";
            }
        }

        /// <summary>The new value of one thing a level changes, worded as the current stats are.</summary>
        public static string Change(LevelChange change)
        {
            switch (change.Feature)
            {
                case LevelFeature.Reach: return ReachLine(change.To);
                case LevelFeature.Capacity: return CapacityLine((int)change.To);
                case LevelFeature.Speed: return SpeedLine(change.To);
                default: return "";
            }
        }

        public static string ChangesText(IList<LevelChange> changes)
        {
            var text = "";
            for (var i = 0; i < changes.Count; i++)
                text += (i > 0 ? "\n" : "") + Change(changes[i]);
            return text;
        }

        public static string LevelLine(int level) => "Observatory level " + level;
        public static string ReachLine(double reach) => "Reach: magnitude " + Number(reach);

        /// <summary>Speed as a percentage of the base speed (level 1 by default: 100%).</summary>
        public static string SpeedLine(double speed) =>
            "Observation speed: " + (speed * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";

        public static string CapacityLine(int capacity) => "Objects per survey: up to " + capacity;
        public static string SurveyButton(string homePlanet) => "Survey the surroundings of " + homePlanet;

        public static string SurveyCostAndDuration(double cost, double seconds) =>
            (cost > 0 ? cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " funds, " : "") +
            KSPUtil.PrintDateDelta(seconds, false);

        /// <summary>The current-activity line; <paramref name="name"/> is the target, or the surveyed planet.</summary>
        public static string Running(string kind, string name, double remainingSeconds, double progress)
        {
            var what = kind == Core.Survey.ActivityKinds.Observe ? "Observing " + name
                : kind == Core.Survey.ActivityKinds.Study ? "Studying " + name
                : "Surveying the surroundings of " + name;
            return $"{what}: {(progress * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture)}%, " +
                   $"{KSPUtil.PrintDateDelta(System.Math.Max(0, remainingSeconds), true)} left";
        }

        public static string ActionButton(Core.Activities.BodyAction action, string body) =>
            (action == Core.Activities.BodyAction.Observe ? "Observe " : "Study ") + body;

        public static string ActionCostAndDuration(double cost, double seconds) =>
            (cost > 0 ? cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " funds, " : "") +
            ReportText.Days(ReportText.WholeDays(seconds));

        public static string ParentFirst(Core.Activities.BodyAction action, string parent) =>
            (action == Core.Activities.BodyAction.Observe ? "Observe " : "Study ") + parent + " first.";

        public static string TooFaint(double? magnitude, double reach) =>
            magnitude.HasValue
                ? $"Too faint now: magnitude {Number(magnitude.Value)}, the Observatory reaches {Number(reach)}."
                : "Out of the Observatory's reach.";

        public static string TooFaintAhead(Core.Observation.ApproachOutlook outlook, double reach) =>
            outlook.WithinReach(reach)
                ? $"It comes within reach in {ReportText.Days(outlook.Days)} (magnitude {Number(outlook.Magnitude)})."
                : "Beyond this instrument's reach, even at its brightest.";

        /// <summary>The closest-approach part of a catalog row.</summary>
        public static string Approach(Core.Observation.ApproachOutlook outlook) =>
            outlook.ShowsBest
                ? $"best: {Brightness(outlook.Magnitude)} in {ReportText.Days(outlook.Days)}"
                : "near its brightest";

        /// <summary>The closest-approach line of the details, with its date.</summary>
        public static string ApproachWithDate(Core.Observation.ApproachOutlook outlook, double ut) =>
            outlook.ShowsBest
                ? $"best: {Brightness(outlook.Magnitude)} on {KSPUtil.PrintDate(ut, false)}, in {ReportText.Days(outlook.Days)}"
                : "near its brightest";

        private static string Brightness(double magnitude) => ReportText.Magnitude(magnitude);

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
