using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Turns Core's structured reports into text. Only Resolved data is used (name, what it orbits, magnitude), so a
    /// report never says more than the stage reveals. Names come from the game's display names; every string here is
    /// player-facing and kept in one place for later localization. Which sentence is used is decided by ReportRules.
    /// </summary>
    internal static class ReportText
    {
        public const string CompleteTitle = "Survey complete";
        public const string CancelledMessage = "Survey cancelled.";
        public const string FullReportHint = "Full report in the Observatory.";

        // Sentence sets, in VariantSet order: three plain sentences, then two lighter ones (ReportRules.PlainVariants
        // and KerbalVariants). {parent} and {star} are replaced with the parent's display name.
        private static readonly string[][] Sentences =
        {
            new[] // SeenNearLimit
            {
                "barely above the instrument's limit, it drifted between the exposures.",
                "so faint it was nearly lost in the noise, but it moved.",
                "caught on a second look: a faint point that had shifted against the stars.",
                "spotted by an intern who refused to go home: a faint point, barely there, that had moved.",
                "a faint smudge first blamed on a fingerprint on the lens, until it moved.",
            },
            new[] // SeenClear
            {
                "a point of light that drifted between the exposures.",
                "a steady point that changed place against the background stars.",
                "a point on no star chart, in a different place on each exposure.",
                "a point of light that moved between the exposures, much to the surprise of whoever was meant to be watching.",
                "it moved between the exposures and settled a long-running bet in the control room.",
            },
            new[] // SeenVeryBright
            {
                "a bright point long taken for a star, until it moved.",
                "bright enough to have been seen before, but never followed: it moves.",
                "a bright light no chart explains, now caught moving.",
                "a bright point the night crew had been using to focus the telescope, until it moved.",
                "a light several kerbals had already reported as a UFO.",
            },
            new[] // OrbitMoon
            {
                "Follow-up positions put it in orbit around {parent}.",
                "Its path curves around {parent}: a moon.",
                "Night after night it keeps close to {parent}, circling it.",
                "It circles {parent}, and someone has already asked how long the flight would take.",
                "It circles {parent}, and the mission planners have already claimed a whiteboard.",
            },
            new[] // OrbitPlanet
            {
                "Follow-up positions put it in orbit around {star}.",
                "Bound to no planet, it wanders around {star} on its own.",
                "A new wanderer, its orbit around {star} now known.",
                "It wanders around {star}, and the flight planners have already started arguing.",
                "Its orbit around {star} is now known, and so is the next item on everyone's wish list.",
            },
        };

        private static readonly string[] FirstDiscoveryClosings =
        {
            "The sky just got a little bigger.",
            "Proof that the charts were never complete.",
            "The first entry the Observatory has added to the catalog of the sky.",
            "Someone is already lobbying for a bigger telescope.",
            "Word reached the Astronaut Complex before the report was even finished.",
        };

        private static readonly string[] DiscoveryClosings =
        {
            "One more entry for the catalog. The charts are getting crowded.",
            "A good week at the Observatory.",
            "Another moving object, another orbit on the books.",
            "Another one pinned down. The night crew demands snacks.",
            "Pinned to an orbit. Somebody at Mission Control is already sketching a trajectory on a napkin.",
        };

        private static readonly string[] NothingNewClosings =
        {
            "The sky kept its secrets this time.",
            "Nothing new this time. The telescope will be pointed up again soon.",
            "Clear skies, and nothing new under them.",
            "Only old friends and background stars. The coffee was good, at least.",
            "Nothing new. The night crew blames the weather.",
        };

        internal static string[] SentencesOf(VariantSet set) => Sentences[(int)set];

        internal static string[] ClosingsOf(ReportOutcome outcome)
        {
            switch (outcome)
            {
                case ReportOutcome.FirstDiscovery: return FirstDiscoveryClosings;
                case ReportOutcome.Discovery: return DiscoveryClosings;
                default: return NothingNewClosings;
            }
        }

        /// <summary>Display name of a body by its bodyName, or the name itself if the body no longer exists.</summary>
        public static string Name(string bodyName)
        {
            if (string.IsNullOrEmpty(bodyName)) return "";
            if (FlightGlobals.fetch != null && FlightGlobals.Bodies != null)
            {
                foreach (var body in FlightGlobals.Bodies)
                {
                    if (body != null && body.bodyName == bodyName) return body.displayName.LocalizeRemoveGender();
                }
            }
            return bodyName;
        }

        public static string Magnitude(double magnitude) =>
            ReportRules.IsVeryBright(magnitude) ? "very bright" : "magnitude " + Whole(magnitude);

        private static string Whole(double value) =>
            Math.Round(value).ToString("0", CultureInfo.InvariantCulture).Replace("-", "−");

        public static string Header(SurveyReport report)
        {
            var apart = "";
            if (report.DurationSeconds > 0)
            {
                var days = Math.Max(1, Math.Round(report.DurationSeconds / Math.Max(1, KSPUtil.dateTimeFormatter.Day)));
                var unit = days == 1 ? "day" : "days";
                apart = $" {days.ToString("0", CultureInfo.InvariantCulture)} {unit} apart,";
            }
            return $"KSC Observatory, {KSPUtil.PrintDate(report.UT, false)}. " +
                   $"Two exposures of the surroundings of {Name(report.Region)},{apart} " +
                   "compared for anything moving against the background stars.";
        }

        public static IList<string> Lines(SurveyReport report)
        {
            var lines = new List<string>();
            var variants = ReportRules.Choose(report);
            for (var i = 0; i < report.Lines.Count; i++)
                lines.Add(BodyLine(report.Lines[i], variants.Lines[i]));
            if (report.Lines.Count == 0)
            {
                lines.Add($"Nothing new brighter than magnitude {Whole(report.Reach)} in the surroundings of " +
                          $"{Name(report.Region)}: only known objects and background stars.");
            }
            if (report.MoreDetected > 0)
            {
                lines.Add(report.MoreDetected == 1
                    ? "1 more moving object shows up on the exposures, but there was no time to follow it up."
                    : $"{report.MoreDetected} more moving objects show up on the exposures, but there was no time to follow them up.");
            }
            if (report.FaintSignals)
            {
                lines.Add("Faint traces near the limit of the instrument, too weak to tell from noise. " +
                          "Another try, or a better instrument, may settle it.");
            }

            lines.Add(ClosingsOf(report.Outcome)[variants.Closing]);

            if (report.Science > 0 || report.Reputation > 0)
            {
                var parts = new List<string>();
                if (report.Science > 0) parts.Add("+" + report.Science.ToString("0.#", CultureInfo.InvariantCulture) + " science");
                if (report.Reputation > 0) parts.Add("+" + report.Reputation.ToString("0.#", CultureInfo.InvariantCulture) + " reputation");
                lines.Add(string.Join(", ", parts.ToArray()) + ".");
            }
            return lines;
        }

        private static string BodyLine(ReportLine line, LineVariants chosen)
        {
            var parent = Name(line.ParentName);
            if (chosen == null) return $"{Name(line.BodyName)}, a star, in orbit around {parent}.";

            var seen = SentencesOf(chosen.Seen)[chosen.SeenIndex];
            var orbit = SentencesOf(chosen.Orbit)[chosen.OrbitIndex].Replace("{parent}", parent).Replace("{star}", parent);
            return $"{Name(line.BodyName)}, {Magnitude(line.Magnitude.Value)}: {seen} {orbit}";
        }

        /// <summary>Short form for the screen message and the message app.</summary>
        public static string Short(SurveyReport report)
        {
            var sb = new StringBuilder();
            sb.Append("Survey of the surroundings of ").Append(Name(report.Region)).Append(": ");
            if (report.Lines.Count == 0)
            {
                sb.Append("nothing new");
            }
            else
            {
                var names = new List<string>();
                foreach (var line in report.Lines) names.Add(Name(line.BodyName));
                sb.Append("orbit determined for ").Append(string.Join(", ", names.ToArray()));
            }
            sb.Append('.');
            if (report.MoreDetected > 0) sb.Append(" More moving objects await follow-up.");
            if (report.FaintSignals) sb.Append(" Faint traces near the limit.");
            return sb.ToString();
        }
    }
}
