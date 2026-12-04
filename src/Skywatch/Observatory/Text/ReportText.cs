using System.Collections.Generic;
using Skywatch.Core.Observation;
using Skywatch.Core.Presentation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory.Text
{
    /// <summary>
    /// Turns Core's structured reports into text. A report never says more than the stage it reached reveals: surveys
    /// use name, what it orbits and magnitude; observations add the stored profile. Names come from the game's display
    /// names. Every sentence is a localization key (GameData/Skywatch/Localization/en-us.cfg); which sentence is used is
    /// decided by ReportRules, which counts variants 1-5 (three plain, then two lighter ones) in every language.
    /// </summary>
    internal static class ReportText
    {
        private const string KeyFullReportHint = "#LOC_Skywatch_Message_FullReportHint";

        // Sentence sets, in VariantSet order: three plain sentences, then two lighter ones (ReportRules.PlainVariants
        // and KerbalVariants). The orbit and study sets take the orbited body as <<1>>.
        private static readonly string[][] SentenceKeys =
        {
            new[] // SeenNearLimit
            {
                "#LOC_Skywatch_Report_SeenNearLimit_1",
                "#LOC_Skywatch_Report_SeenNearLimit_2",
                "#LOC_Skywatch_Report_SeenNearLimit_3",
                "#LOC_Skywatch_Report_SeenNearLimit_4",
                "#LOC_Skywatch_Report_SeenNearLimit_5",
            },
            new[] // SeenClear
            {
                "#LOC_Skywatch_Report_SeenClear_1",
                "#LOC_Skywatch_Report_SeenClear_2",
                "#LOC_Skywatch_Report_SeenClear_3",
                "#LOC_Skywatch_Report_SeenClear_4",
                "#LOC_Skywatch_Report_SeenClear_5",
            },
            new[] // SeenVeryBright
            {
                "#LOC_Skywatch_Report_SeenVeryBright_1",
                "#LOC_Skywatch_Report_SeenVeryBright_2",
                "#LOC_Skywatch_Report_SeenVeryBright_3",
                "#LOC_Skywatch_Report_SeenVeryBright_4",
                "#LOC_Skywatch_Report_SeenVeryBright_5",
            },
            new[] // OrbitMoon
            {
                "#LOC_Skywatch_Report_OrbitMoon_1",
                "#LOC_Skywatch_Report_OrbitMoon_2",
                "#LOC_Skywatch_Report_OrbitMoon_3",
                "#LOC_Skywatch_Report_OrbitMoon_4",
                "#LOC_Skywatch_Report_OrbitMoon_5",
            },
            new[] // OrbitPlanet
            {
                "#LOC_Skywatch_Report_OrbitPlanet_1",
                "#LOC_Skywatch_Report_OrbitPlanet_2",
                "#LOC_Skywatch_Report_OrbitPlanet_3",
                "#LOC_Skywatch_Report_OrbitPlanet_4",
                "#LOC_Skywatch_Report_OrbitPlanet_5",
            },
            new[] // ObserveNearLimit
            {
                "#LOC_Skywatch_Report_ObserveNearLimit_1",
                "#LOC_Skywatch_Report_ObserveNearLimit_2",
                "#LOC_Skywatch_Report_ObserveNearLimit_3",
                "#LOC_Skywatch_Report_ObserveNearLimit_4",
                "#LOC_Skywatch_Report_ObserveNearLimit_5",
            },
            new[] // ObserveClear
            {
                "#LOC_Skywatch_Report_ObserveClear_1",
                "#LOC_Skywatch_Report_ObserveClear_2",
                "#LOC_Skywatch_Report_ObserveClear_3",
                "#LOC_Skywatch_Report_ObserveClear_4",
                "#LOC_Skywatch_Report_ObserveClear_5",
            },
            new[] // ObserveVeryBright
            {
                "#LOC_Skywatch_Report_ObserveVeryBright_1",
                "#LOC_Skywatch_Report_ObserveVeryBright_2",
                "#LOC_Skywatch_Report_ObserveVeryBright_3",
                "#LOC_Skywatch_Report_ObserveVeryBright_4",
                "#LOC_Skywatch_Report_ObserveVeryBright_5",
            },
            new[] // StudyMoon
            {
                "#LOC_Skywatch_Report_StudyMoon_1",
                "#LOC_Skywatch_Report_StudyMoon_2",
                "#LOC_Skywatch_Report_StudyMoon_3",
                "#LOC_Skywatch_Report_StudyMoon_4",
                "#LOC_Skywatch_Report_StudyMoon_5",
            },
            new[] // StudyPlanet
            {
                "#LOC_Skywatch_Report_StudyPlanet_1",
                "#LOC_Skywatch_Report_StudyPlanet_2",
                "#LOC_Skywatch_Report_StudyPlanet_3",
                "#LOC_Skywatch_Report_StudyPlanet_4",
                "#LOC_Skywatch_Report_StudyPlanet_5",
            },
            new[] // BinaryUnseen
            {
                "#LOC_Skywatch_Report_BinaryUnseen_1",
                "#LOC_Skywatch_Report_BinaryUnseen_2",
                "#LOC_Skywatch_Report_BinaryUnseen_3",
                "#LOC_Skywatch_Report_BinaryUnseen_4",
                "#LOC_Skywatch_Report_BinaryUnseen_5",
            },
            new[] // BinaryKnown: <<1>> = the partners
            {
                "#LOC_Skywatch_Report_BinaryKnown_1",
                "#LOC_Skywatch_Report_BinaryKnown_2",
                "#LOC_Skywatch_Report_BinaryKnown_3",
                "#LOC_Skywatch_Report_BinaryKnown_4",
                "#LOC_Skywatch_Report_BinaryKnown_5",
            },
        };

        private static readonly string[] ObserveClosingKeys =
        {
            "#LOC_Skywatch_Report_ClosingObserve_1",
            "#LOC_Skywatch_Report_ClosingObserve_2",
            "#LOC_Skywatch_Report_ClosingObserve_3",
            "#LOC_Skywatch_Report_ClosingObserve_4",
            "#LOC_Skywatch_Report_ClosingObserve_5",
        };

        private static readonly string[] StudyClosingKeys =
        {
            "#LOC_Skywatch_Report_ClosingStudy_1",
            "#LOC_Skywatch_Report_ClosingStudy_2",
            "#LOC_Skywatch_Report_ClosingStudy_3",
            "#LOC_Skywatch_Report_ClosingStudy_4",
            "#LOC_Skywatch_Report_ClosingStudy_5",
        };

        private static readonly string[] FirstDiscoveryClosingKeys =
        {
            "#LOC_Skywatch_Report_ClosingFirstDiscovery_1",
            "#LOC_Skywatch_Report_ClosingFirstDiscovery_2",
            "#LOC_Skywatch_Report_ClosingFirstDiscovery_3",
            "#LOC_Skywatch_Report_ClosingFirstDiscovery_4",
            "#LOC_Skywatch_Report_ClosingFirstDiscovery_5",
        };

        private static readonly string[] DiscoveryClosingKeys =
        {
            "#LOC_Skywatch_Report_ClosingDiscovery_1",
            "#LOC_Skywatch_Report_ClosingDiscovery_2",
            "#LOC_Skywatch_Report_ClosingDiscovery_3",
            "#LOC_Skywatch_Report_ClosingDiscovery_4",
            "#LOC_Skywatch_Report_ClosingDiscovery_5",
        };

        private static readonly string[] NothingNewClosingKeys =
        {
            "#LOC_Skywatch_Report_ClosingNothingNew_1",
            "#LOC_Skywatch_Report_ClosingNothingNew_2",
            "#LOC_Skywatch_Report_ClosingNothingNew_3",
            "#LOC_Skywatch_Report_ClosingNothingNew_4",
            "#LOC_Skywatch_Report_ClosingNothingNew_5",
        };

        // Headers
        private const string KeyStoppedObserve = "#LOC_Skywatch_Report_StoppedObserve";
        private const string KeyStoppedStudy = "#LOC_Skywatch_Report_StoppedStudy";
        private const string KeyHeaderObserve = "#LOC_Skywatch_Report_HeaderObserve";
        private const string KeyHeaderObserveStar = "#LOC_Skywatch_Report_HeaderObserveStar";
        private const string KeyHeaderObserveMagnitude = "#LOC_Skywatch_Report_HeaderObserveMagnitude";
        private const string KeyHeaderStudy = "#LOC_Skywatch_Report_HeaderStudy";
        private const string KeyHeaderSurroundings = "#LOC_Skywatch_Report_HeaderSurroundings";
        private const string KeyHeaderSurroundingsApart = "#LOC_Skywatch_Report_HeaderSurroundingsApart";
        private const string KeyHeaderSector = "#LOC_Skywatch_Report_HeaderSector";
        private const string KeyHeaderSectorApart = "#LOC_Skywatch_Report_HeaderSectorApart";

        // Lines
        private const string KeyMagVeryBright = "#LOC_Skywatch_Report_MagVeryBright";
        private const string KeyMagValue = "#LOC_Skywatch_Report_MagValue";
        private const string KeyBodyLine = "#LOC_Skywatch_Report_BodyLine";
        private const string KeyBodyLineStar = "#LOC_Skywatch_Report_BodyLineStar";
        private const string KeyBodyLineBinary = "#LOC_Skywatch_Report_BodyLineBinary";
        private const string KeyNothingNewSurroundings = "#LOC_Skywatch_Report_NothingNewSurroundings";
        private const string KeyNothingNewSector = "#LOC_Skywatch_Report_NothingNewSector";
        private const string KeyMoreDetected = "#LOC_Skywatch_Report_MoreDetected";
        private const string KeyFaintSignals = "#LOC_Skywatch_Report_FaintSignals";
        private const string KeyRewardsScience = "#LOC_Skywatch_Report_RewardsScience";
        private const string KeyRewardsReputation = "#LOC_Skywatch_Report_RewardsReputation";
        private const string KeyRewardsBoth = "#LOC_Skywatch_Report_RewardsBoth";
        private const string KeyStudyWouldChart = "#LOC_Skywatch_Report_StudyWouldChart";
        private const string KeyAroundCompanions = "#LOC_Skywatch_Report_AroundCompanions";
        private const string KeyAroundTraces = "#LOC_Skywatch_Report_AroundTraces";
        private const string KeyAroundNone = "#LOC_Skywatch_Report_AroundNone";
        private const string KeyStudyFallback = "#LOC_Skywatch_Report_StudyFallback";
        private const string KeyStudyTargetable = "#LOC_Skywatch_Report_StudyTargetable";
        private const string KeyStudyMissions = "#LOC_Skywatch_Report_StudyMissions";

        // The profile
        private const string KeyClassificationStar = "#LOC_Skywatch_Profile_ClassificationStar";
        private const string KeyClassification = "#LOC_Skywatch_Profile_Classification";
        private const string KeyRocky = "#LOC_Skywatch_Profile_Rocky";
        private const string KeyGaseous = "#LOC_Skywatch_Profile_Gaseous";
        private const string KeyReadingSized = "#LOC_Skywatch_Profile_ReadingSized";
        private const string KeyReadingUnsized = "#LOC_Skywatch_Profile_ReadingUnsized";
        private const string KeyEnvelopeNone = "#LOC_Skywatch_Profile_Envelope_None";
        private const string KeyEnvelopeAtmosphere = "#LOC_Skywatch_Profile_Envelope_Atmosphere";
        private const string KeyEnvelopeOcean = "#LOC_Skywatch_Profile_Envelope_Ocean";
        private const string KeyEnvelopeAtmosphereAndOcean = "#LOC_Skywatch_Profile_Envelope_AtmosphereAndOcean";
        private const string KeyNoSolidSurface = "#LOC_Skywatch_Profile_NoSolidSurface";
        private const string KeyTerrain = "#LOC_Skywatch_Profile_Terrain";
        private const string KeyAtmosphereDetected = "#LOC_Skywatch_Profile_AtmosphereDetected";
        private const string KeyAtmosphereNotDetected = "#LOC_Skywatch_Profile_AtmosphereNotDetected";
        private const string KeyOceanDetected = "#LOC_Skywatch_Profile_OceanDetected";
        private const string KeyOceanNotDetected = "#LOC_Skywatch_Profile_OceanNotDetected";
        private const string KeyHomeWorld = "#LOC_Skywatch_Profile_HomeWorld";

        private static readonly string[] SizeKeys =
        {
            "#LOC_Skywatch_Profile_Size_0",
            "#LOC_Skywatch_Profile_Size_1",
            "#LOC_Skywatch_Profile_Size_2",
            "#LOC_Skywatch_Profile_Size_3",
            "#LOC_Skywatch_Profile_Size_4",
            "#LOC_Skywatch_Profile_Size_5",
            "#LOC_Skywatch_Profile_Size_6",
            "#LOC_Skywatch_Profile_Size_7",
            "#LOC_Skywatch_Profile_Size_8",
            "#LOC_Skywatch_Profile_Size_9",
        };

        // Messages and alarms
        private const string KeyCompleteObserve = "#LOC_Skywatch_Message_CompleteObserve";
        private const string KeyCompleteStudy = "#LOC_Skywatch_Message_CompleteStudy";
        private const string KeyCompleteSurvey = "#LOC_Skywatch_Message_CompleteSurvey";
        private const string KeyCancelledObserve = "#LOC_Skywatch_Message_CancelledObserve";
        private const string KeyCancelledStudy = "#LOC_Skywatch_Message_CancelledStudy";
        private const string KeyCancelledSurvey = "#LOC_Skywatch_Message_CancelledSurvey";
        private const string KeyShortStoppedObserve = "#LOC_Skywatch_Message_StoppedObserve";
        private const string KeyShortStoppedStudy = "#LOC_Skywatch_Message_StoppedStudy";
        private const string KeyShortStudy = "#LOC_Skywatch_Message_StudyComplete";
        private const string KeyShortObserve = "#LOC_Skywatch_Message_ObserveComplete";
        private const string KeyShortObserveStar = "#LOC_Skywatch_Message_ObserveCompleteStar";
        private const string KeyShortObserveProfile = "#LOC_Skywatch_Message_ObserveCompleteProfile";
        private const string KeyShortSurroundingsNothing = "#LOC_Skywatch_Message_SurroundingsNothingNew";
        private const string KeyShortSurroundingsFound = "#LOC_Skywatch_Message_SurroundingsFound";
        private const string KeyShortSectorNothing = "#LOC_Skywatch_Message_SectorNothingNew";
        private const string KeyShortSectorFound = "#LOC_Skywatch_Message_SectorFound";
        private const string KeyShortMore = "#LOC_Skywatch_Message_MoreAwait";
        private const string KeyShortFaint = "#LOC_Skywatch_Message_FaintTraces";
        private const string KeyAlarmTitleObserve = "#LOC_Skywatch_Alarm_TitleObserve";
        private const string KeyAlarmTitleStudy = "#LOC_Skywatch_Alarm_TitleStudy";
        private const string KeyAlarmTitleSurvey = "#LOC_Skywatch_Alarm_TitleSurvey";
        private const string KeyAlarmObserve = "#LOC_Skywatch_Alarm_Observe";
        private const string KeyAlarmStudy = "#LOC_Skywatch_Alarm_Study";
        private const string KeyAlarmSector = "#LOC_Skywatch_Alarm_Sector";
        private const string KeyAlarmSurroundings = "#LOC_Skywatch_Alarm_Surroundings";

        public static string FullReportHint => Loc.Text(KeyFullReportHint);

        /// <summary>A set's sentences as written in the current language (orbit sets keep their &lt;&lt;1&gt;&gt;).</summary>
        internal static string[] SentencesOf(VariantSet set) => Resolve(SentenceKeys[(int)set]);

        internal static string[] ClosingsOfKind(string activityKind) =>
            Resolve(activityKind == ActivityKinds.Study ? StudyClosingKeys : ObserveClosingKeys);

        internal static string[] ClosingsOf(ReportOutcome outcome)
        {
            switch (outcome)
            {
                case ReportOutcome.FirstDiscovery: return Resolve(FirstDiscoveryClosingKeys);
                case ReportOutcome.Discovery: return Resolve(DiscoveryClosingKeys);
                default: return Resolve(NothingNewClosingKeys);
            }
        }

        private static string[] Resolve(string[] keys)
        {
            var texts = new string[keys.Length];
            for (var i = 0; i < keys.Length; i++) texts[i] = Loc.Text(keys[i]);
            return texts;
        }

        /// <summary>The other stars of the pair, written as a list ("A and B"); null if there are none to name.</summary>
        internal static string Partners(string star)
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null) return null;
            var names = new List<string>();
            foreach (var partner in BinaryStars.PartnersOf(scenario.Seen, star)) names.Add(Name(partner));
            return names.Count == 0 ? null : Loc.JoinAnd(names);
        }

        /// <summary>One sentence of a set; the orbited body fills &lt;&lt;1&gt;&gt; of the orbit and study sets.</summary>
        private static string Sentence(VariantSet set, int index, string orbited) =>
            orbited == null ? Loc.Text(SentenceKeys[(int)set][index]) : Loc.Format(SentenceKeys[(int)set][index], orbited);

        public static string CompleteTitle(string kind) =>
            Loc.Text(kind == ActivityKinds.Observe ? KeyCompleteObserve
                : kind == ActivityKinds.Study ? KeyCompleteStudy : KeyCompleteSurvey);

        public static string CancelledMessage(string kind) =>
            Loc.Text(kind == ActivityKinds.Observe ? KeyCancelledObserve
                : kind == ActivityKinds.Study ? KeyCancelledStudy : KeyCancelledSurvey);

        public static string AlarmTitle(string kind) =>
            Loc.Text(kind == ActivityKinds.Observe ? KeyAlarmTitleObserve
                : kind == ActivityKinds.Study ? KeyAlarmTitleStudy : KeyAlarmTitleSurvey);

        public static string AlarmDescription(Activity activity) =>
            activity.Kind == ActivityKinds.Observe ? Loc.Format(KeyAlarmObserve, Name(activity.TargetBody))
            : activity.Kind == ActivityKinds.Study ? Loc.Format(KeyAlarmStudy, Name(activity.TargetBody))
            : activity.Kind == ActivityKinds.SurveySector ? Loc.Format(KeyAlarmSector, activity.Region)
            : Loc.Format(KeyAlarmSurroundings, Name(activity.Region));

        /// <summary>Display name of a body by its bodyName, or the name itself if the body no longer exists.</summary>
        public static string Name(string bodyName)
        {
            if (string.IsNullOrEmpty(bodyName)) return "";
            var body = Find(bodyName);
            return body != null ? body.displayName.LocalizeRemoveGender() : bodyName;
        }

        private static CelestialBody Find(string bodyName)
        {
            if (FlightGlobals.fetch == null || FlightGlobals.Bodies == null) return null;
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && body.bodyName == bodyName) return body;
            }
            return null;
        }

        /// <summary>
        /// The biome as the player reads it in the current language. A report keeps the biome's internal name; a name that
        /// matches no biome of the body (an older report, a pack that changed) is shown as stored.
        /// </summary>
        internal static string TerrainName(string bodyName, string stored)
        {
            var body = Find(bodyName);
            var map = body != null ? body.BiomeMap : null;
            if (map == null || map.Attributes == null) return stored;
            foreach (var attribute in map.Attributes)
            {
                if (attribute != null && attribute.name == stored && !string.IsNullOrEmpty(attribute.displayname))
                    return attribute.displayname.LocalizeRemoveGender();
            }
            return stored;
        }

        public static string Magnitude(double magnitude) =>
            ReportRules.IsVeryBright(magnitude)
                ? Loc.Text(KeyMagVeryBright)
                : Loc.Format(KeyMagValue, ObservatoryText.Number(magnitude));

        /// <summary>Whole game days, at least 1.</summary>
        public static int WholeDays(double seconds) => DurationSplit.WholeDays(seconds, KSPUtil.dateTimeFormatter.Day);

        public static string Days(int days) => Loc.Days(days);

        public static string Degrees(double value) => Loc.Degrees(value);

        public static string Header(ActivityReport report)
        {
            var date = KSPUtil.PrintDate(report.UT, false);
            if (report.Outcome == ReportOutcome.Stopped)
                return Loc.Format(report.Kind == ActivityKinds.Study ? KeyStoppedStudy : KeyStoppedObserve, date,
                    Name(report.TargetBody));
            if (report.Kind == ActivityKinds.Observe)
            {
                var days = Days(WholeDays(report.DurationSeconds));
                if (report.TargetIsStar) return Loc.Format(KeyHeaderObserveStar, date, days, Name(report.TargetBody));
                if (report.Magnitude.HasValue)
                    return Loc.Format(KeyHeaderObserveMagnitude, date, days, Name(report.TargetBody),
                        Magnitude(report.Magnitude.Value));
                return Loc.Format(KeyHeaderObserve, date, days, Name(report.TargetBody));
            }
            if (report.Kind == ActivityKinds.Study)
                return Loc.Format(KeyHeaderStudy, date, Name(report.TargetBody), Days(WholeDays(report.DurationSeconds)));

            var apart = report.DurationSeconds > 0;
            var apartDays = apart ? Days(WholeDays(report.DurationSeconds)) : "";
            var sector = Sector(report);
            if (sector.HasValue)
            {
                var from = Degrees(SectorGrid.Start(sector.Value));
                var to = Degrees(SectorGrid.End(sector.Value));
                return apart
                    ? Loc.Format(KeyHeaderSectorApart, date, Loc.Number(sector.Value), from, to, apartDays)
                    : Loc.Format(KeyHeaderSector, date, Loc.Number(sector.Value), from, to);
            }
            return apart
                ? Loc.Format(KeyHeaderSurroundingsApart, date, Name(report.Region), apartDays)
                : Loc.Format(KeyHeaderSurroundings, date, Name(report.Region));
        }

        /// <summary>The sector of a sector survey report; null for other reports.</summary>
        private static int? Sector(ActivityReport report) =>
            report.Kind == ActivityKinds.SurveySector ? SectorKeys.ParseRegion(report.Region) : null;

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
                var reach = ObservatoryText.Reach(report.Reach);
                lines.Add(sector.HasValue
                    ? Loc.Format(KeyNothingNewSector, reach, Loc.Number(sector.Value))
                    : Loc.Format(KeyNothingNewSurroundings, reach, Name(report.Region)));
            }
            if (report.MoreDetected > 0)
                lines.Add(Loc.Format(KeyMoreDetected, report.MoreDetected.ToString()));
            if (report.FaintSignals) lines.Add(Loc.Text(KeyFaintSignals));

            lines.Add(ClosingsOf(report.Outcome)[variants.Closing]);
            AddRewards(report, lines);
            return lines;
        }

        private static void AddRewards(ActivityReport report, List<string> lines)
        {
            var science = report.Science > 0;
            var reputation = report.Reputation > 0;
            if (science && reputation)
                lines.Add(Loc.Format(KeyRewardsBoth, Loc.Number(report.Science, "0.#"), Loc.Number(report.Reputation, "0.#")));
            else if (science) lines.Add(Loc.Format(KeyRewardsScience, Loc.Number(report.Science, "0.#")));
            else if (reputation) lines.Add(Loc.Format(KeyRewardsReputation, Loc.Number(report.Reputation, "0.#")));
        }

        private static IList<string> ObserveLines(ActivityReport report)
        {
            var chosen = ReportRules.ChooseForBody(report);
            var lines = new List<string> { Sentence(chosen.Set.Value, chosen.Index, null) };
            if (report.Profile != null) lines.AddRange(ProfileLines(report.Profile, report.TargetBody));
            var around = AroundIt(report.Companions);
            if (around != null) lines.Add(around);
            lines.Add(Loc.Text(KeyStudyWouldChart));
            lines.Add(ClosingsOfKind(ActivityKinds.Observe)[chosen.Closing]);
            AddRewards(report, lines);
            return lines;
        }

        /// <summary>What an observation saw around the body; null in reports saved before sky sectors.</summary>
        public static string AroundIt(CompanionSign sign)
        {
            switch (sign)
            {
                case CompanionSign.Companions: return Loc.Text(KeyAroundCompanions);
                case CompanionSign.Traces: return Loc.Text(KeyAroundTraces);
                case CompanionSign.None: return Loc.Text(KeyAroundNone);
                default: return null;
            }
        }

        private static IList<string> StudyLines(ActivityReport report)
        {
            var chosen = ReportRules.ChooseForBody(report);
            var parent = Name(report.TargetParent);
            var fixedBy = chosen.Set.HasValue
                ? Sentence(chosen.Set.Value, chosen.Index, parent)
                : Loc.Format(KeyStudyFallback, parent);
            var lines = new List<string> { fixedBy, Loc.Format(KeyStudyTargetable, Name(report.TargetBody)) };
            if (report.AnnouncesMissions) lines.Add(Loc.Format(KeyStudyMissions, Name(report.TargetBody)));
            lines.Add(ClosingsOfKind(ActivityKinds.Study)[chosen.Closing]);
            AddRewards(report, lines);
            return lines;
        }

        /// <summary>The profile as fixed lines; the window uses the same wording as the report.</summary>
        public static List<string> ProfileLines(BodyProfile profile, string bodyName)
        {
            var lines = new List<string>();
            if (profile.IsStar)
            {
                lines.Add(Loc.Text(KeyClassificationStar));
                return lines;
            }
            lines.Add(Loc.Format(KeyClassification, profile.Code, Reading(profile)));
            if (!profile.HasSolidSurface) lines.Add(Loc.Text(KeyNoSolidSurface));
            else if (profile.Terrain != null)
                lines.Add(Loc.Format(KeyTerrain, TerrainName(bodyName, profile.Terrain.Name),
                    Loc.Number(profile.Terrain.SharePercent)));
            lines.Add(Loc.Text(profile.Atmosphere ? KeyAtmosphereDetected : KeyAtmosphereNotDetected) + " " +
                      Loc.Text(profile.Ocean ? KeyOceanDetected : KeyOceanNotDetected));
            return lines;
        }

        /// <summary>The plain-language reading of the code: "rocky, about a quarter the radius of Kerbin, no atmosphere".</summary>
        private static string Reading(BodyProfile profile)
        {
            var type = Loc.Text(profile.HasSolidSurface ? KeyRocky : KeyGaseous);
            string envelope;
            switch (profile.Envelope)
            {
                case ProfileEnvelope.Atmosphere: envelope = Loc.Text(KeyEnvelopeAtmosphere); break;
                case ProfileEnvelope.Ocean: envelope = Loc.Text(KeyEnvelopeOcean); break;
                case ProfileEnvelope.AtmosphereAndOcean: envelope = Loc.Text(KeyEnvelopeAtmosphereAndOcean); break;
                default: envelope = Loc.Text(KeyEnvelopeNone); break;
            }
            if (!profile.SizeDigit.HasValue) return Loc.Format(KeyReadingUnsized, type, envelope);
            var size = Loc.Format(SizeKeys[profile.SizeDigit.Value], HomeName());
            return Loc.Format(KeyReadingSized, type, size, envelope);
        }

        private static string HomeName()
        {
            var home = FlightGlobals.fetch != null ? FlightGlobals.GetHomeBody() : null;
            return home != null ? home.displayName.LocalizeRemoveGender() : Loc.Text(KeyHomeWorld);
        }

        private static string BodyLine(ReportLine line, LineVariants chosen)
        {
            var parent = Name(line.ParentName);
            if (chosen == null) return Loc.Format(KeyBodyLineStar, Name(line.BodyName), parent);
            if (chosen.IsBinary)
            {
                // A star of a pair: "<Name>, a star: <variant>". Only the known sign names the partners, and by then
                // they are all visible; an unseen one never names, counts or places an unknown star.
                var others = line.Binary == BinarySign.Known ? Partners(line.BodyName) : null;
                return Loc.Format(KeyBodyLineBinary, Name(line.BodyName), Sentence(chosen.Seen, chosen.SeenIndex, others));
            }

            // The first sentence says what was seen, the second what it orbits: together they continue the frame.
            return Loc.Format(KeyBodyLine, Name(line.BodyName), Magnitude(line.Magnitude.Value),
                Sentence(chosen.Seen, chosen.SeenIndex, null), Sentence(chosen.Orbit, chosen.OrbitIndex, parent));
        }

        /// <summary>Short form for the screen message and the message app.</summary>
        public static string Short(ActivityReport report)
        {
            var target = Name(report.TargetBody);
            if (report.Outcome == ReportOutcome.Stopped)
                return Loc.Format(report.Kind == ActivityKinds.Study ? KeyShortStoppedStudy : KeyShortStoppedObserve, target);
            if (report.Kind == ActivityKinds.Study) return Loc.Format(KeyShortStudy, target);
            if (report.Kind == ActivityKinds.Observe)
            {
                var profile = report.Profile;
                if (profile == null) return Loc.Format(KeyShortObserve, target);
                if (profile.IsStar) return Loc.Format(KeyShortObserveStar, target);
                return Loc.Format(KeyShortObserveProfile, target, profile.Code, Reading(profile));
            }

            var surveyed = Sector(report);
            string text;
            if (report.Lines.Count == 0)
            {
                text = surveyed.HasValue
                    ? Loc.Format(KeyShortSectorNothing, Loc.Number(surveyed.Value))
                    : Loc.Format(KeyShortSurroundingsNothing, Name(report.Region));
            }
            else
            {
                var names = new List<string>();
                foreach (var line in report.Lines) names.Add(Name(line.BodyName));
                var list = Loc.Join(names);
                text = surveyed.HasValue
                    ? Loc.Format(KeyShortSectorFound, Loc.Number(surveyed.Value), list)
                    : Loc.Format(KeyShortSurroundingsFound, Name(report.Region), list);
            }
            if (report.MoreDetected > 0) text += " " + Loc.Text(KeyShortMore);
            if (report.FaintSignals) text += " " + Loc.Text(KeyShortFaint);
            return text;
        }
    }
}
