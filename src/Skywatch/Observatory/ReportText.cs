using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Turns Core's structured reports into text. A report never says more than the stage it reached reveals: surveys
    /// use name, what it orbits and magnitude; observations add the stored profile. Names come from the game's display
    /// names; every string here is player-facing and kept in one place for later localization. Which sentence is used is
    /// decided by ReportRules.
    /// </summary>
    internal static class ReportText
    {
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
            new[] // ObserveNearLimit
            {
                "At the very edge of the instrument's reach, only hundreds of stacked frames brought out its light.",
                "Faint and stubborn: every clear night went into it, and the readings slowly added up.",
                "Barely within reach, it took long exposures and patience to split its light into a spectrum.",
                "The night crew stacked so many frames that the computer room had to be aired out twice.",
                "So faint that the night crew started naming the noise, but the signal won in the end.",
            },
            new[] // ObserveClear
            {
                "Night after night its light was measured, filtered and split into a spectrum.",
                "A steady target: long exposures through every filter the Observatory has.",
                "Its brightness was tracked as it turned, and its light split into a spectrum.",
                "A cooperative target, which the night crew took as a personal favour.",
                "Clear nights, a steady target and fresh coffee: the readings practically took themselves.",
            },
            new[] // ObserveVeryBright
            {
                "Bright enough for short exposures: the notebooks filled up quickly.",
                "So bright that filters had to be stacked to keep it from swamping the camera.",
                "A bright, easy target: its disc, its light and its spectrum, all on record.",
                "Bright enough that the night crew wore sunglasses, mostly for effect.",
                "Easy work: the hardest part was deciding who got to look through the eyepiece.",
            },
            new[] // StudyMoon
            {
                "Positions taken over many nights pin its orbit around {parent} closely enough to plan an encounter.",
                "Its path around {parent} is now charted closely enough for navigation.",
                "Timing its passages in front of and behind {parent} fixed its orbit for flight planning.",
                "Its orbit around {parent} is charted, and the flight planners have finally stopped guessing.",
                "Charted around {parent} to the satisfaction of the navigators, which nobody thought possible.",
            },
            new[] // StudyPlanet
            {
                "Positions taken over many nights pin its orbit around {star} closely enough to plan a transfer.",
                "Its path around {star} is now charted closely enough for navigation.",
                "Measured against the background stars night after night, its orbit around {star} is fixed for flight planning.",
                "Its orbit around {star} is charted; the navigators have moved on to arguing about transfer windows.",
                "Charted around {star}, and the first transfer plans are already on someone's desk.",
            },
        };

        private static readonly string[] ObserveClosingLines =
        {
            "From a point of light to a world with a description.",
            "One more entry in the catalog with something written under it.",
            "Enough to tell what kind of place it is. Not yet enough to fly there.",
            "The flight planners have already pinned the classification to the wall.",
            "Someone at the Astronaut Complex has started a list of things to pack.",
        };

        private static readonly string[] StudyClosingLines =
        {
            "Fully charted. The rest is up to the engineers.",
            "The Observatory has done its part: the next look will be from much closer.",
            "From a moving point to a destination.",
            "The Observatory staff signed the chart and went to bed.",
            "Somebody at Mission Control has already started picking a landing site.",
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

        internal static string[] ClosingsOfKind(string activityKind) =>
            activityKind == ActivityKinds.Study ? StudyClosingLines : ObserveClosingLines;

        public static string CompleteTitle(string kind) =>
            kind == ActivityKinds.Observe ? "Observation complete"
            : kind == ActivityKinds.Study ? "Study complete" : "Survey complete";

        public static string CancelledMessage(string kind) =>
            kind == ActivityKinds.Observe ? "Observation cancelled."
            : kind == ActivityKinds.Study ? "Study cancelled." : "Survey cancelled.";

        public static string AlarmTitle(string kind) =>
            kind == ActivityKinds.Observe ? "Skywatch: observation ends"
            : kind == ActivityKinds.Study ? "Skywatch: study ends" : "Skywatch: survey ends";

        public static string AlarmDescription(Activity activity) =>
            activity.Kind == ActivityKinds.Observe ? "Observation of " + Name(activity.TargetBody) + "."
            : activity.Kind == ActivityKinds.Study ? "Study of " + Name(activity.TargetBody) + "."
            : activity.Kind == ActivityKinds.SurveySector ? "Survey of sector " + activity.Region + " of the sky."
            : "Survey of the surroundings of " + Name(activity.Region) + ".";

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
            ReportRules.IsVeryBright(magnitude) ? "very bright" : "magnitude " + TwoDecimals(magnitude);

        private static string TwoDecimals(double value) =>
            value.ToString("0.00", CultureInfo.InvariantCulture).Replace("-", "−");

        /// <summary>Whole game days, at least 1.</summary>
        public static int WholeDays(double seconds) =>
            (int)Math.Max(1, Math.Round(seconds / Math.Max(1, KSPUtil.dateTimeFormatter.Day)));

        public static string Days(int days) =>
            days.ToString(CultureInfo.InvariantCulture) + (days == 1 ? " day" : " days");

        public static string Header(ActivityReport report)
        {
            if (report.Outcome == ReportOutcome.Stopped)
            {
                var what = report.Kind == ActivityKinds.Study ? "study" : "observation";
                return $"{KSPUtil.PrintDate(report.UT, false)}: the {what} of {Name(report.TargetBody)} was stopped: " +
                       "it was already charted by other means.";
            }
            if (report.Kind == ActivityKinds.Observe)
            {
                var seen = report.TargetIsStar ? ", a star"
                    : report.Magnitude.HasValue ? ", " + Magnitude(report.Magnitude.Value) : "";
                return $"KSC Observatory, {KSPUtil.PrintDate(report.UT, false)}. " +
                       $"{Days(WholeDays(report.DurationSeconds))} of observation of {Name(report.TargetBody)}{seen}.";
            }
            if (report.Kind == ActivityKinds.Study)
            {
                return $"KSC Observatory, {KSPUtil.PrintDate(report.UT, false)}. " +
                       $"Study of {Name(report.TargetBody)}: {Days(WholeDays(report.DurationSeconds))} of positions and timings.";
            }

            var apart = "";
            if (report.DurationSeconds > 0) apart = $" {Days(WholeDays(report.DurationSeconds))} apart,";
            var exposed = "the surroundings of " + Name(report.Region);
            var sector = Sector(report);
            if (sector.HasValue)
            {
                exposed = $"sector {sector.Value} of the sky (longitude {Degrees(SectorGrid.Start(sector.Value))} to " +
                       $"{Degrees(SectorGrid.End(sector.Value))})";
            }
            return $"KSC Observatory, {KSPUtil.PrintDate(report.UT, false)}. " +
                   $"Two exposures of {exposed},{apart} " +
                   "compared for anything moving against the background stars.";
        }

        /// <summary>The sector of a sector survey report; null for other reports.</summary>
        private static int? Sector(ActivityReport report) =>
            report.Kind == ActivityKinds.SurveySector ? SectorKeys.ParseRegion(report.Region) : null;

        public static string Degrees(double value) => value.ToString("0", CultureInfo.InvariantCulture) + "°";

        public static IList<string> Lines(ActivityReport report)
        {
            if (report.Outcome == ReportOutcome.Stopped) return new List<string>();
            if (report.Kind == ActivityKinds.Observe) return ObserveLines(report);
            if (report.Kind == ActivityKinds.Study) return StudyLines(report);

            var lines = new List<string>();
            var variants = ReportRules.Choose(report);
            for (var i = 0; i < report.Lines.Count; i++)
                lines.Add(BodyLine(report.Lines[i], variants.Lines[i]));
            if (report.Lines.Count == 0)
            {
                var sector = Sector(report);
                var where = sector.HasValue ? "sector " + sector.Value : "the surroundings of " + Name(report.Region);
                lines.Add($"Nothing new brighter than magnitude {ObservatoryText.Reach(report.Reach)} in {where}: " +
                          "only known objects and background stars.");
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
            AddRewards(report, lines);
            return lines;
        }

        private static void AddRewards(ActivityReport report, List<string> lines)
        {
            if (!(report.Science > 0 || report.Reputation > 0)) return;
            var parts = new List<string>();
            if (report.Science > 0) parts.Add("+" + report.Science.ToString("0.#", CultureInfo.InvariantCulture) + " science");
            if (report.Reputation > 0) parts.Add("+" + report.Reputation.ToString("0.#", CultureInfo.InvariantCulture) + " reputation");
            lines.Add(string.Join(", ", parts.ToArray()) + ".");
        }

        private static IList<string> ObserveLines(ActivityReport report)
        {
            var chosen = ReportRules.ChooseForBody(report);
            var lines = new List<string> { SentencesOf(chosen.Set.Value)[chosen.Index] };
            if (report.Profile != null) lines.AddRange(ProfileLines(report.Profile, "Classification"));
            var around = AroundIt(report.Companions);
            if (around != null) lines.Add(around);
            lines.Add("A study would chart it closely enough to plan a flight there.");
            lines.Add(ObserveClosingLines[chosen.Closing]);
            AddRewards(report, lines);
            return lines;
        }

        /// <summary>What an observation saw around the body; null in reports saved before sky sectors.</summary>
        public static string AroundIt(CompanionSign sign)
        {
            switch (sign)
            {
                case CompanionSign.Companions:
                    return "Around it: faint companions that follow it across the exposures. It may not travel alone.";
                case CompanionSign.Traces:
                    return "Around it: something at the edge of the noise, too faint to tell.";
                case CompanionSign.None:
                    return "Around it: only background stars, as far as this instrument can tell.";
                default:
                    return null;
            }
        }

        private static IList<string> StudyLines(ActivityReport report)
        {
            var chosen = ReportRules.ChooseForBody(report);
            var parent = Name(report.TargetParent);
            var fixedBy = chosen.Set.HasValue
                ? SentencesOf(chosen.Set.Value)[chosen.Index].Replace("{parent}", parent).Replace("{star}", parent)
                : $"Its motion around {parent} is now charted closely enough for navigation.";
            var lines = new List<string>
            {
                fixedBy,
                $"{Name(report.TargetBody)} can now be targeted, and vessels can be sent there.",
            };
            if (report.AnnouncesMissions)
                lines.Add($"Mission Control can now plan missions to {Name(report.TargetBody)}.");
            lines.Add(StudyClosingLines[chosen.Closing]);
            AddRewards(report, lines);
            return lines;
        }

        /// <summary>The profile as fixed lines; the window uses the same wording as the report.</summary>
        public static List<string> ProfileLines(BodyProfile profile, string classificationLabel)
        {
            var lines = new List<string>();
            if (profile.IsStar)
            {
                lines.Add(classificationLabel + ": a star.");
                return lines;
            }
            lines.Add($"{classificationLabel}: {profile.Code}: {profile.Translation(HomeName())}.");
            if (!profile.HasSolidSurface) lines.Add("No solid surface observed.");
            else if (profile.Terrain != null)
                lines.Add($"Prominent terrain: {profile.Terrain.Name}, about {profile.Terrain.SharePercent}% of the surface.");
            lines.Add($"Atmosphere: {Detected(profile.Atmosphere)}. Ocean: {Detected(profile.Ocean)}.");
            return lines;
        }

        private static string Detected(bool value) => value ? "detected" : "not detected";

        private static string HomeName()
        {
            var home = FlightGlobals.fetch != null ? FlightGlobals.GetHomeBody() : null;
            return home != null ? home.displayName.LocalizeRemoveGender() : "the home world";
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
        public static string Short(ActivityReport report)
        {
            var target = Name(report.TargetBody);
            if (report.Outcome == ReportOutcome.Stopped)
                return (report.Kind == ActivityKinds.Study ? "Study" : "Observation") + $" of {target} stopped.";
            if (report.Kind == ActivityKinds.Study) return $"Study of {target} complete: it can now be targeted.";
            if (report.Kind == ActivityKinds.Observe)
            {
                var profile = report.Profile;
                var found = profile == null ? "" : profile.IsStar ? ": a star"
                    : $": {profile.Code}, {profile.Translation(HomeName())}";
                return $"Observation of {target} complete{found}.";
            }

            var sb = new StringBuilder();
            var surveyed = Sector(report);
            if (surveyed.HasValue) sb.Append("Survey of sector ").Append(surveyed.Value).Append(": ");
            else sb.Append("Survey of the surroundings of ").Append(Name(report.Region)).Append(": ");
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
