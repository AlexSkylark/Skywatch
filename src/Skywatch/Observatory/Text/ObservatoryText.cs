using System.Collections.Generic;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Levels;
using Skywatch.Core.Observation;
using Skywatch.Core.Presentation;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory.Text
{
    /// <summary>
    /// Every player-facing text of the Observatory window, the building and the upgrade. Each text is a localization key
    /// (GameData/Skywatch/Localization/en-us.cfg), written whole as a constant so a search for the key finds its use.
    /// Core decides what is said (values and choices); the sentences are built here from templates, so a translation can
    /// move every part. Plain texts are cached by <see cref="Loc"/>; templates are resolved when the window refreshes.
    /// </summary>
    internal static class ObservatoryText
    {
        // The ResearchBodies conflict dialog (Bootstrap)
        private const string KeyDisabledTitle = "#LOC_Skywatch_Dialog_DisabledTitle";
        private const string KeyDisabledText = "#LOC_Skywatch_Dialog_DisabledText";
        private const string KeyDialogOk = "#LOC_Skywatch_Dialog_Ok";
        public static string DisabledTitle => Loc.Text(KeyDisabledTitle);
        public static string DisabledText => Loc.Text(KeyDisabledText);
        public static string DialogOk => Loc.Text(KeyDialogOk);

        // Window
        private const string KeyWindowTitle = "#LOC_Skywatch_Window_Title";
        private const string KeyClose = "#LOC_Skywatch_Window_Close";
        private const string KeyNoBodiesKnown = "#LOC_Skywatch_Window_NoBodiesKnown";
        private const string KeyDiscoveryOff = "#LOC_Skywatch_Window_DiscoveryOff";
        private const string KeySelectHint = "#LOC_Skywatch_Window_SelectHint";
        private const string KeyHomeTag = "#LOC_Skywatch_Window_HomeTag";
        private const string KeyLegend = "#LOC_Skywatch_Window_Legend";
        private const string KeyCancel = "#LOC_Skywatch_Window_Cancel";
        private const string KeySeparator = "#LOC_Skywatch_Format_Separator";
        private const string KeyOpposition = "#LOC_Skywatch_Window_Opposition";
        private const string KeyNeverSurveyedShort = "#LOC_Skywatch_Window_NeverSurveyedShort";
        private const string KeyFaintCompanionsShort = "#LOC_Skywatch_Window_FaintCompanionsShort";
        private const string KeySurroundingsCaption = "#LOC_Skywatch_Window_SurroundingsCaption";
        private const string KeyNoMoreCompanions = "#LOC_Skywatch_Window_NoMoreCompanions";
        private const string KeySectorHint = "#LOC_Skywatch_Window_SectorHint";
        private const string KeyEyepieceCaption = "#LOC_Skywatch_Window_EyepieceCaption";
        private const string KeySurveySurroundingsShort = "#LOC_Skywatch_Window_SurveySurroundingsShort";
        private const string KeyProfileLater = "#LOC_Skywatch_Window_ProfileLater";
        private const string KeyLevel = "#LOC_Skywatch_Window_Level";
        private const string KeyStats = "#LOC_Skywatch_Window_Stats";
        private const string KeyObservationLog = "#LOC_Skywatch_Window_ObservationLog";
        private const string KeyNoReports = "#LOC_Skywatch_Window_NoReports";
        private const string KeyHowItWorks = "#LOC_Skywatch_Window_HowItWorks";
        private const string KeyRunningObserve = "#LOC_Skywatch_Window_RunningObserve";
        private const string KeyRunningStudy = "#LOC_Skywatch_Window_RunningStudy";
        private const string KeyRunningSector = "#LOC_Skywatch_Window_RunningSector";
        private const string KeyRunningSurroundings = "#LOC_Skywatch_Window_RunningSurroundings";
        private const string KeyRunningRest = "#LOC_Skywatch_Window_RunningRest";
        private const string KeyDurationDays = "#LOC_Skywatch_Format_DurationDays";
        private const string KeyDurationHours = "#LOC_Skywatch_Format_DurationHours";
        private const string KeyDurationDaysHours = "#LOC_Skywatch_Format_DurationDaysHours";
        private const string KeyPercent = "#LOC_Skywatch_Format_Percent";
        private const string KeyFundsThen = "#LOC_Skywatch_Format_FundsThen";
        private const string KeyMagVeryBright = "#LOC_Skywatch_Details_MagVeryBright";
        private const string KeyMagShort = "#LOC_Skywatch_Window_MagShort";

        private static readonly string[] LegendKeys =
        {
            "#LOC_Skywatch_Window_Legend_1",
            "#LOC_Skywatch_Window_Legend_2",
            "#LOC_Skywatch_Window_Legend_3",
            "#LOC_Skywatch_Window_Legend_4",
        };

        private static readonly string[] HowItWorksKeys =
        {
            "#LOC_Skywatch_Window_How_1",
            "#LOC_Skywatch_Window_How_2",
            "#LOC_Skywatch_Window_How_3",
            "#LOC_Skywatch_Window_How_4",
            "#LOC_Skywatch_Window_How_5",
            "#LOC_Skywatch_Window_How_6",
        };

        public static string WindowTitle => Loc.Text(KeyWindowTitle);
        public static string Close => Loc.Text(KeyClose);
        public static string NoBodiesKnown => Loc.Text(KeyNoBodiesKnown);
        public static string DiscoveryOff => Loc.Text(KeyDiscoveryOff);
        public static string SelectHint => Loc.Text(KeySelectHint);
        public static string HomeTag => Loc.Text(KeyHomeTag);
        public static string Legend => Loc.Text(KeyLegend);
        public static string Cancel => Loc.Text(KeyCancel);
        public static string Opposition => Loc.Text(KeyOpposition);
        public static string NeverSurveyedShort => Loc.Text(KeyNeverSurveyedShort);

        /// <summary>The joiner of short pieces on one line ("a · b"), with its spaces.</summary>
        public static string Separator => Loc.Spaced(KeySeparator);

        public static string FaintCompanionsShort => Loc.Text(KeyFaintCompanionsShort);
        public static string SurroundingsCaption => Loc.Text(KeySurroundingsCaption);
        public static string NoMoreCompanions => Loc.Text(KeyNoMoreCompanions);
        public static string SectorHint => Loc.Text(KeySectorHint);
        public static string EyepieceCaption => Loc.Text(KeyEyepieceCaption);
        public static string SurveySurroundingsShort => Loc.Text(KeySurveySurroundingsShort);
        public static string ProfileLater => Loc.Text(KeyProfileLater);
        public static string ObservationLog => Loc.Text(KeyObservationLog);
        public static string NoReports => Loc.Text(KeyNoReports);
        public static string HowItWorks => Loc.Text(KeyHowItWorks);

        /// <summary>The legend of the classification code, one line each.</summary>
        public static IList<string> LegendLines()
        {
            var lines = new List<string>(LegendKeys.Length);
            foreach (var key in LegendKeys) lines.Add(Loc.Text(key));
            return lines;
        }

        /// <summary>The "How it works" lines; the home world's name is the parameter of each.</summary>
        public static IList<string> HowItWorksLines(string homeWorld)
        {
            var lines = new List<string>(HowItWorksKeys.Length);
            foreach (var key in HowItWorksKeys) lines.Add(Loc.Format(key, homeWorld));
            return lines;
        }

        public static string Level(int level) => Loc.Format(KeyLevel, Loc.Number(level));

        public static string Stats(double reach, double speed, int capacity) =>
            Loc.Format(KeyStats, Reach(reach), Percent(speed), Loc.Number(capacity));

        /// <summary>"2 d", "2 d 4 h" or "5 h" on the game's calendar.</summary>
        public static string ShortDuration(double seconds)
        {
            var split = DurationSplit.Split(seconds, KSPUtil.dateTimeFormatter.Day, KSPUtil.dateTimeFormatter.Hour);
            if (split.Days == 0) return Loc.Format(KeyDurationHours, split.Hours.ToString());
            return split.Hours == 0
                ? Loc.Format(KeyDurationDays, split.Days.ToString())
                : Loc.Format(KeyDurationDaysHours, split.Days.ToString(), split.Hours.ToString());
        }

        /// <summary>The short price of an activity: "1,500 · 2 d", or only the duration when it is free.</summary>
        public static string ShortCost(double cost, double seconds) =>
            (cost > 0 ? FundsAmount(cost) + Separator : "") + ShortDuration(seconds);

        public static string WithCost(string label, string cost) => cost == null ? label : label + Separator + cost;

        // The details of a body
        private const string KeyStar = "#LOC_Skywatch_Details_Role_Star";
        private const string KeyPlanet = "#LOC_Skywatch_Details_Role_Planet";
        private const string KeyMoon = "#LOC_Skywatch_Details_Role_Moon";
        private const string KeyTypeOrbits = "#LOC_Skywatch_Details_TypeOrbits";
        private const string KeyTypeSector = "#LOC_Skywatch_Details_TypeSector";
        private const string KeyTypeOrbitsSector = "#LOC_Skywatch_Details_TypeOrbitsSector";
        private const string KeyObserve = "#LOC_Skywatch_Details_Observe";
        private const string KeyStudy = "#LOC_Skywatch_Details_Study";
        private const string KeyObserveButton = "#LOC_Skywatch_Details_ObserveButton";
        private const string KeyStudyButton = "#LOC_Skywatch_Details_StudyButton";
        private const string KeyObserveParentFirst = "#LOC_Skywatch_Details_ObserveParentFirst";
        private const string KeyStudyParentFirst = "#LOC_Skywatch_Details_StudyParentFirst";
        private const string KeyNoGame = "#LOC_Skywatch_Details_NoGame";
        private const string KeyUnavailable = "#LOC_Skywatch_Details_Unavailable";
        private const string KeyBusy = "#LOC_Skywatch_Details_Busy";
        private const string KeyNotEnoughFunds = "#LOC_Skywatch_Details_NotEnoughFunds";
        private const string KeySectorsOpenAt = "#LOC_Skywatch_Details_SectorsOpenAt";
        private const string KeySurveyButton = "#LOC_Skywatch_Details_SurveyButton";
        private const string KeyTooFaint = "#LOC_Skywatch_Details_TooFaint";
        private const string KeyOutOfReach = "#LOC_Skywatch_Details_OutOfReach";
        private const string KeyComesWithinReach = "#LOC_Skywatch_Details_ComesWithinReach";
        private const string KeyBeyondReach = "#LOC_Skywatch_Details_BeyondReach";
        private const string KeyMagNow = "#LOC_Skywatch_Details_MagNow";
        private const string KeyMagNearBrightest = "#LOC_Skywatch_Details_MagNearBrightest";
        private const string KeyMagBest = "#LOC_Skywatch_Details_MagBest";
        private const string KeyCompanionsLine = "#LOC_Skywatch_Details_CompanionsLine";
        private const string KeyNoCompanions = "#LOC_Skywatch_Details_NoCompanions";
        private const string KeyCompanionTraces = "#LOC_Skywatch_Details_CompanionTraces";
        private const string KeyBinaryUnseen = "#LOC_Skywatch_Details_BinaryUnseen";
        private const string KeyBinaryKnown = "#LOC_Skywatch_Details_BinaryKnown";
        private const string KeySurveyItsSector = "#LOC_Skywatch_Details_SurveyItsSector";

        public static string Star => Loc.Text(KeyStar);
        public static string Busy => Loc.Text(KeyBusy);
        public static string NoGame => Loc.Text(KeyNoGame);
        public static string Unavailable => Loc.Text(KeyUnavailable);
        public static string NotEnoughFunds => Loc.Text(KeyNotEnoughFunds);
        public static string CompanionsLine => Loc.Text(KeyCompanionsLine);
        public static string NoCompanions => Loc.Text(KeyNoCompanions);
        public static string CompanionTraces => Loc.Text(KeyCompanionTraces);

        /// <summary>A star of a pair whose partner is still unknown: it swings around an unseen point.</summary>
        public static string BinaryUnseen => Loc.Text(KeyBinaryUnseen);

        /// <summary>A star of a pair whose partners are known; <paramref name="others"/> is their list.</summary>
        public static string BinaryKnown(string others) => Loc.Format(KeyBinaryKnown, others);
        public static string SurveyItsSector => Loc.Text(KeySurveyItsSector);
        public static string SectorsOpenAt(int level) => Loc.Format(KeySectorsOpenAt, Loc.Number(level));

        public static string ActionVerb(Core.Activities.BodyAction action) =>
            Loc.Text(action == Core.Activities.BodyAction.Observe ? KeyObserve : KeyStudy);

        public static string ActionButton(Core.Activities.BodyAction action, string body) =>
            Loc.Format(action == Core.Activities.BodyAction.Observe ? KeyObserveButton : KeyStudyButton, body);

        public static string ParentFirst(Core.Activities.BodyAction action, string parent) =>
            Loc.Format(action == Core.Activities.BodyAction.Observe ? KeyObserveParentFirst : KeyStudyParentFirst, parent);

        /// <summary>The second line of the body details; the sector only for bodies outside the home system.</summary>
        public static string TypeLine(BodyRole role, string parent, int? sector)
        {
            var text = Role(role);
            if (parent != null && sector.HasValue)
                return Loc.Format(KeyTypeOrbitsSector, text, parent, Loc.Number(sector.Value));
            if (parent != null) return Loc.Format(KeyTypeOrbits, text, parent);
            if (sector.HasValue) return Loc.Format(KeyTypeSector, text, Loc.Number(sector.Value));
            return text;
        }

        public static string SurveyButton(string homePlanet) => Loc.Format(KeySurveyButton, homePlanet);

        public static string TooFaint(double? magnitude, double reach) =>
            magnitude.HasValue
                ? Loc.Format(KeyTooFaint, Number(magnitude.Value), Reach(reach))
                : Loc.Text(KeyOutOfReach);

        public static string TooFaintAhead(ApproachOutlook outlook, double reach) =>
            outlook.WithinReach(reach)
                ? Loc.Format(KeyComesWithinReach, ReportText.Days(outlook.Days), Number(outlook.Magnitude))
                : Loc.Text(KeyBeyondReach);

        /// <summary>
        /// The details' magnitude line: "mag 0.42 now · best −1.07 on Y1 D104 (in 39 d)". The best part only for bodies
        /// still to be studied (<paramref name="outlook"/> null otherwise).
        /// </summary>
        public static string MagnitudeLine(double magnitude, ApproachOutlook? outlook, double ut)
        {
            var text = ReportRules.IsVeryBright(magnitude)
                ? Loc.Text(KeyMagVeryBright)
                : Loc.Format(KeyMagNow, Number(magnitude));
            if (!outlook.HasValue) return text;
            if (!outlook.Value.ShowsBest) return text + Separator + Loc.Text(KeyMagNearBrightest);
            var best = ReportRules.IsVeryBright(outlook.Value.Magnitude)
                ? Loc.Text(KeyMagVeryBright)
                : Number(outlook.Value.Magnitude);
            return Loc.Format(KeyMagBest, text, best, KSPUtil.PrintDateCompact(ut, false).Replace(",", ""),
                outlook.Value.Days.ToString());
        }

        /// <summary>The magnitude in a catalog row.</summary>
        public static string MagnitudeShort(double? magnitude)
        {
            if (!magnitude.HasValue) return "";
            return ReportRules.IsVeryBright(magnitude.Value)
                ? Loc.Text(KeyMagVeryBright)
                : Loc.Format(KeyMagShort, Number(magnitude.Value));
        }

        public static string Role(BodyRole role)
        {
            switch (role)
            {
                case BodyRole.Star: return Loc.Text(KeyStar);
                case BodyRole.Planet: return Loc.Text(KeyPlanet);
                default: return Loc.Text(KeyMoon);
            }
        }

        // The Sky section (v0.1 slice 3)
        private const string KeyFaintCompanionsSuffix = "#LOC_Skywatch_Sky_FaintCompanionsSuffix";
        private const string KeyNeverSurveyed = "#LOC_Skywatch_Sky_NeverSurveyed";
        private const string KeySkyTitle = "#LOC_Skywatch_Sky_Title";
        private const string KeySurveySectorButton = "#LOC_Skywatch_Sky_SurveySectorButton";
        private const string KeySurroundingsTitle = "#LOC_Skywatch_Sky_SurroundingsTitle";
        private const string KeySectorName = "#LOC_Skywatch_Sky_SectorName";
        private const string KeySectorTitle = "#LOC_Skywatch_Sky_SectorTitle";
        private const string KeyStarInSector = "#LOC_Skywatch_Sky_StarInSector";
        private const string KeyKnownHere = "#LOC_Skywatch_Sky_KnownHere";
        private const string KeyKnownNone = "#LOC_Skywatch_Sky_KnownNone";
        private const string KeyWithCompanions = "#LOC_Skywatch_Sky_WithCompanions";
        private const string KeyTooltipMoons = "#LOC_Skywatch_Sky_TooltipMoons";
        private const string KeyWhenToday = "#LOC_Skywatch_Sky_WhenToday";
        private const string KeyWhenDaysAgo = "#LOC_Skywatch_Sky_WhenDaysAgo";
        private const string KeyLastSurveyed = "#LOC_Skywatch_Sky_LastSurveyed";
        private const string KeyHistoryNothingNew = "#LOC_Skywatch_Sky_HistoryNothingNew";
        private const string KeyHistoryNames = "#LOC_Skywatch_Sky_HistoryNames";
        private const string KeyHistoryPlain = "#LOC_Skywatch_Sky_HistoryPlain";
        private const string KeyHistoryTraces = "#LOC_Skywatch_Sky_HistoryTraces";
        private const string KeyHistoryMore = "#LOC_Skywatch_Sky_HistoryMore";
        private const string KeyHistorySurveys = "#LOC_Skywatch_Sky_HistorySurveys";
        private const string KeyEntrySeparator = "#LOC_Skywatch_Format_EntrySeparator";
        private const string KeyMoonsSeparator = "#LOC_Skywatch_Format_MoonsSeparator";

        public static string NeverSurveyed => Loc.Text(KeyNeverSurveyed);

        public static string SkyTitle(string homeWorld) => Loc.Format(KeySkyTitle, homeWorld);
        public static string SurveySectorButton(int sector) => Loc.Format(KeySurveySectorButton, Loc.Number(sector));
        public static string SurroundingsTitle(string homePlanet) => Loc.Format(KeySurroundingsTitle, homePlanet);
        public static string SectorName(int sector) => Loc.Format(KeySectorName, Loc.Number(sector));

        public static string SectorTitle(int sector) =>
            Loc.Format(KeySectorTitle, Loc.Number(sector), ReportText.Degrees(Core.Sectors.SectorGrid.Start(sector)),
                ReportText.Degrees(Core.Sectors.SectorGrid.End(sector)));

        public static string StarInSector(string star) => Loc.Format(KeyStarInSector, star);

        public static string KnownHere(string list) =>
            string.IsNullOrEmpty(list) ? Loc.Text(KeyKnownNone) : Loc.Format(KeyKnownHere, list);

        public static string WithCompanions(string body, bool companions) =>
            companions ? Loc.Format(KeyWithCompanions, body) : body;

        /// <summary>What the sector's known line puts between planets, and between a planet and its moons.</summary>
        public static string EntrySeparator => Loc.Trailing(KeyEntrySeparator);

        public static string MoonsSeparator => Loc.Spaced(KeyMoonsSeparator);

        public static string SkyTooltip(string body, IList<string> moons, bool companions)
        {
            var text = moons.Count > 0 ? Loc.Format(KeyTooltipMoons, body, Loc.Join(moons)) : body;
            return companions ? text + " " + Loc.Text(KeyFaintCompanionsSuffix) : text;
        }

        private static string When(int daysAgo) =>
            daysAgo == 0 ? Loc.Text(KeyWhenToday) : Loc.Format(KeyWhenDaysAgo, daysAgo.ToString());

        public static string LastSurveyed(int daysAgo) => Loc.Format(KeyLastSurveyed, When(daysAgo));

        /// <summary>The last survey of a region, in one line.</summary>
        public static string History(HistoryLine line)
        {
            if (line == null) return NeverSurveyed;
            var when = When(line.DaysAgo);
            var reach = Reach(line.Reach);
            string text;
            if (line.NothingNew) text = Loc.Format(KeyHistoryNothingNew, when, reach);
            else if (line.Names.Count == 0) text = Loc.Format(KeyHistoryPlain, when, reach);
            else
            {
                var names = new List<string>(line.Names.Count);
                foreach (var name in line.Names) names.Add(ReportText.Name(name));
                text = Loc.Format(KeyHistoryNames, when, reach, Loc.Join(names));
            }
            if (line.FaintTraces) text += " " + Loc.Text(KeyHistoryTraces);
            if (line.MoreDetected) text += " " + Loc.Text(KeyHistoryMore);
            if (line.Surveys > 1) text += " " + Loc.Format(KeyHistorySurveys, line.Surveys.ToString());
            return text;
        }

        // The building and buying levels
        private const string KeyBuildingName = "#LOC_Skywatch_Level_BuildingName";
        private const string KeyBuildingDescription = "#LOC_Skywatch_Level_BuildingDescription";
        private const string KeyUpgrade = "#LOC_Skywatch_Level_Upgrade";
        private const string KeyUpgradeButton = "#LOC_Skywatch_Level_UpgradeButton";
        private const string KeyUpgradeTitle = "#LOC_Skywatch_Level_UpgradeTitle";
        private const string KeyUpgradeShortFunds = "#LOC_Skywatch_Level_UpgradeShortFunds";
        private const string KeyUpgradeShortScience = "#LOC_Skywatch_Level_UpgradeShortScience";
        private const string KeyUpgraded = "#LOC_Skywatch_Message_Upgraded";
        private const string KeyPriceScience = "#LOC_Skywatch_Level_PriceScience";
        private const string KeyBlockDiscoveryOff = "#LOC_Skywatch_Level_Block_DiscoveryOff";
        private const string KeyBlockHighestLevel = "#LOC_Skywatch_Level_Block_HighestLevel";
        private const string KeyBlockNotEnoughFunds = "#LOC_Skywatch_Level_Block_NotEnoughFunds";
        private const string KeyBlockNotEnoughScience = "#LOC_Skywatch_Level_Block_NotEnoughScience";
        private const string KeyBlockUnderConstruction = "#LOC_Skywatch_Level_Block_UnderConstruction";
        private const string KeyConstructionTitle = "#LOC_Skywatch_Level_ConstructionTitle";
        private const string KeyConstructionCost = "#LOC_Skywatch_Level_ConstructionCost";
        private const string KeyConstructionStart = "#LOC_Skywatch_Level_ConstructionStart";
        private const string KeyUnderConstruction = "#LOC_Skywatch_Level_UnderConstruction";
        private const string KeyConstructionLeft = "#LOC_Skywatch_Level_ConstructionLeft";
        private const string KeyConstructionPriority = "#LOC_Skywatch_Level_ConstructionPriority";
        private const string KeyConstructionStarted = "#LOC_Skywatch_Message_ConstructionStarted";
        private const string KeyConstructionPrioritised = "#LOC_Skywatch_Message_ConstructionPrioritised";
        private const string KeyScienceQueued = "#LOC_Skywatch_Message_ScienceQueued";
        private const string KeyScienceHeld = "#LOC_Skywatch_Message_ScienceHeld";
        private const string KeyChangeSectors = "#LOC_Skywatch_Level_ChangeSectors";
        private const string KeyReachLine = "#LOC_Skywatch_Level_ReachLine";
        private const string KeySpeedLine = "#LOC_Skywatch_Level_SpeedLine";
        private const string KeyCapacityLine = "#LOC_Skywatch_Level_CapacityLine";

        public static string BuildingName => Loc.Text(KeyBuildingName);
        public static string BuildingDescription => Loc.Text(KeyBuildingDescription);
        public static string Upgrade => Loc.Text(KeyUpgrade);

        public static string UpgradeButton(int level) => Loc.Format(KeyUpgradeButton, Loc.Number(level));
        public static string UpgradeTitle(int level) => Loc.Format(KeyUpgradeTitle, Loc.Number(level));
        public static string Upgraded(int level) => Loc.Format(KeyUpgraded, Loc.Number(level));

        public static string UpgradeShort(int level, PurchaseCurrency currency, double price) =>
            currency == PurchaseCurrency.Science
                ? Loc.Format(KeyUpgradeShortScience, Loc.Number(level), Loc.Number(price, "N0"))
                : Loc.Format(KeyUpgradeShortFunds, Loc.Number(level), FundsAmount(price));

        public static string Price(PurchaseCurrency currency, double amount) =>
            currency == PurchaseCurrency.Science
                ? Loc.Format(KeyPriceScience, Loc.Number(amount, "N0"))
                : FundsAmount(amount);

        /// <summary>
        /// Stands for the funds icon in the window's own text: the window draws the game's icon where it finds this
        /// mark (the generic currency sign, which is also what it shows if the icon cannot be found).
        /// </summary>
        public const string FundsMark = "¤";

        /// <summary>An amount of funds for the window's text: the mark, then the number.</summary>
        public static string FundsAmount(double amount) => FundsMark + Loc.Number(amount, "N0");

        /// <summary>The stock funds icon (sprite of the game's currency asset), tinted by the text colour as the stock does.</summary>
        internal const string FundsIcon = "<sprite=\"CurrencySpriteAsset\" name=\"Funds\" tint=1>";

        /// <summary>The green the stock writes funds in.</summary>
        private const string FundsColor = "#B4D455";

        /// <summary>An amount of funds as the icon then the number, in the stock green. For TextMeshPro text only.</summary>
        public static string FundsRich(double amount) =>
            "<color=" + FundsColor + ">" + FundsIcon + " " + Loc.Number(amount, "N0") + "</color>";

        /// <summary><see cref="Price"/> for TextMeshPro text: funds as the icon and the number, science as words.</summary>
        public static string PriceRich(PurchaseCurrency currency, double amount) =>
            currency == PurchaseCurrency.Science ? Price(currency, amount) : FundsRich(amount);

        public static string ConstructionTitle(int level) => Loc.Format(KeyConstructionTitle, Loc.Number(level));
        public static string ConstructionCost(double price) => Loc.Format(KeyConstructionCost, FundsRich(price));
        public static string ConstructionStart => Loc.Text(KeyConstructionStart);
        public static string ConstructionStarted(int level) => Loc.Format(KeyConstructionStarted, Loc.Number(level));
        public static string ConstructionPrioritised => Loc.Text(KeyConstructionPrioritised);
        public static string ScienceQueued(double science) => Loc.Format(KeyScienceQueued, Loc.Number(science, "0.#"));
        public static string ScienceHeld(double science) => Loc.Format(KeyScienceHeld, Loc.Number(science, "0.#"));
        public static string UnderConstruction(int level) => Loc.Format(KeyUnderConstruction, Loc.Number(level));
        public static string ConstructionPriority => Loc.Text(KeyConstructionPriority);

        /// <summary>What is left to pay of a project, for the window's text (funds icon mark).</summary>
        public static string ConstructionLeft(double remaining) => Loc.Format(KeyConstructionLeft, FundsAmount(remaining));

        /// <summary><see cref="ConstructionLeft"/> for TextMeshPro text (the funds icon).</summary>
        public static string ConstructionLeftRich(double remaining) => Loc.Format(KeyConstructionLeft, FundsRich(remaining));

        public static string PurchaseReason(PurchaseBlock block, int buildingLevel = 0)
        {
            switch (block)
            {
                case PurchaseBlock.UnderConstruction:
                    return Loc.Format(KeyBlockUnderConstruction, Loc.Number(buildingLevel));
                case PurchaseBlock.DiscoveryOff: return Loc.Text(KeyBlockDiscoveryOff);
                case PurchaseBlock.HighestLevel: return Loc.Text(KeyBlockHighestLevel);
                case PurchaseBlock.NotEnoughFunds: return Loc.Text(KeyBlockNotEnoughFunds);
                case PurchaseBlock.NotEnoughScience: return Loc.Text(KeyBlockNotEnoughScience);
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
                case LevelFeature.Sectors: return Loc.Text(KeyChangeSectors);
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
        public static string Reach(double reach) => Loc.Number(reach, "0.#");

        public static string ReachLine(double reach) => Loc.Format(KeyReachLine, Reach(reach));

        /// <summary>Speed as a percentage of the base speed (level 1 by default: 100%).</summary>
        public static string SpeedLine(double speed) => Loc.Format(KeySpeedLine, Percent(speed));

        private static string Percent(double speed) => Loc.Format(KeyPercent, Loc.Number(speed * 100, "0.##"));

        public static string CapacityLine(int capacity) => Loc.Format(KeyCapacityLine, Loc.Number(capacity));

        public static string SurveyCostAndDuration(double cost, double seconds) =>
            cost > 0 ? Loc.Format(KeyFundsThen, FundsAmount(cost), KSPUtil.PrintDateDelta(seconds, false))
                     : KSPUtil.PrintDateDelta(seconds, false);

        /// <summary>
        /// What the Observatory is doing; <paramref name="name"/> is the target, the surveyed planet or the sector number.
        /// </summary>
        public static string RunningTitle(string kind, string name) =>
            Loc.Format(kind == ActivityKinds.Observe ? KeyRunningObserve
                : kind == ActivityKinds.Study ? KeyRunningStudy
                : kind == ActivityKinds.SurveySector ? KeyRunningSector
                : KeyRunningSurroundings, name);

        public static string RunningRest(double remainingSeconds, double progress) =>
            Loc.Format(KeyRunningRest, Loc.Format(KeyPercent, Loc.Number(progress * 100, "0")),
                ShortDuration(remainingSeconds));

        public static string ActionCostAndDuration(double cost, double seconds)
        {
            var days = ReportText.Days(ReportText.WholeDays(seconds));
            return cost > 0 ? Loc.Format(KeyFundsThen, FundsAmount(cost), days) : days;
        }

        /// <summary>A magnitude as the reports write it: two decimals.</summary>
        internal static string Number(double value) => Loc.Number(value, "0.00");

        // The science archive. The experiment's own texts (Science.cfg) use keys the game translates when it loads.
        private const string KeyCampaignTitle = "#LOC_Skywatch_Archive_CampaignTitle";

        /// <summary>The title of a body's observing campaign in the R&amp;D archive.</summary>
        public static string CampaignTitle(string body) => Loc.Format(KeyCampaignTitle, body);

        // The discovery states
        private const string KeyStateUnknown = "#LOC_Skywatch_Window_State_Unknown";
        private const string KeyStateResolved = "#LOC_Skywatch_Window_State_Resolved";
        private const string KeyStateSurveyed = "#LOC_Skywatch_Window_State_Surveyed";
        private const string KeyStateCharacterized = "#LOC_Skywatch_Window_State_Characterized";

        public static string State(DiscoveryState state)
        {
            switch (state)
            {
                case DiscoveryState.Resolved: return Loc.Text(KeyStateResolved);
                case DiscoveryState.Surveyed: return Loc.Text(KeyStateSurveyed);
                case DiscoveryState.Characterized: return Loc.Text(KeyStateCharacterized);
                default: return Loc.Text(KeyStateUnknown); // never shown: the catalog has no Unknown entry
            }
        }
    }
}
