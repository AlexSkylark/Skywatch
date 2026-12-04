using System;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using UnityEngine;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>Drawing: the window, its header, the catalog, the details and the tabs, always from texts built in Update.</summary>
    internal sealed partial class ObservatoryWindow
    {
        private void OnGUI()
        {
            if (!_active || !Drawable) return;
            var previousSkin = GUI.skin;
            var previousMatrix = GUI.matrix;
            try
            {
                var s = Scale;
                if (_windowRect.x < 0f)
                {
                    // First open: centre of the screen (the clamp below handles screens smaller than the window).
                    _windowRect.x = Mathf.Max(0f, (Screen.width / s - WindowWidth) / 2f);
                    _windowRect.y = Mathf.Max(0f, (Screen.height / s - (_discoveryOff ? WindowHeight : ExpandedHeight)) / 2f);
                    _rectScale = s;
                }
                else if (!Mathf.Approximately(s, _rectScale))
                {
                    // GUI.matrix scales the position too: keep the top-left corner on the same screen point.
                    _windowRect.x *= _rectScale / s;
                    _windowRect.y *= _rectScale / s;
                    _rectScale = s;
                }
                // Fixed height, within the screen; set before clamping so a taller window moves up.
                var desired = _discoveryOff ? WindowHeight : ExpandedHeight;
                _windowRect.width = WindowWidth;
                _windowRect.height = Mathf.Min(desired, Screen.height / s - TopBar - BottomMargin);
                // Keep the window on screen (in scaled space: the screen is Screen.width / s wide), on whole pixels so
                // that the thin lines and the sky texture stay sharp.
                _windowRect.x = Snap(Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width / s - _windowRect.width)), s);
                _windowRect.y = Snap(Mathf.Clamp(_windowRect.y, TopBar,
                    Mathf.Max(TopBar, Screen.height / s - _windowRect.height)), s);

                EnsureStyles();
                GUI.skin = _skin.Skin;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
                _titleContent.text = ObservatoryText.WindowTitle; // cached by Loc: no allocation
                _windowRect = GUI.Window(WindowId, _windowRect, _drawWindow, _titleContent);
                if (_bringToFront)
                {
                    GUI.BringWindowToFront(WindowId);
                    _bringToFront = false;
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.OnGUI");
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
            }
        }

        private static float Snap(float value, float scale) => Mathf.Round(value * scale) / scale;

        private void EnsureStyles()
        {
            if (_skin != null) return;
            _skin = new ObservatorySkin(HighLogic.Skin);
            _drawWindow = DrawWindow;
            _smallStyle = null;
            _tabStale = true;
            var label = _skin.Skin.label;
            _textStyle = new GUIStyle(label) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _noteStyle = new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            _titleStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold };
            _nameStyle = new GUIStyle(_textStyle) { clipping = TextClipping.Clip };
            _infoStyle = new GUIStyle(_nameStyle) { fontSize = 12 };
            // The faint-companions note is a short row: no vertical padding to cut its letters.
            _infoStyle.padding = new RectOffset(_infoStyle.padding.left, _infoStyle.padding.right, 0, 0);
            _infoStyle.normal.textColor = ObservatorySkin.SecondaryText;
            _rightStyle = new GUIStyle(_infoStyle) { alignment = TextAnchor.MiddleRight };
            _warningStyle = Coloured(_textStyle, ObservatorySkin.Warning);
            _activityStyle = Coloured(_textStyle, ObservatorySkin.Activity);
            _secondaryStyle = Coloured(_textStyle, ObservatorySkin.SecondaryText);
            _secondaryNoteStyle = Coloured(_noteStyle, ObservatorySkin.SecondaryText);
            _italicStyle = new GUIStyle(_secondaryNoteStyle) { fontStyle = FontStyle.Italic };
            _headingStyle = new GUIStyle(_titleStyle) { fontSize = 16 };
            _sectionStyle = new GUIStyle(_titleStyle);
            _tabStyle = new GUIStyle(_secondaryStyle) { alignment = TextAnchor.MiddleLeft };
            _tabStyle.hover.textColor = ObservatorySkin.Text;
            _tabActiveStyle = new GUIStyle(_textStyle);
            for (var i = 0; i < _stateStyles.Length; i++)
            {
                _stateStyles[i] = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleRight };
                _stateStyles[i].normal.textColor = ObservatorySkin.StateColor((DiscoveryState)i);
            }
            ApplyFonts();
        }

        // Michroma for headings, Nunito for the small dim texts; the rest keeps the skin's Saira.
        private void ApplyFonts()
        {
            ObservatoryFonts.Use(_titleStyle, ObservatoryFonts.Bold);
            ObservatoryFonts.Use(_headingStyle, ObservatoryFonts.Title, 14);
            ObservatoryFonts.Use(_sectionStyle, ObservatoryFonts.Title, 13);
            foreach (var style in new[] { _infoStyle, _rightStyle, _secondaryStyle, _secondaryNoteStyle, _italicStyle })
                ObservatoryFonts.Use(style, ObservatoryFonts.Small);
            // The tabs are copies of a dim style but are not small print.
            ObservatoryFonts.Use(_tabStyle, ObservatoryFonts.Text);
        }

        private static GUIStyle Coloured(GUIStyle basis, Color color)
        {
            var style = new GUIStyle(basis);
            style.normal.textColor = color;
            return style;
        }

        /// <summary>A line across the window between two sections; returns where the next one starts.</summary>
        private float Divider(float y)
        {
            y += SectionGap;
            if (Event.current.type == EventType.Repaint)
                Fill(new Rect(1f, y, WindowWidth - 2f, 1f), _skin.Pixel, ObservatorySkin.Separator);
            return y + 1f + SectionGap;
        }

        /// <summary>One line of text.</summary>
        private void Line(Rect rect, string text, GUIStyle style)
        {
            _funds.DrawText(rect, text, style);
            Measure(rect, text, style);
        }

        /// <summary>A wrapped text; returns the height it takes.</summary>
        private float Wrapped(float x, float y, float width, string text, GUIStyle style)
        {
            var height = HeightFor(text, style, width);
            var rect = new Rect(x, y, width, height);
            GUI.Label(rect, text, style);
            Measure(rect, text, style);
            return height;
        }

        private float HeightFor(string text, GUIStyle style, float width)
        {
            _scratch.text = text;
            return style.CalcHeight(_scratch, width);
        }

        private float WidthFor(string text, GUIStyle style)
        {
            var pieces = _funds.Pieces(text);
            if (pieces != null) return _funds.WidthOf(pieces, style);
            _scratch.text = text;
            return style.CalcSize(_scratch).x;
        }

        /// <summary>
        /// Widths that hold text follow the text of the language: the fixed numbers are minimums, so a longer word widens
        /// its button or column instead of being cut. Measuring allocates nothing.
        /// </summary>
        private void FitWidths()
        {
            const float ButtonPadding = 20f;
            var button = _skin.Skin.button;
            _cancelWidth = Mathf.Max(CancelButtonWidth, WidthFor(ObservatoryText.Cancel, button) + ButtonPadding);
            _closeWidth = Mathf.Max(CloseButtonWidth, WidthFor(ObservatoryText.Close, button) + ButtonPadding);
            var widest = StateColumnWidth;
            for (var i = (int)DiscoveryState.Resolved; i <= (int)DiscoveryState.Characterized; i++)
                widest = Mathf.Max(widest, WidthFor(ObservatoryText.State((DiscoveryState)i), _stateStyles[i]) + 4f);
            _stateWidth = widest;
        }

        private void DrawWindow(int id)
        {
            // The confirmation dialog is drawn by another UI system: keep clicks on it from reaching this window.
            var wasEnabled = GUI.enabled;
            if (LevelUpgrade.Confirming) GUI.enabled = false;

            FitWidths();
            var close = new Rect((WindowWidth - _closeWidth) / 2f, _windowRect.height - ButtonHeight - SectionGap,
                _closeWidth, ButtonHeight);
            var bottom = close.y - 2f * SectionGap - 1f;
            if (Event.current.type == EventType.Repaint)
                Fill(new Rect(1f, TitleHeight, WindowWidth - 2f, 1f), _skin.Pixel, ObservatorySkin.Separator);
            var y = TitleHeight + SectionGap;
            if (_discoveryOff)
            {
                y += Wrapped(Padding, y, ContentWidth, ObservatoryText.DiscoveryOff, _noteStyle);
                y = Divider(y);
                DrawColumns(y, bottom - y);
            }
            else
            {
                y = DrawHeader(y + HeaderAir) + HeaderAir;
                y = DrawBand(y);
                y = DrawSummary(y);
                y = Divider(y);
                var tabs = 2f * SectionGap + 1f + ButtonHeight + Gap + LogMinHeight;
                var columns = Mathf.Clamp(bottom - y - tabs, ColumnsMinHeight, ColumnsMaxHeight);
                DrawColumns(y, columns);
                y = Divider(y + columns);
                DrawTabs(y, bottom);
            }

            Divider(bottom);
            if (GUI.Button(close, ObservatoryText.Close)) Close();
            DrawTooltip();
            GUI.enabled = wasEnabled;
            GUI.DragWindow();
        }

        private float DrawHeader(float y)
        {
            var right = Padding + ContentWidth;
            var textRight = right;
            if (_status.UpgradeReason != null)
            {
                var style = _status.UpgradeLabel != null ? _warningStyle : _secondaryStyle;
                var width = WidthFor(_status.UpgradeReason, style);
                Line(new Rect(textRight - width, y, width, ButtonHeight), _status.UpgradeReason, style);
                textRight -= width + Gap;
            }
            if (_status.UpgradeLabel != null)
            {
                var width = WidthFor(_status.UpgradeButton.text, _skin.Skin.button) + 12f;
                var button = new Rect(textRight - width, y, width, ButtonHeight);
                if (_funds.DrawButton(button, _status.UpgradeButton, _status.UpgradeReason == null ? _skin.Skin.button : _skin.Disabled) &&
                    _status.UpgradeReason == null)
                {
                    LevelUpgrade.Request();
                    _nextPanel = 0f;
                }
            }
            if (_status.LevelText != null)
            {
                var width = WidthFor(_status.LevelText, _titleStyle);
                Line(new Rect(Padding, y, width, ButtonHeight), _status.LevelText, _titleStyle);
                Line(new Rect(Padding + width + Gap, y, WidthFor(_status.StatsText, _secondaryStyle), ButtonHeight), _status.StatsText,
                    _secondaryStyle);
            }
            y += ButtonHeight + Gap;

            if (_status.ActivityText == null) return y;
            if (Event.current.type == EventType.Repaint)
                Fill(new Rect(Padding, y + 9f, 7f, 7f), _skin.Disc, ObservatorySkin.Activity);
            var titleWidth = WidthFor(_status.ActivityTitle, _activityStyle);
            var x = Padding + 13f;
            Line(new Rect(x, y, titleWidth, ButtonHeight), _status.ActivityTitle, _activityStyle);
            Line(new Rect(x + titleWidth + Gap, y, WidthFor(_status.ActivityRest, _secondaryStyle), ButtonHeight), _status.ActivityRest,
                _secondaryStyle);
            if (GUI.Button(new Rect(right - _cancelWidth, y, _cancelWidth, ButtonHeight), ObservatoryText.Cancel) &&
                ActivityController.Instance != null)
            {
                ActivityController.Instance.Cancel(_status.RunningActivity);
                _nextPanel = 0f;
            }
            return y + ButtonHeight + Gap;
        }

        private void DrawColumns(float y, float height)
        {
            var catalog = new Rect(Padding - 6f, y, CatalogWidth, height);
            var divider = catalog.xMax + 8f;
            if (Event.current.type == EventType.Repaint)
            {
                // From the line above the columns to the line under them.
                Fill(new Rect(divider, y - SectionGap, 1f, height + 2f * SectionGap), _skin.Pixel,
                    ObservatorySkin.Separator);
            }
            DrawCatalog(catalog);
            var details = new Rect(divider + 12f, y, Padding + ContentWidth - divider - 12f, height);
            DrawDetails(details, _selected != null ? FindRow(_selected) : null);
        }

        private void DrawCatalog(Rect area)
        {
            _catalogRect = area;
            if (_rows.Count == 0)
            {
                Wrapped(area.x + 6f, area.y, area.width - 12f, ObservatoryText.NoBodiesKnown, _noteStyle);
                return;
            }

            var total = _rows.Count * RowHeight;
            var width = total > area.height ? area.width - ScrollbarSpace : area.width;
            _scroll = BeginVerticalScroll(area, _scroll, new Rect(0f, 0f, width, total));
            for (var i = 0; i < _rows.Count; i++) DrawRow(_rows[i], i * RowHeight, width);
            GUI.EndScrollView();
        }

        private void DrawRow(Row row, float y, float width)
        {
            var rect = new Rect(0f, y, width, RowHeight - 1f);
            var selected = row.BodyName == _selected;
            if (GUI.Button(rect, GUIContent.none, selected ? _skin.RowSelected : _skin.Row))
            {
                _selected = selected ? null : row.BodyName;
                _nextPanel = 0f;
            }

            var x = 8f + row.Depth * IndentPerDepth;
            if (Event.current.type == EventType.Repaint) DrawMarker(row, x + MarkerSize / 2f, rect.center.y);
            x += MarkerSize + 8f;
            var state = new Rect(width - _stateWidth - 8f, y, _stateWidth, rect.height);
            var name = new Rect(x, y, Mathf.Min(WidthFor(row.Label, _nameStyle), state.x - x), rect.height);
            Line(name, row.Label, _nameStyle);
            if (row.Info.Length > 0)
            {
                var room = state.x - name.xMax - 4f;
                var info = row.Info != row.InfoShort && WidthFor(row.Info, _infoStyle) > room ? row.InfoShort : row.Info;
                Line(new Rect(name.xMax + 4f, y, room, rect.height), info, _infoStyle);
            }
            Line(state, row.StateText, _stateStyles[(int)row.VisibleState]);
        }

        /// <summary>The body's mark, as on the sky band: hollow while only its orbit is known.</summary>
        private void DrawMarker(Row row, float x, float y)
        {
            if (row.Companions) Fill(Around(x, y, MarkerSize + 7f), _skin.Halo, row.Color);
            var hollow = row.VisibleState == DiscoveryState.Resolved && row.Role != BodyRole.Star;
            Fill(Around(x, y, MarkerSize), hollow ? _skin.Ring : _skin.Disc, row.Color);
        }

        private float ScrollbarSpace
        {
            get
            {
                var bar = _skin.Skin.verticalScrollbar;
                return bar.fixedWidth + bar.margin.left + bar.margin.right + 2f;
            }
        }

        private Vector2 BeginVerticalScroll(Rect area, Vector2 scroll, Rect content) =>
            GUI.BeginScrollView(area, scroll, content, false, false, GUIStyle.none, _skin.Skin.verticalScrollbar);

        /// <summary>A tab: its name, underlined when chosen.</summary>
        private bool Tab(ref float x, float y, string label, bool active)
        {
            var style = active ? _tabActiveStyle : _tabStyle;
            var rect = new Rect(x, y, WidthFor(label, style), ButtonHeight - 4f);
            x = rect.xMax + 2f * Gap;
            if (active && Event.current.type == EventType.Repaint)
                Fill(new Rect(rect.x, rect.yMax + 1f, rect.width, 2f), _skin.Pixel, ObservatorySkin.SelectedBorder);
            return GUI.Button(rect, label, style) && !active;
        }

        private void DrawTabs(float y, float bottom)
        {
            var x = Padding;
            if (Tab(ref x, y, ObservatoryText.ObservationLog, !_showHow)) ShowSections(true, false);
            if (Tab(ref x, y, ObservatoryText.HowItWorks, _showHow)) ShowSections(false, true);
            y += ButtonHeight + Gap;

            var area = new Rect(Padding, y, ContentWidth, Mathf.Max(0f, bottom - y));
            var lines = _showHow ? _status.HowLines : _status.LogLines;
            if (lines.Count == 0)
            {
                if (!_showHow) Wrapped(area.x, area.y, area.width, ObservatoryText.NoReports, _secondaryNoteStyle);
                return;
            }

            var width = area.width - ScrollbarSpace;
            if (_tabStale || _tabMeasuredHow != _showHow || _tabHeights.Count != lines.Count)
            {
                _tabStale = false;
                _tabMeasuredHow = _showHow;
                _tabHeights.Clear();
                _tabHeight = 0f;
                for (var i = 0; i < lines.Count; i++)
                {
                    var height = HeightFor(lines[i], _noteStyle, width - IndentOf(i));
                    _tabHeights.Add(height);
                    _tabHeight += SpaceBefore(i) + height + 2f;
                }
            }

            _logScroll = BeginVerticalScroll(area, _logScroll, new Rect(0f, 0f, width, _tabHeight));
            var top = 0f;
            for (var i = 0; i < lines.Count; i++)
            {
                top += SpaceBefore(i);
                var rect = new Rect(IndentOf(i), top, width - IndentOf(i), _tabHeights[i]);
                GUI.Label(rect, lines[i], _noteStyle);
                Measure(rect, lines[i], _noteStyle);
                top += _tabHeights[i] + 2f;
            }
            GUI.EndScrollView();
        }

        // A blank line before each log entry after the first (an entry starts with its unindented header).
        private float SpaceBefore(int line) => !_showHow && line > 0 && !_status.LogIndented[line] ? LineHeight : 0f;

        private float IndentOf(int line) => !_showHow && _status.LogIndented[line] ? IndentPerDepth : 0f;
    }
}
