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
    /// Draws the details of the selected body, top to bottom: name and state; type, parent and sector; magnitude, next closest
    /// approach and companions, with the eyepiece view beside them; actions (Observe or Study, survey of its region); the
    /// observation profile (its legend is in How it works). The texts are built by <see cref="BodyDetails"/>.
    /// </summary>
    internal sealed partial class ObservatoryWindow
    {

        private readonly BodyDetails _details = new BodyDetails();

        /// <summary>The selected body's detail texts (the automated tests read these).</summary>
        internal IList<string> DetailLines => _details.AllLines;

        /// <summary>The survey button of the body details, or null when there is none.</summary>
        internal string BodyRegionButton => _details.RegionButton;

        /// <summary>The action button's label, or null when no button is shown.</summary>
        internal string ActionLabel => _details.ActionLabel;

        internal string ActionDetail => _details.ActionDetail;
        internal string ActionReason => _details.ActionReason;

        /// <summary>Selects a catalog row as a click would, and refreshes its details.</summary>
        internal void Select(string bodyName)
        {
            _selected = bodyName;
            RefreshDetails();
        }

        /// <summary>The body details' survey button: its sector (selected on the band too) or the surroundings.</summary>
        internal void SurveyBodyRegion()
        {
            var region = _details.Region;
            if (region < 0 || !_details.RegionAllowed || ActivityController.Instance == null) return;
            _selectedSector = region;
            if (region == 0) ActivityController.Instance.StartSurvey();
            else ActivityController.Instance.StartSectorSurvey(region);
            _nextPanel = 0f;
        }

        private void RefreshDetails()
        {
            _details.Clear();
            _band.ForgetEyepiece();

            var scenario = SkywatchScenario.Instance;
            var row = _selected != null ? FindRow(_selected) : null;
            if (scenario == null || scenario.Observatory == null || row == null) return;

            Sky sky;
            try
            {
                sky = new Sky(scenario);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshDetails");
                return;
            }
            _details.Build(scenario, sky, row, _discoveryOff, _band.Positions != null ? _band.Positions.Map : null, _band.Signs,
                HasKnownMoons);
            if (_details.SurroundingsHistory != null) _historyText = _details.SurroundingsHistory;
            if (!_discoveryOff && _details.AllLines.Count > 0) _band.BuildEyepiece(sky, row.BodyName, _discoveryOff);
        }

        /// <summary>A moon of this body is listed (so "no companions" means no more of them).</summary>
        private bool HasKnownMoons(string body)
        {
            var scenario = SkywatchScenario.Instance;
            for (var i = 0; i < _rows.Count; i++)
            {
                if (scenario.Hierarchy.GetParent(_rows[i].BodyName) == body) return true;
            }
            return false;
        }

        private float RegionButtonWidth() => WidthFor(_details.RegionContent.text, _skin.Skin.button) + 12f;

        private void DrawRegionButton(float x, float y)
        {
            var button = new Rect(x, y, RegionButtonWidth(), ButtonHeight);
            if (_funds.DrawButton(button, _details.RegionContent, _details.RegionAllowed ? _skin.Skin.button : _skin.Disabled) &&
                _details.RegionAllowed)
                SurveyBodyRegion();
        }

        /// <summary>The survey button and, when it cannot be used, why. Returns where it ends.</summary>
        private float DrawRegionSurvey(float y, float width)
        {
            y += 4f;
            DrawRegionButton(0f, y);
            y += ButtonHeight + 4f;
            if (!_details.RegionAllowed) y += Wrapped(0f, y, width, _details.RegionNote, _secondaryNoteStyle);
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
            var offeredAt = _details.Region >= 0 ? _details.Lines.IndexOf(ObservatoryText.CompanionsLine) : -1;
            if (offeredAt >= 0 && RegionButtonWidth() > width - EyepieceWidth - Gap)
            {
                height += ButtonHeight + 8f;
                if (!_details.RegionAllowed) height += HeightFor(_details.RegionNote, _secondaryNoteStyle, width);
                for (var i = offeredAt + 1; i < _details.Lines.Count; i++)
                    height += HeightFor(_details.Lines[i], _secondaryNoteStyle, width);
            }
            for (var i = 0; i < _details.ProfileLines.Count; i++) height += HeightFor(_details.ProfileLines[i], _noteStyle, width);
            if (_details.ProfileLines.Count > 0) height += Gap;
            if (_details.ActionLabel != null) height += ButtonHeight;
            else if (_details.ActionReason != null) height += HeightFor(_details.ActionReason, _noteStyle, width) + 4f;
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

            var built = _details.Body == selected.BodyName; // otherwise it is built on the next Update
            var eyepiece = built && _band.Eyepiece != null;
            // Lines beside the eyepiece are narrower; the ones under it use the whole column.
            var beside = eyepiece ? width - EyepieceWidth - Gap : width;

            DrawDetailsTitle(selected, beside);
            if (!built) return 0f;

            if (eyepiece)
            {
                SizeEyepiece(room - HeightUnderEyepiece(width));
                DrawEyepiece(new Rect(width - EyepieceWidth, 0f, EyepieceWidth, _eyepieceHeight));
            }
            var y = DrawDetailLines(24f, width, beside, eyepiece, out var offered);
            if (eyepiece) y = Mathf.Max(y, _eyepieceHeight);
            y += Gap;
            return DrawDetailActions(y, width, offered);
        }

        /// <summary>The marker, name and state of the selected body, on the first line.</summary>
        private void DrawDetailsTitle(Row selected, float beside)
        {
            if (Event.current.type == EventType.Repaint) DrawMarker(selected, MarkerSize / 2f + 3f, 11f);
            var x = MarkerSize + 10f;
            var nameWidth = Mathf.Min(WidthFor(selected.DisplayName, _headingStyle), beside - x);
            Line(new Rect(x, 0f, nameWidth, 22f), selected.DisplayName, _headingStyle);
            var state = _stateStyles[(int)selected.VisibleState];
            Line(new Rect(x + nameWidth + Gap, 0f, WidthFor(selected.StateText, state), 22f), selected.StateText, state);
        }

        /// <summary>
        /// The type line and the detail lines, narrower beside the eyepiece, with the region's survey after the companions
        /// line. Returns where they end; <paramref name="offered"/> says whether the survey was drawn.
        /// </summary>
        private float DrawDetailLines(float y, float width, float beside, bool eyepiece, out bool offered)
        {
            y += Wrapped(0f, y, beside, _details.TypeLine, _secondaryNoteStyle);
            offered = false;
            for (var i = 0; i < _details.Lines.Count; i++)
            {
                var narrow = eyepiece && y < _eyepieceHeight;
                y += Wrapped(0f, y, narrow ? beside : width, _details.Lines[i], i == 0 ? _noteStyle : _secondaryNoteStyle);
                if (_details.Region < 0 || _details.Lines[i] != ObservatoryText.CompanionsLine) continue;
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
            if (_details.ProfileLater) y += Wrapped(0f, y, eyepiece && y < _eyepieceHeight ? beside : width,
                ObservatoryText.ProfileLater, _italicStyle);
            return y;
        }

        /// <summary>The profile, then the actions: why they cannot start, the survey if not drawn yet, the action button.</summary>
        private float DrawDetailActions(float y, float width, bool offered)
        {
            for (var i = 0; i < _details.ProfileLines.Count; i++) y += Wrapped(0f, y, width, _details.ProfileLines[i], _noteStyle);
            if (_details.ProfileLines.Count > 0) y += Gap;

            // Why an action cannot start, said once even when both share the reason.
            if (_details.ActionLabel == null && _details.ActionReason != null) y += Wrapped(0f, y, width, _details.ActionReason, _noteStyle) + 4f;
            // A survey without its line (the signs could not be computed) goes with the other actions.
            if (_details.Region >= 0 && !offered) y = DrawRegionSurvey(y, width);

            if (_details.ActionLabel != null)
            {
                var button = new Rect(0f, y, WidthFor(_details.ActionContent.text, _skin.Skin.button) + 12f, ButtonHeight);
                if (_funds.DrawButton(button, _details.ActionContent, GUI.skin.button) && ActivityController.Instance != null)
                {
                    ActivityController.Instance.StartOnBody(_details.Body, _details.Action);
                    _nextPanel = 0f;
                }
                y += ButtonHeight;
            }
            return y;
        }
    }
}
