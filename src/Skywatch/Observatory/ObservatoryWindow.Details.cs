using System;
using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The details of the selected body: magnitude and next closest approach, observation profile and legend, and the
    /// Observe or Study button (or why it is not possible). Texts are built in Update, so OnGUI allocates nothing;
    /// rules, durations, predictions and profiles come from Core.
    /// </summary>
    internal sealed partial class ObservatoryWindow
    {
        private const float ActionButtonWidth = 320f;

        // Predictions last until the game day changes or something marks the window dirty.
        private readonly Dictionary<string, ApproachOutlook?> _approaches =
            new Dictionary<string, ApproachOutlook?>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _approachTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private double _approachDay = double.NaN;

        private readonly List<string> _detailLines = new List<string>();
        private string _detailBody;
        private BodyAction _action;
        private string _actionLabel;
        private string _actionDetail;
        private string _actionReason;
        private bool _hasProfileCode;
        private bool _showLegend;

        /// <summary>The selected body's detail texts (the automated tests read these).</summary>
        internal IList<string> DetailLines => _detailLines;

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

        internal void ShowLegend(bool show) => _showLegend = show;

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

        private void RefreshDetails()
        {
            _detailLines.Clear();
            _detailBody = null;
            _actionLabel = null;
            _actionDetail = null;
            _actionReason = null;
            _hasProfileCode = false;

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
                        _detailLines.Add(ObservatoryText.MagnitudeNow(magnitude));
                        if (row.VisibleState < DiscoveryState.Characterized)
                        {
                            outlook = ApproachOf(sky, row.BodyName, now, out var at);
                            if (outlook.HasValue) _detailLines.Add(ObservatoryText.ApproachWithDate(outlook.Value, at));
                        }
                    }
                }

                if (BodyProfile.Shows(row.VisibleState) && ActivityController.Instance != null)
                {
                    if (sky.IsStar(row.BodyName))
                    {
                        _detailLines.Add(ObservatoryText.Star);
                    }
                    else
                    {
                        var profile = ActivityController.Instance.Profiles.Get(sky, row.BodyName);
                        if (profile != null)
                        {
                            _detailLines.AddRange(ReportText.ProfileLines(profile, "Classification"));
                            _hasProfileCode = true;
                        }
                    }
                }

                if (!_discoveryOff) RefreshAction(scenario, sky, row, outlook);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshDetails");
                _detailLines.Clear();
                _actionLabel = null;
                _actionReason = null;
            }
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
                    _actionDetail = ObservatoryText.ActionCostAndDuration(ActivityController.Cost(scenario, _action),
                        ActivityController.DurationSeconds(sky, row.BodyName, _action, check.Margin));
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

        private void DrawDetails(Row selected)
        {
            GUILayout.Label(selected.DisplayName, _titleStyle, GUILayout.ExpandWidth(true));
            Measure(selected.DisplayName, _titleStyle);
            GUILayout.Label(ObservatoryText.StateLabel + ": " + ObservatoryText.State(selected.VisibleState), _textStyle);
            Measure(ObservatoryText.StateLabel + ": " + ObservatoryText.State(selected.VisibleState), _textStyle);
            GUILayout.Label(ObservatoryText.RoleLabel + ": " + ObservatoryText.Role(selected.Role), _textStyle);
            Measure(ObservatoryText.RoleLabel + ": " + ObservatoryText.Role(selected.Role), _textStyle);
            if (selected.ParentDisplayName != null)
            {
                GUILayout.Label(ObservatoryText.Orbits(selected.ParentDisplayName), _textStyle);
                Measure(ObservatoryText.Orbits(selected.ParentDisplayName), _textStyle);
            }
            if (_detailBody != selected.BodyName) return; // built on the next Update

            for (var i = 0; i < _detailLines.Count; i++)
            {
                GUILayout.Label(_detailLines[i], _noteStyle);
                Measure(_detailLines[i], _noteStyle);
            }
            if (_hasProfileCode)
            {
                _showLegend = GUILayout.Toggle(_showLegend, ObservatoryText.Legend, GUI.skin.button,
                    GUILayout.Width(CloseButtonWidth));
                if (_showLegend)
                {
                    for (var i = 0; i < ObservatoryText.LegendLines.Length; i++)
                    {
                        GUILayout.Label(ObservatoryText.LegendLines[i], _noteStyle);
                        Measure(ObservatoryText.LegendLines[i], _noteStyle);
                    }
                }
            }

            if (_actionLabel != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(_actionLabel, GUILayout.Width(ActionButtonWidth)) && ActivityController.Instance != null)
                {
                    ActivityController.Instance.StartOnBody(_detailBody, _action);
                    _nextPanel = 0f;
                }
                GUILayout.Label(_actionDetail, _noteStyle, GUILayout.ExpandWidth(true));
                Measure(_actionDetail, _noteStyle);
                GUILayout.EndHorizontal();
            }
            else if (_actionReason != null)
            {
                GUILayout.Label(_actionReason, _noteStyle);
                Measure(_actionReason, _noteStyle);
            }
        }
    }
}
