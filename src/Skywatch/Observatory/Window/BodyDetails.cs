using System;
using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using UnityEngine;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The texts of the selected body's details, built in Update so OnGUI allocates nothing: magnitude and next closest
    /// approach, binary pair, companions and the survey of its region, the action (Observe or Study) or why it cannot start, and the
    /// observation profile. The window draws them; rules, durations, predictions and profiles come from Core.
    /// </summary>
    internal sealed class BodyDetails
    {
        // Predictions last until the game day changes or something marks the window dirty.
        private readonly Dictionary<string, ApproachOutlook?> _approaches =
            new Dictionary<string, ApproachOutlook?>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _approachTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private double _approachDay = double.NaN;

        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _profileLines = new List<string>();
        private readonly List<string> _allLines = new List<string>();

        /// <summary>The body these details are of; null until built.</summary>
        public string Body { get; private set; }

        /// <summary>Magnitude, binary, companions and history lines, in order (the first one is the magnitude when known).</summary>
        public IList<string> Lines => _lines;

        public IList<string> ProfileLines => _profileLines;

        /// <summary>The type line, then <see cref="Lines"/>, then <see cref="ProfileLines"/> (the automated tests read these).</summary>
        public IList<string> AllLines => _allLines;

        public string TypeLine { get; private set; }

        /// <summary>The profile comes once the body is Surveyed.</summary>
        public bool ProfileLater { get; private set; }

        /// <summary>The survey of the body's region: its sector (1 to 8), the surroundings (0) or none (-1).</summary>
        public int Region { get; private set; } = -1;

        /// <summary>The survey button's label, or null when there is none.</summary>
        public string RegionButton { get; private set; }

        /// <summary>Why the survey cannot start, or its cost and duration.</summary>
        public string RegionNote { get; private set; }

        public bool RegionAllowed { get; private set; }
        public GUIContent RegionContent { get; } = new GUIContent();

        /// <summary>The last survey of the surroundings, when these are the home planet's details.</summary>
        public string SurroundingsHistory { get; private set; }

        public BodyAction Action { get; private set; }

        /// <summary>The action button's label, or null when no button is shown.</summary>
        public string ActionLabel { get; private set; }

        public string ActionDetail { get; private set; }
        public string ActionReason { get; private set; }
        public GUIContent ActionContent { get; } = new GUIContent();

        public void ForgetApproaches()
        {
            _approaches.Clear();
            _approachTimes.Clear();
        }

        public void Clear()
        {
            _lines.Clear();
            _profileLines.Clear();
            _allLines.Clear();
            Region = -1;
            RegionButton = null;
            RegionNote = null;
            SurroundingsHistory = null;
            Body = null;
            ActionLabel = null;
            ActionDetail = null;
            ActionReason = null;
            TypeLine = null;
            ProfileLater = false;
            ActionContent.text = "";
            ActionContent.tooltip = "";
            RegionContent.text = "";
            RegionContent.tooltip = "";
        }

        /// <param name="map">The sector map of the band, or null when it could not be built.</param>
        /// <param name="signs">The companion signs of the band, or null when they could not be computed.</param>
        /// <param name="hasKnownMoons">Whether a moon of this body is listed (so "no companions" means no more of them).</param>
        public void Build(SkywatchScenario scenario, Sky sky, ObservatoryWindow.Row row, bool discoveryOff, SectorMap map,
            IDictionary<string, CompanionSign> signs, Func<string, bool> hasKnownMoons)
        {
            Clear();
            try
            {
                var now = Planetarium.GetUniversalTime();
                Body = row.BodyName;
                var outlook = (ApproachOutlook?)null;

                if (!discoveryOff)
                {
                    var magnitude = sky.Magnitude(row.BodyName, now);
                    if (magnitude.HasValue)
                    {
                        var at = now;
                        if (row.VisibleState < DiscoveryState.Characterized)
                            outlook = ApproachOf(sky, row.BodyName, now, out at);
                        _lines.Add(ObservatoryText.MagnitudeLine(magnitude.Value, outlook, at));
                    }
                }

                AddBinaryLine(scenario, row.BodyName);

                ProfileLater = !discoveryOff && !BodyProfile.Shows(row.VisibleState) && !sky.IsStar(row.BodyName);

                if (BodyProfile.Shows(row.VisibleState) && ActivityController.Instance != null)
                {
                    if (sky.IsStar(row.BodyName))
                    {
                        _profileLines.Add(ObservatoryText.Star);
                    }
                    else
                    {
                        var profile = ActivityController.Instance.Profiles.Get(sky, row.BodyName);
                        if (profile != null) _profileLines.AddRange(ReportText.ProfileLines(profile, row.BodyName));
                    }
                }

                int? sector = null;
                if (!discoveryOff)
                {
                    sector = BuildRegion(scenario, row, map, signs, hasKnownMoons);
                    BuildAction(scenario, sky, row, outlook);
                }
                TypeLine = ObservatoryText.TypeLine(row.Role, row.ParentDisplayName, sector);
                _allLines.Add(TypeLine);
                _allLines.AddRange(_lines);
                _allLines.AddRange(_profileLines);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshDetails");
                _lines.Clear();
                _profileLines.Clear();
                _allLines.Clear();
                RegionButton = null;
                ActionLabel = null;
                ActionReason = null;
            }
        }

        private ApproachOutlook? ApproachOf(Sky sky, string bodyName, double now, out double at)
        {
            var day = Math.Floor(now / Math.Max(1, KSPUtil.dateTimeFormatter.Day));
            if (day != _approachDay)
            {
                ForgetApproaches();
                _approachDay = day;
            }
            if (!_approaches.TryGetValue(bodyName, out var outlook))
            {
                outlook = sky.Outlook(bodyName, now);
                _approaches[bodyName] = outlook;
                _approachTimes[bodyName] = outlook.HasValue ? now + outlook.Value.Delay : now;
            }
            at = _approachTimes[bodyName];
            return outlook;
        }

        /// <summary>
        /// A star that shares a point with others says how its pair stands: it swings around an unseen point while a
        /// partner is unknown, and circles a common centre with them once they are known.
        /// </summary>
        private void AddBinaryLine(SkywatchScenario scenario, string bodyName)
        {
            var sign = BinaryStars.SignOf(scenario.Ledger, scenario.Seen, bodyName);
            if (sign == BinarySign.Unseen) _lines.Add(ObservatoryText.BinaryUnseen);
            else if (sign == BinarySign.Known) _lines.Add(ObservatoryText.BinaryKnown(ReportText.Partners(bodyName)));
        }

        /// <summary>The companions line and the survey of the region the body is in. Returns the body's sector, if shown.</summary>
        private int? BuildRegion(SkywatchScenario scenario, ObservatoryWindow.Row row, SectorMap map,
            IDictionary<string, CompanionSign> signs, Func<string, bool> hasKnownMoons)
        {
            int? shownSector = null;
            // Only the home planet has surroundings to survey from here; this works without a sector map too.
            var planet = ActivityController.HomePlanet(scenario);
            if (row.BodyName == planet)
            {
                // One survey covers the whole home system, moons of moons included.
                var sign = signs == null ? (CompanionSign?)null : FaintCompanions.Surroundings(signs,
                    new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen).Surroundings(planet));
                if (sign.HasValue) AddCompanionsLine(sign.Value, hasKnownMoons(planet));
                AddSurroundingsHistory(scenario);
                // Offered when there is something to look for, or when that could not be worked out.
                if (sign.HasValue && sign.Value != CompanionSign.Companions) return null;
                Region = 0;
                RegionButton = ObservatoryText.SurveyButton(ReportText.Name(planet));
            }
            else
            {
                if (map == null || row.BodyName == map.RootStar) return null;
                var own = CompanionSign.None;
                if (signs != null) signs.TryGetValue(row.BodyName, out own);
                if (map.IsInHomeSystem(row.BodyName))
                {
                    // The home planet's survey covers its moons; only a sign worth telling is shown on them.
                    if (own == CompanionSign.Companions || own == CompanionSign.Traces) AddCompanionsLine(own, false);
                    return null;
                }
                var sector = map.SectorOf(row.BodyName);
                if (!sector.HasValue) return null;
                shownSector = sector.Value;
                AddCompanionsLine(own, hasKnownMoons(row.BodyName));
                // The sector survey is offered only when there are companions to look for.
                if (own != CompanionSign.Companions) return shownSector;
                Region = sector.Value;
                RegionButton = ObservatoryText.SurveyItsSector;
            }

            var reason = Region == 0
                ? ActivityController.WhyNotSurvey(scenario)
                : ActivityController.WhyNotSector(scenario);
            RegionAllowed = reason == null;
            var cost = ActivityController.SurveyCost(scenario);
            var seconds = ActivityController.SurveyDurationSeconds(scenario);
            RegionNote = reason ?? ObservatoryText.SurveyCostAndDuration(cost, seconds);
            var label = Region == 0 ? ObservatoryText.SurveySurroundingsShort : RegionButton;
            RegionContent.text = ObservatoryText.WithCost(label, ObservatoryText.ShortCost(cost, seconds));
            RegionContent.tooltip = ObservatoryText.SurveyCostAndDuration(cost, seconds);
            return shownSector;
        }

        /// <summary>The last survey of the surroundings, in full.</summary>
        private void AddSurroundingsHistory(SkywatchScenario scenario)
        {
            var line = scenario.Observatory.History.Line(SectorKeys.Surroundings, scenario.Ledger, scenario.Seen,
                Planetarium.GetUniversalTime(), KSPUtil.dateTimeFormatter.Day);
            SurroundingsHistory = ObservatoryText.History(line);
            _lines.Add(SurroundingsHistory);
        }

        private void AddCompanionsLine(CompanionSign sign, bool knownMoons)
        {
            _lines.Add(sign == CompanionSign.Companions ? ObservatoryText.CompanionsLine
                : sign == CompanionSign.Traces ? ObservatoryText.CompanionTraces
                : knownMoons ? ObservatoryText.NoMoreCompanions : ObservatoryText.NoCompanions);
        }

        private void BuildAction(SkywatchScenario scenario, Sky sky, ObservatoryWindow.Row row, ApproachOutlook? outlook)
        {
            var action = ActivityRules.ActionFor(row.VisibleState);
            if (!action.HasValue) return;

            Action = action.Value;
            var check = ActivityController.Check(scenario, sky, row.BodyName, Action);
            switch (check.Block)
            {
                case ActionBlock.None:
                    ActionLabel = ObservatoryText.ActionButton(Action, row.DisplayName);
                    var cost = ActivityController.Cost(scenario, Action);
                    var seconds = ActivityController.DurationSeconds(sky, row.BodyName, Action, check.Margin);
                    ActionDetail = ObservatoryText.ActionCostAndDuration(cost, seconds);
                    // Whole days, as the full text says.
                    var days = ReportText.WholeDays(seconds) * (double)KSPUtil.dateTimeFormatter.Day;
                    ActionContent.text = ObservatoryText.WithCost(ObservatoryText.ActionVerb(Action),
                        ObservatoryText.ShortCost(cost, days));
                    ActionContent.tooltip = ActionLabel + ": " + ActionDetail;
                    break;
                case ActionBlock.Unavailable:
                    ActionReason = ObservatoryText.Unavailable;
                    break;
                case ActionBlock.ParentFirst:
                    ActionReason = ObservatoryText.ParentFirst(Action, ReportText.Name(check.ParentName));
                    break;
                case ActionBlock.Busy:
                    ActionReason = ObservatoryText.Busy;
                    break;
                case ActionBlock.TooFaint:
                    var reach = KscObservatory.Current().Capability.Reach;
                    ActionReason = ObservatoryText.TooFaint(sky.Magnitude(row.BodyName, Planetarium.GetUniversalTime()), reach);
                    if (outlook.HasValue) ActionReason += " " + ObservatoryText.TooFaintAhead(outlook.Value, reach);
                    break;
                case ActionBlock.NotEnoughFunds:
                    ActionReason = ObservatoryText.NotEnoughFunds;
                    break;
            }
        }
    }
}
