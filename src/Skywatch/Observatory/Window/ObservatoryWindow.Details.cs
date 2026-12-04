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
    /// The details of the selected body, top to bottom: name and state; type, parent and sector; magnitude, next closest
    /// approach and companions, with the eyepiece view beside them; actions (Observe or Study, survey of its region); the
    /// observation profile (its legend is in How it works).
    /// Texts are built in Update, so OnGUI allocates nothing; rules, durations, predictions and profiles come from Core.
    /// </summary>
    internal sealed partial class ObservatoryWindow
    {

        // Predictions last until the game day changes or something marks the window dirty.
        private readonly Dictionary<string, ApproachOutlook?> _approaches =
            new Dictionary<string, ApproachOutlook?>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _approachTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private double _approachDay = double.NaN;

        private readonly List<string> _detailLines = new List<string>();
        private readonly List<string> _profileLines = new List<string>();
        private readonly List<string> _allDetailLines = new List<string>();
        // The survey of the body's region: its sector (1 to 8), the surroundings (0) or none (-1).
        private int _bodyRegion = -1;
        private string _bodyRegionButton;
        private string _bodyRegionNote;
        private bool _bodyRegionAllowed;
        private string _detailBody;
        private BodyAction _action;
        private string _actionLabel;
        private string _actionDetail;
        private string _actionReason;
        private string _typeLine;
        private readonly GUIContent _actionContent = new GUIContent();
        private readonly GUIContent _bodyRegionContent = new GUIContent();
        private bool _profileLater;
        private int? _detailSector;

        /// <summary>The selected body's detail texts (the automated tests read these).</summary>
        internal IList<string> DetailLines => _allDetailLines;

        /// <summary>The survey button of the body details, or null when there is none.</summary>
        internal string BodyRegionButton => _bodyRegionButton;

        /// <summary>The action button's label, or null when no button is shown.</summary>
        internal string ActionLabel => _actionLabel;

        internal string ActionDetail => _actionDetail;
        internal string ActionReason => _actionReason;

        /// <summary>Selects a catalog row as a click would, and refreshes its details.</summary>
        internal void Select(string bodyName)
        {
            _selected = bodyName;
            RefreshDetails();
        }

        private void ForgetApproaches()
        {
            _approaches.Clear();
            _approachTimes.Clear();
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

        /// <summary>The body details' survey button: its sector (selected on the band too) or the surroundings.</summary>
        internal void SurveyBodyRegion()
        {
            if (_bodyRegion < 0 || !_bodyRegionAllowed || ActivityController.Instance == null) return;
            _selectedSector = _bodyRegion;
            if (_bodyRegion == 0) ActivityController.Instance.StartSurvey();
            else ActivityController.Instance.StartSectorSurvey(_bodyRegion);
            _nextPanel = 0f;
        }

        private void RefreshDetails()
        {
            _detailLines.Clear();
            _profileLines.Clear();
            _allDetailLines.Clear();
            _bodyRegion = -1;
            _bodyRegionButton = null;
            _bodyRegionNote = null;
            _eyepiece = null;
            _detailBody = null;
            _actionLabel = null;
            _actionDetail = null;
            _actionReason = null;
            _typeLine = null;
            _profileLater = false;
            _actionContent.text = "";
            _actionContent.tooltip = "";
            _bodyRegionContent.text = "";
            _bodyRegionContent.tooltip = "";
            _detailSector = null;
            _eyepiecePlaced = null;

            var scenario = SkywatchScenario.Instance;
            var row = _selected != null ? FindRow(_selected) : null;
            if (scenario == null || scenario.Observatory == null || row == null) return;

            try
            {
                var sky = new Sky(scenario);
                var now = Planetarium.GetUniversalTime();
                _detailBody = row.BodyName;
                var outlook = (ApproachOutlook?)null;

                if (!_discoveryOff)
                {
                    var magnitude = sky.Magnitude(row.BodyName, now);
                    if (magnitude.HasValue)
                    {
                        var at = now;
                        if (row.VisibleState < DiscoveryState.Characterized)
                            outlook = ApproachOf(sky, row.BodyName, now, out at);
                        _detailLines.Add(ObservatoryText.MagnitudeLine(magnitude.Value, outlook, at));
                    }
                }

                AddBinaryLine(scenario, row.BodyName);

                _profileLater = !_discoveryOff && !BodyProfile.Shows(row.VisibleState) && !sky.IsStar(row.BodyName);

                if (BodyProfile.Shows(row.VisibleState) && ActivityController.Instance != null)
                {
                    if (sky.IsStar(row.BodyName))
                    {
                        _profileLines.Add(ObservatoryText.Star);
                    }
                    else
                    {
                        var profile = ActivityController.Instance.Profiles.Get(sky, row.BodyName);
                        if (profile != null)
                        {
                            _profileLines.AddRange(ReportText.ProfileLines(profile, row.BodyName));
                        }
                    }
                }

                if (!_discoveryOff)
                {
                    RefreshRegionOfBody(scenario, row);
                    RefreshEyepiece(sky, row.BodyName);
                    RefreshAction(scenario, sky, row, outlook);
                }
                _typeLine = ObservatoryText.TypeLine(row.Role, row.ParentDisplayName, _detailSector);
                _allDetailLines.Add(_typeLine);
                _allDetailLines.AddRange(_detailLines);
                _allDetailLines.AddRange(_profileLines);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshDetails");
                _detailLines.Clear();
                _profileLines.Clear();
                _allDetailLines.Clear();
                _bodyRegionButton = null;
                _actionLabel = null;
                _actionReason = null;
            }
        }

        /// <summary>
        /// A star that shares a point with others says how its pair stands: it swings around an unseen point while a
        /// partner is unknown, and circles a common centre with them once they are known.
        /// </summary>
        private void AddBinaryLine(SkywatchScenario scenario, string bodyName)
        {
            var sign = BinaryStars.SignOf(scenario.Ledger, scenario.Seen, bodyName);
            if (sign == BinarySign.Unseen) _detailLines.Add(ObservatoryText.BinaryUnseen);
            else if (sign == BinarySign.Known) _detailLines.Add(ObservatoryText.BinaryKnown(ReportText.Partners(bodyName)));
        }

        /// <summary>The sector, the companions line and the survey of the region the body is in.</summary>
        private void RefreshRegionOfBody(SkywatchScenario scenario, Row row)
        {
            var map = _skyPositions != null ? _skyPositions.Map : null;
            // Only the home planet has surroundings to survey from here; this works without a sector map too.
            var planet = ActivityController.HomePlanet(scenario);
            if (row.BodyName == planet)
            {
                // One survey covers the whole home system, moons of moons included.
                var sign = _signs == null ? (CompanionSign?)null : FaintCompanions.Surroundings(_signs,
                    new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen).Surroundings(planet));
                if (sign.HasValue) AddCompanionsLine(sign.Value, HasKnownMoons(scenario, planet));
                AddSurroundingsHistory(scenario);
                // Offered when there is something to look for, or when that could not be worked out.
                if (sign.HasValue && sign.Value != CompanionSign.Companions) return;
                _bodyRegion = 0;
                _bodyRegionButton = ObservatoryText.SurveyButton(ReportText.Name(planet));
            }
            else
            {
                if (map == null || row.BodyName == map.RootStar) return;
                var own = CompanionSign.None;
                if (_signs != null) _signs.TryGetValue(row.BodyName, out own);
                if (map.IsInHomeSystem(row.BodyName))
                {
                    // The home planet's survey covers its moons; only a sign worth telling is shown on them.
                    if (own == CompanionSign.Companions || own == CompanionSign.Traces) AddCompanionsLine(own, false);
                    return;
                }
                var sector = map.SectorOf(row.BodyName);
                if (!sector.HasValue) return;
                _detailSector = sector.Value;
                AddCompanionsLine(own, HasKnownMoons(scenario, row.BodyName));
                // The sector survey is offered only when there are companions to look for.
                if (own != CompanionSign.Companions) return;
                _bodyRegion = sector.Value;
                _bodyRegionButton = ObservatoryText.SurveyItsSector;
            }

            var reason = _bodyRegion == 0
                ? ActivityController.WhyNotSurvey(scenario)
                : ActivityController.WhyNotSector(scenario);
            _bodyRegionAllowed = reason == null;
            var cost = ActivityController.SurveyCost(scenario);
            var seconds = ActivityController.SurveyDurationSeconds(scenario);
            _bodyRegionNote = reason ?? ObservatoryText.SurveyCostAndDuration(cost, seconds);
            var label = _bodyRegion == 0 ? ObservatoryText.SurveySurroundingsShort : _bodyRegionButton;
            _bodyRegionContent.text = ObservatoryText.WithCost(label, ObservatoryText.ShortCost(cost, seconds));
            _bodyRegionContent.tooltip = ObservatoryText.SurveyCostAndDuration(cost, seconds);
        }

        /// <summary>The last survey of the surroundings, in full.</summary>
        private void AddSurroundingsHistory(SkywatchScenario scenario)
        {
            var line = scenario.Observatory.History.Line(SectorKeys.Surroundings, scenario.Ledger, scenario.Seen,
                Planetarium.GetUniversalTime(), KSPUtil.dateTimeFormatter.Day);
            _historyText = ObservatoryText.History(line);
            _detailLines.Add(_historyText);
        }

        /// <summary>A moon of this body is listed (so "no companions" means no more of them).</summary>
        private bool HasKnownMoons(SkywatchScenario scenario, string body)
        {
            for (var i = 0; i < _rows.Count; i++)
            {
                if (scenario.Hierarchy.GetParent(_rows[i].BodyName) == body) return true;
            }
            return false;
        }

        private void AddCompanionsLine(CompanionSign sign, bool knownMoons)
        {
            _detailLines.Add(sign == CompanionSign.Companions ? ObservatoryText.CompanionsLine
                : sign == CompanionSign.Traces ? ObservatoryText.CompanionTraces
                : knownMoons ? ObservatoryText.NoMoreCompanions : ObservatoryText.NoCompanions);
        }

        private void RefreshAction(SkywatchScenario scenario, Sky sky, Row row, ApproachOutlook? outlook)
        {
            var action = ActivityRules.ActionFor(row.VisibleState);
            if (!action.HasValue) return;

            _action = action.Value;
            var check = ActivityController.Check(scenario, sky, row.BodyName, _action);
            switch (check.Block)
            {
                case ActionBlock.None:
                    _actionLabel = ObservatoryText.ActionButton(_action, row.DisplayName);
                    var cost = ActivityController.Cost(scenario, _action);
                    var seconds = ActivityController.DurationSeconds(sky, row.BodyName, _action, check.Margin);
                    _actionDetail = ObservatoryText.ActionCostAndDuration(cost, seconds);
                    // Whole days, as the full text says.
                    var days = ReportText.WholeDays(seconds) * (double)KSPUtil.dateTimeFormatter.Day;
                    _actionContent.text = ObservatoryText.WithCost(ObservatoryText.ActionVerb(_action),
                        ObservatoryText.ShortCost(cost, days));
                    _actionContent.tooltip = _actionLabel + ": " + _actionDetail;
                    break;
                case ActionBlock.Unavailable:
                    _actionReason = ObservatoryText.Unavailable;
                    break;
                case ActionBlock.ParentFirst:
                    _actionReason = ObservatoryText.ParentFirst(_action, ReportText.Name(check.ParentName));
                    break;
                case ActionBlock.Busy:
                    _actionReason = ObservatoryText.Busy;
                    break;
                case ActionBlock.TooFaint:
                    var reach = KscObservatory.Current().Capability.Reach;
                    _actionReason = ObservatoryText.TooFaint(sky.Magnitude(row.BodyName, Planetarium.GetUniversalTime()), reach);
                    if (outlook.HasValue) _actionReason += " " + ObservatoryText.TooFaintAhead(outlook.Value, reach);
                    break;
                case ActionBlock.NotEnoughFunds:
                    _actionReason = ObservatoryText.NotEnoughFunds;
                    break;
            }
        }

        private float RegionButtonWidth() => WidthFor(_bodyRegionContent.text, _skin.Skin.button) + 12f;

        private void DrawRegionButton(float x, float y)
        {
            var button = new Rect(x, y, RegionButtonWidth(), ButtonHeight);
            if (_funds.DrawButton(button, _bodyRegionContent, _bodyRegionAllowed ? _skin.Skin.button : _skin.Disabled) &&
                _bodyRegionAllowed)
                SurveyBodyRegion();
        }

        /// <summary>The survey button and, when it cannot be used, why. Returns where it ends.</summary>
        private float DrawRegionSurvey(float y, float width)
        {
            y += 4f;
            DrawRegionButton(0f, y);
            y += ButtonHeight + 4f;
            if (!_bodyRegionAllowed) y += Wrapped(0f, y, width, _bodyRegionNote, _secondaryNoteStyle);
            return y;
        }

        // The details scroll only when they do not fit their column: their height on the last draw, and whose they were.
        private Vector2 _detailsScroll;
        private float _detailsHeight;
        private string _scrolledBody;

        /// <summary>How much of the details is out of sight until scrolled to.</summary>
        internal float DetailsOverflow { get; private set; }

        /// <summary>Scrolls the details to their end (the automated tests screenshot it).</summary>
        internal void ScrollDetailsToEnd() => _detailsScroll.y = 100000f;

        /// <summary>The height of what the details draw below the eyepiece: profile and actions.</summary>
        private float HeightUnderEyepiece(float width)
        {
            var height = Gap;
            // A sector or surroundings button too wide to sit beside the eyepiece goes under it, with the lines after it.
            var offeredAt = _bodyRegion >= 0 ? _detailLines.IndexOf(ObservatoryText.CompanionsLine) : -1;
            if (offeredAt >= 0 && RegionButtonWidth() > width - EyepieceWidth - Gap)
            {
                height += ButtonHeight + 8f;
                if (!_bodyRegionAllowed) height += HeightFor(_bodyRegionNote, _secondaryNoteStyle, width);
                for (var i = offeredAt + 1; i < _detailLines.Count; i++)
                    height += HeightFor(_detailLines[i], _secondaryNoteStyle, width);
            }
            for (var i = 0; i < _profileLines.Count; i++) height += HeightFor(_profileLines[i], _noteStyle, width);
            if (_profileLines.Count > 0) height += Gap;
            if (_actionLabel != null) height += ButtonHeight;
            else if (_actionReason != null) height += HeightFor(_actionReason, _noteStyle, width) + 4f;
            return height;
        }

        private void DrawDetails(Rect area, Row selected)
        {
            if (selected?.BodyName != _scrolledBody)
            {
                _scrolledBody = selected?.BodyName;
                _detailsScroll = Vector2.zero;
                _detailsHeight = 0f;
            }

            var scrolls = _detailsHeight > area.height;
            var width = scrolls ? area.width - ScrollbarSpace : area.width;
            if (scrolls)
                _detailsScroll = BeginVerticalScroll(area, _detailsScroll, new Rect(0f, 0f, width, _detailsHeight));
            else
                GUI.BeginGroup(area);
            var height = DrawDetailsContent(width, area.height, selected);
            if (scrolls) GUI.EndScrollView();
            else GUI.EndGroup();

            if (Event.current.type != EventType.Repaint) return;
            _detailsHeight = height;
            DetailsOverflow = Mathf.Max(0f, height - area.height);
        }

        /// <summary>Draws the details at this width and returns the height they take.</summary>
        private float DrawDetailsContent(float width, float room, Row selected)
        {
            if (selected == null)
            {
                return _rows.Count > 0
                    ? Wrapped(0f, 0f, width, ObservatoryText.SelectHint, _secondaryNoteStyle)
                    : 0f;
            }

            var built = _detailBody == selected.BodyName; // otherwise it is built on the next Update
            var eyepiece = built && _eyepiece != null;
            // Lines beside the eyepiece are narrower; the ones under it use the whole column.
            var beside = eyepiece ? width - EyepieceWidth - Gap : width;

            if (Event.current.type == EventType.Repaint) DrawMarker(selected, MarkerSize / 2f + 3f, 11f);
            var x = MarkerSize + 10f;
            var nameWidth = Mathf.Min(WidthFor(selected.DisplayName, _headingStyle), beside - x);
            Line(new Rect(x, 0f, nameWidth, 22f), selected.DisplayName, _headingStyle);
            var state = _stateStyles[(int)selected.VisibleState];
            Line(new Rect(x + nameWidth + Gap, 0f, WidthFor(selected.StateText, state), 22f), selected.StateText, state);
            if (!built) return 0f;

            if (eyepiece)
            {
                SizeEyepiece(room - HeightUnderEyepiece(width));
                DrawEyepiece(new Rect(width - EyepieceWidth, 0f, EyepieceWidth, _eyepieceHeight));
            }
            var y = 24f;
            y += Wrapped(0f, y, beside, _typeLine, _secondaryNoteStyle);
            var offered = false;
            for (var i = 0; i < _detailLines.Count; i++)
            {
                var narrow = eyepiece && y < _eyepieceHeight;
                y += Wrapped(0f, y, narrow ? beside : width, _detailLines[i], i == 0 ? _noteStyle : _secondaryNoteStyle);
                if (_bodyRegion < 0 || _detailLines[i] != ObservatoryText.CompanionsLine) continue;
                // A button too wide to sit beside the eyepiece goes under it, never over it.
                var space = eyepiece && y < _eyepieceHeight ? beside : width;
                if (RegionButtonWidth() > space)
                {
                    y = Mathf.Max(y, _eyepieceHeight);
                    space = width;
                }
                y = DrawRegionSurvey(y, space);
                offered = true;
            }
            if (_profileLater) y += Wrapped(0f, y, eyepiece && y < _eyepieceHeight ? beside : width,
                ObservatoryText.ProfileLater, _italicStyle);
            if (eyepiece) y = Mathf.Max(y, _eyepieceHeight);
            y += Gap;

            for (var i = 0; i < _profileLines.Count; i++) y += Wrapped(0f, y, width, _profileLines[i], _noteStyle);
            if (_profileLines.Count > 0) y += Gap;

            // Why an action cannot start, said once even when both share the reason.
            if (_actionLabel == null && _actionReason != null) y += Wrapped(0f, y, width, _actionReason, _noteStyle) + 4f;
            // A survey without its line (the signs could not be computed) goes with the other actions.
            if (_bodyRegion >= 0 && !offered) y = DrawRegionSurvey(y, width);

            if (_actionLabel != null)
            {
                var button = new Rect(0f, y, WidthFor(_actionContent.text, _skin.Skin.button) + 12f, ButtonHeight);
                if (_funds.DrawButton(button, _actionContent, GUI.skin.button) && ActivityController.Instance != null)
                {
                    ActivityController.Instance.StartOnBody(_detailBody, _action);
                    _nextPanel = 0f;
                }
                y += ButtonHeight;
            }
            return y;
        }
    }
}
