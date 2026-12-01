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

        public static string SectorsOpenAt(int level) => $"Surveying the sky needs a level {level} Observatory.";

        // Window header, sky band and region summary
        public const string Opposition = "opposition";
        public const string NeverSurveyedShort = "never surveyed";
        public const string Separator = " · ";
        public const string FaintCompanionsShort = "faint companions";
        public const string SurroundingsCaption = "surroundings";
        public const string NoMoreCompanions = "No more companions seen.";
        public const string SectorHint = "Click a sector of the sky to survey it.";
        public const string EyepieceCaption = "eyepiece";
        public const string SurveySurroundingsShort = "Survey surroundings";
        public const string ProfileLater = "Observation profile appears once surveyed.";

        public static string Level(int level) => "Level " + level;

        public static string Stats(double reach, double speed, int capacity) =>
            $"reach mag {Reach(reach)} · speed {Percent(speed)} · up to {capacity} per survey";

        /// <summary>"2 d", "2 d 4 h" or "5 h" on the game's calendar.</summary>
        public static string ShortDuration(double seconds)
        {
            var day = System.Math.Max(1, KSPUtil.dateTimeFormatter.Day);
            var hours = (long)System.Math.Round(System.Math.Max(0, seconds) / System.Math.Max(1, KSPUtil.dateTimeFormatter.Hour));
            var perDay = System.Math.Max(1L, (long)System.Math.Round(day / (double)System.Math.Max(1, KSPUtil.dateTimeFormatter.Hour)));
            var days = hours / perDay;
            hours -= days * perDay;
            if (days == 0) return hours + " h";
            return hours == 0 ? days + " d" : $"{days} d {hours} h";
        }

        /// <summary>The short price of an activity: "1,500 · 2 d", or only the duration when it is free.</summary>
        public static string ShortCost(double cost, double seconds) =>
            (cost > 0 ? cost.ToString("N0", CultureInfo.InvariantCulture) + Separator : "") + ShortDuration(seconds);

        public static string WithCost(string label, string cost) => cost == null ? label : label + Separator + cost;

        public static string UpgradeShort(int level, PurchaseCurrency currency, double price) =>
            "Upgrade to " + level + Separator + price.ToString("N0", CultureInfo.InvariantCulture) +
            (currency == PurchaseCurrency.Science ? " science" : "");

        public static string ActionVerb(Core.Activities.BodyAction action) =>
            action == Core.Activities.BodyAction.Observe ? "Observe" : "Study";

        public static string LastSurveyed(int daysAgo) =>
            daysAgo == 0 ? "last surveyed today" : "last surveyed " + ReportText.Days(daysAgo) + " ago";

        /// <summary>The second line of the body details; the sector only for bodies outside the home system.</summary>
        public static string TypeLine(BodyRole role, string parent, int? sector)
        {
            var text = Role(role);
            if (parent != null) text += " · orbits " + parent;
            if (sector.HasValue) text += " · in sector " + sector.Value;
            return text;
        }

        // The Sky section (v0.1 slice 3)
        public const string FaintCompanionsSuffix = "· faint companions";
        public const string CompanionsLine =
            "Faint companions: points that follow it across the sky, not yet confirmed.";
        public const string NoCompanions = "No companions seen.";
        public const string CompanionTraces =
            "Faint traces near it: something may be there, but seeing it will need a better instrument.";
        private const string OppositeLegend = "Dashed line: opposite the star; outer planets are closest there.";
        public const string SurveyItsSector = "Survey its sector";
        public const string NeverSurveyed = "Never surveyed.";

        public static string SkyTitle(string homeWorld) => "Sky seen from " + homeWorld;
        public static string SurveySectorButton(int sector) => "Survey sector " + sector;
        public static string SurroundingsTitle(string homePlanet) => "Surroundings of " + homePlanet;
        public static string SectorName(int sector) => "Sector " + sector;

        public static string SectorTitle(int sector) =>
            $"Sector {sector} · {ReportText.Degrees(Core.Sectors.SectorGrid.Start(sector))}–" +
            ReportText.Degrees(Core.Sectors.SectorGrid.End(sector));

        public static string StarInSector(string star) => star + " here";
        public static string KnownHere(string list) => "known: " + (string.IsNullOrEmpty(list) ? "none" : list);
        public static string WithCompanions(string body, bool companions) =>
            companions ? body + " (faint companions)" : body;

        public static string SkyTooltip(string body, IList<string> moons, bool companions)
        {
            var text = body;
            if (moons.Count > 0)
            {
                var names = "";
                for (var i = 0; i < moons.Count; i++) names += (i > 0 ? ", " : "") + moons[i];
                text += ": " + names;
            }
            return companions ? text + " " + FaintCompanionsSuffix : text;
        }

        /// <summary>The last survey of a region, in one line.</summary>
        public static string History(Core.Survey.HistoryLine line)
        {
            if (line == null) return NeverSurveyed;
            var when = line.DaysAgo == 0 ? "today" : ReportText.Days(line.DaysAgo) + " ago";
            var text = $"Last surveyed {when}, reach {Reach(line.Reach)}";
            if (line.NothingNew) text += ": nothing new.";
            else if (line.Names.Count == 0) text += ".";
            else
            {
                var names = "";
                for (var i = 0; i < line.Names.Count; i++)
                    names += (i > 0 ? ", " : "") + ReportText.Name(line.Names[i]);
                text += $": orbit determined for {names}.";
            }
            if (line.FaintTraces) text += " Faint traces near the limit.";
            if (line.MoreDetected) text += " More moving objects await follow-up.";
            if (line.Surveys > 1) text += $" ({line.Surveys} surveys)";
            return text;
        }
        public const string ObservationLog = "Observation log";
        public const string NoReports = "No observations yet.";
        public const string HowItWorks = "How it works";

        public static readonly string[] HowItWorksLines =
        {
            "Magnitude measures how bright a body looks from here (higher is fainter); the Observatory reaches a magnitude.",
            "Surveys find moving objects near {home} or in one of 8 sectors of the sky; inner planets stay close to the star.",
            OppositeLegend,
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
                case LevelFeature.Sectors: return "surveys the sky in 8 sectors";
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

        /// <summary>An instrument's reach as every text shows it: one decimal only when it has one.</summary>
        public static string Reach(double reach) =>
            reach.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace("-", "−");

        public static string LevelLine(int level) => "Observatory level " + level;
        public static string ReachLine(double reach) => "Reach: magnitude " + Reach(reach);

        /// <summary>Speed as a percentage of the base speed (level 1 by default: 100%).</summary>
        public static string SpeedLine(double speed) => "Observation speed: " + Percent(speed);

        private static string Percent(double speed) => (speed * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";

        public static string CapacityLine(int capacity) => "Objects per survey: up to " + capacity;
        public static string SurveyButton(string homePlanet) => "Survey the surroundings of " + homePlanet;

        public static string SurveyCostAndDuration(double cost, double seconds) =>
            (cost > 0 ? cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " funds, " : "") +
            KSPUtil.PrintDateDelta(seconds, false);

        /// <summary>
        /// What the Observatory is doing; <paramref name="name"/> is the target, the surveyed planet or the sector number.
        /// </summary>
        public static string RunningTitle(string kind, string name) =>
            kind == Core.Survey.ActivityKinds.Observe ? "Observing " + name
            : kind == Core.Survey.ActivityKinds.Study ? "Studying " + name
            : kind == Core.Survey.ActivityKinds.SurveySector ? "Surveying sector " + name
            : "Surveying the surroundings of " + name;

        public static string RunningRest(double remainingSeconds, double progress) =>
            $"{(progress * 100).ToString("0", CultureInfo.InvariantCulture)}% · {ShortDuration(remainingSeconds)} left";

        public static string ActionButton(Core.Activities.BodyAction action, string body) =>
            (action == Core.Activities.BodyAction.Observe ? "Observe " : "Study ") + body;

        public static string ActionCostAndDuration(double cost, double seconds) =>
            (cost > 0 ? cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " funds, " : "") +
            ReportText.Days(ReportText.WholeDays(seconds));

        public static string ParentFirst(Core.Activities.BodyAction action, string parent) =>
            (action == Core.Activities.BodyAction.Observe ? "Observe " : "Study ") + parent + " first.";

        public static string TooFaint(double? magnitude, double reach) =>
            magnitude.HasValue
                ? $"Too faint now: magnitude {Number(magnitude.Value)}, the Observatory reaches {Reach(reach)}."
                : "Out of the Observatory's reach.";

        public static string TooFaintAhead(Core.Observation.ApproachOutlook outlook, double reach) =>
            outlook.WithinReach(reach)
                ? $"It comes within reach in {ReportText.Days(outlook.Days)} (magnitude {Number(outlook.Magnitude)})."
                : "Beyond this instrument's reach, even at its brightest.";

        /// <summary>
        /// The details' magnitude line: "mag 0 now · best −1 on Y1 D104 (in 39 d)". The best part only for bodies
        /// still to be studied (<paramref name="outlook"/> null otherwise).
        /// </summary>
        public static string MagnitudeLine(double magnitude, Core.Observation.ApproachOutlook? outlook, double ut)
        {
            var text = magnitude < -5 ? "very bright" : "mag " + Number(magnitude) + " now";
            if (!outlook.HasValue) return text;
            if (!outlook.Value.ShowsBest) return text + Separator + "near its brightest";
            var best = outlook.Value.Magnitude < -5 ? "very bright" : Number(outlook.Value.Magnitude);
            return $"{text} · best {best} on {KSPUtil.PrintDateCompact(ut, false).Replace(",", "")} (in {outlook.Value.Days} d)";
        }

        /// <summary>The magnitude in a catalog row.</summary>
        public static string MagnitudeShort(double? magnitude)
        {
            if (!magnitude.HasValue) return "";
            return magnitude.Value < -5 ? "very bright" : "mag " + Number(magnitude.Value);
        }

        private static string Number(double value) =>
            System.Math.Round(value).ToString("0", System.Globalization.CultureInfo.InvariantCulture).Replace("-", "−");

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
