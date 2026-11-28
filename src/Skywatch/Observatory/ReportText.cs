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
    /// player-facing and kept in one place for later localization.
    /// </summary>
    internal static class ReportText
    {
        public const string CompleteTitle = "Survey complete";
        public const string CancelledMessage = "Survey cancelled.";
        public const string FullReportHint = "Full report in the Observatory.";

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

        public static string Magnitude(double? magnitude)
        {
            if (!magnitude.HasValue) return "a star";
            if (magnitude.Value < -5) return "very bright";
            return "magnitude " + Math.Round(magnitude.Value).ToString("0", CultureInfo.InvariantCulture).Replace("-", "−");
        }

        public static string Header(SurveyReport report)
        {
            var head = $"Surroundings of {Name(report.Region)}, {KSPUtil.PrintDate(report.UT, false)}. ";
            if (report.DurationSeconds <= 0) return head + "Two exposures, KSC Observatory.";
            var days = Math.Max(1, Math.Round(report.DurationSeconds / Math.Max(1, KSPUtil.dateTimeFormatter.Day)));
            var unit = days == 1 ? "day" : "days";
            return head + $"Two exposures {days.ToString("0", CultureInfo.InvariantCulture)} {unit} apart, KSC Observatory.";
        }

        public static IList<string> Lines(SurveyReport report)
        {
            var lines = new List<string>();
            foreach (var line in report.Lines)
                lines.Add($"Orbit determined: {Name(line.BodyName)}, {Magnitude(line.Magnitude)}, orbiting {Name(line.ParentName)}.");
            if (report.Lines.Count == 0)
            {
                lines.Add($"Nothing new brighter than magnitude {report.Reach.ToString("0", CultureInfo.InvariantCulture)} " +
                          $"in the surroundings of {Name(report.Region)}.");
            }
            if (report.MoreDetected > 0)
            {
                lines.Add(report.MoreDetected == 1
                    ? "1 more object was detected but there was no time to confirm it."
                    : $"{report.MoreDetected} more objects were detected but there was no time to confirm them.");
            }
            if (report.FaintSignals) lines.Add("Faint signals near the limit of detection.");

            switch (report.Outcome)
            {
                case ReportOutcome.FirstDiscovery:
                    lines.Add("The first orbit determined by the Observatory: there is more out there than anyone charted.");
                    break;
                case ReportOutcome.Discovery:
                    lines.Add("Another moving object pinned to an orbit.");
                    break;
                default:
                    lines.Add("The search goes on.");
                    break;
            }

            if (report.Science > 0 || report.Reputation > 0)
            {
                var parts = new List<string>();
                if (report.Science > 0) parts.Add("+" + report.Science.ToString("0.#", CultureInfo.InvariantCulture) + " science");
                if (report.Reputation > 0) parts.Add("+" + report.Reputation.ToString("0.#", CultureInfo.InvariantCulture) + " reputation");
                lines.Add(string.Join(", ", parts.ToArray()) + ".");
            }
            return lines;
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
            if (report.MoreDetected > 0) sb.Append(" More objects were detected.");
            if (report.FaintSignals) sb.Append(" Faint signals near the limit.");
            return sb.ToString();
        }
    }
}
