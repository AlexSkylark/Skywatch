using System.Collections.Generic;
using Skywatch.Core.Sectors;
using UnityEngine;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>Drawing of the sky band, the faint companions, the eyepiece and the tooltip.</summary>
    internal sealed partial class ObservatoryWindow
    {
        private void EnsureSkyStyles()
        {
            if (_smallStyle != null) return;
            _smallStyle = new GUIStyle(_skin.Skin.label)
            {
                fontSize = 11,
                wordWrap = false,
                alignment = TextAnchor.UpperCenter,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
            };
            _numberStyle = Coloured(_smallStyle, ObservatorySkin.SecondaryText);
            _numberStyle.alignment = TextAnchor.UpperLeft;
            // White, so that a body's colour can tint its name.
            _bodyLabelStyle = Coloured(_smallStyle, Color.white);
            _bodyLabelStyle.fontSize = 12;
            _starLabelStyle = new GUIStyle(_bodyLabelStyle) { fontStyle = FontStyle.Bold };
            _captionStyle = new GUIStyle(_numberStyle) { alignment = TextAnchor.UpperRight };
            _summaryStyle = new GUIStyle(_secondaryNoteStyle) { alignment = TextAnchor.MiddleLeft };
            ObservatoryFonts.Use(_numberStyle, ObservatoryFonts.Small);
            ObservatoryFonts.Use(_captionStyle, ObservatoryFonts.Small);
            ObservatoryFonts.Use(_starLabelStyle, ObservatoryFonts.Bold);
        }

        private static readonly string[] Numbers = { "1", "2", "3", "4", "5", "6", "7", "8" };
        private static readonly string[] HintNumbers = { "1 ~", "2 ~", "3 ~", "4 ~", "5 ~", "6 ~", "7 ~", "8 ~" };
        private static readonly string[] Longitudes = { "0°", "45°", "90°", "135°", "180°", "225°", "270°", "315°" };

        /// <summary>The band of sectors. Returns the height used.</summary>
        private float DrawBand(float y)
        {
            EnsureSkyStyles();
            if (_band.Strip == null) return y;
            Line(new Rect(Padding, y, ContentWidth, SkyTitleHeight), _band.Title, _sectionStyle);
            y += SkyTitleHeight + 10f;
            var sky = new Rect(Padding, y, ContentWidth, BandHeight);
            var sector = sky.width / SectorGrid.Count;
            if (_band.Strip.SectorsOpen)
            {
                for (var i = 0; i < SectorGrid.Count; i++)
                {
                    if (!GUI.Button(new Rect(sky.x + i * sector, sky.y, sector, sky.height), GUIContent.none, GUIStyle.none))
                        continue;
                    _selectedSector = i + 1;
                    _nextPanel = 0f;
                }
            }

            if (Event.current.type == EventType.Repaint) PaintSky(sky, sector);
            // A level without sectors shows the whole band faded.
            var previous = GUI.color;
            if (!_band.Strip.SectorsOpen) GUI.color = ObservatorySkin.ClosedContent * previous;
            for (var i = 0; i < SectorGrid.Count; i++)
            {
                var x = sky.x + i * sector + 4f;
                GUI.Label(new Rect(x, sky.y + 2f, sector - 4f, LabelHeight),
                    _band.Strip.SectorHint(i + 1) ? HintNumbers[i] : Numbers[i], _numberStyle);
                GUI.Label(new Rect(x, sky.y + LongitudeY, sector - 4f, LabelHeight), Longitudes[i], _numberStyle);
            }
            DrawMarks(sky);
            GUI.color = previous;
            if (!_band.Strip.SectorsOpen && _sectorsClosed != null) DrawClosedNotice(sky);
            return y + BandHeight;
        }

        /// <summary>Why the band is faded, written over it.</summary>
        private void DrawClosedNotice(Rect sky)
        {
            var width = WidthFor(_sectorsClosed, _textStyle) + 24f;
            var box = new Rect(Mathf.Round(sky.center.x - width / 2f), sky.y + EclipticY - 14f, width, 28f);
            GUI.Box(box, GUIContent.none, _skin.Cell);
            Line(new Rect(box.x + 12f, box.y, width - 24f, box.height), _sectorsClosed, _textStyle);
        }

        private void PaintSky(Rect sky, float sector)
        {
            var scale = Scale;
            GUI.DrawTexture(sky, _skin.SkyBand(Mathf.RoundToInt(sky.width * scale), Mathf.RoundToInt(sky.height * scale),
                scale, EclipticY));

            for (var i = 0; i < _band.Bodies.Count; i++)
            {
                var body = _band.Bodies[i];
                if (body.Shape != MarkShape.Star || !_band.Strip.SectorsOpen) continue;
                Fill(new Rect(sky.x + (body.Sector - 1) * sector, sky.y, sector, sky.height), _skin.Pixel,
                    ObservatorySkin.StarSectorTint);
            }

            if (!_band.Strip.SectorsOpen)
            {
                // A grey veil: the night turns flat, as a control that cannot be used.
                Fill(sky, _skin.Pixel, ObservatorySkin.ClosedShade);
            }
            else if (_selectedSector > 0)
            {
                var cell = new Rect(sky.x + (_selectedSector - 1) * sector, sky.y, sector, sky.height);
                Fill(cell, _skin.Pixel, ObservatorySkin.SelectedFill);
                Fill(new Rect(cell.x, cell.y, cell.width, 1f), _skin.Pixel, ObservatorySkin.SelectedBorder);
                Fill(new Rect(cell.x, cell.yMax - 1f, cell.width, 1f), _skin.Pixel, ObservatorySkin.SelectedBorder);
                Fill(new Rect(cell.x, cell.y, 1f, cell.height), _skin.Pixel, ObservatorySkin.SelectedBorder);
                Fill(new Rect(cell.xMax - 1f, cell.y, 1f, cell.height), _skin.Pixel, ObservatorySkin.SelectedBorder);
            }

            if (_band.Strip.AntiStar.HasValue)
            {
                var x = Snap(sky.x + (float)(_band.Strip.AntiStar.Value / 360) * sky.width, scale);
                var line = new Rect(x, sky.y + 18f, 1f, LongitudeY - 20f);
                var previous = GUI.color;
                GUI.color = ObservatorySkin.OppositionLine * previous;
                GUI.DrawTextureWithTexCoords(line, _skin.Dashes,
                    new Rect(0f, 0f, 1f, line.height / ObservatorySkin.DashLength), true);
                GUI.color = previous;
            }
        }

        /// <summary>A body's name in its colour.</summary>
        private static void BodyName(Rect rect, DrawnBody body, GUIStyle style)
        {
            var previous = GUI.contentColor;
            GUI.contentColor = body.Color * previous;
            GUI.Label(rect, body.Label, style);
            GUI.contentColor = previous;
        }

        private void DrawMarks(Rect sky)
        {
            PlaceLabels(sky.width);
            // The opposition's name goes on top of its line, clear of the sector number.
            if (_band.Strip.AntiStar.HasValue)
            {
                var sector = sky.width / SectorGrid.Count;
                var x = (float)(_band.Strip.AntiStar.Value / 360) * sky.width;
                var start = Mathf.Floor(x / sector) * sector;
                var left = Mathf.Clamp(x - OppositionWidth / 2f, start + 22f, start + sector - OppositionWidth);
                GUI.Label(new Rect(sky.x + left, sky.y + 2f, OppositionWidth, LabelHeight), ObservatoryText.Opposition,
                    _numberStyle);
            }

            for (var i = 0; i < _band.Bodies.Count; i++)
            {
                var body = _band.Bodies[i];
                // A body at either end of the band stays whole.
                var x = Mathf.Clamp(sky.x + body.Fraction * sky.width, sky.x + StarSize / 2f, sky.xMax - StarSize / 2f);
                if (Event.current.type == EventType.Repaint) DrawBody(body, x, sky.y + EclipticY);
                DrawMoons(body, x, sky.y + MoonRowY);
                var label = _band.Placed[i];
                if (label.Drawn)
                {
                    BodyName(new Rect(sky.x + (float)label.Left,
                            sky.y + (label.Row == 0 ? LabelUnder(body) : AboveLabelY), body.LabelWidth, LabelHeight),
                        body, body.Shape == MarkShape.Star ? _starLabelStyle : _bodyLabelStyle);
                }
                GUI.Label(Around(x, sky.y + EclipticY, HaloSize), body.Tip, GUIStyle.none);
            }
        }

        private void PlaceLabels(float width)
        {
            if (_band.Placed != null && _band.Placed.Count == _band.Bodies.Count && _band.PlacedSector == _selectedSector) return;
            var labels = new List<StripLabel>();
            foreach (var body in _band.Bodies)
            {
                if (body.LabelWidth < 0f)
                {
                    var style = body.Shape == MarkShape.Star ? _starLabelStyle : _bodyLabelStyle;
                    body.LabelWidth = style.CalcSize(body.Label).x;
                }
                labels.Add(new StripLabel(body.Fraction * width, body.LabelWidth + 4f, body.Sector));
            }
            _band.Placed = StripLabels.Place(labels, width, _selectedSector);
            _band.PlacedSector = _selectedSector;
        }

        private static Rect Around(float x, float y, float size) => new Rect(x - size / 2f, y - size / 2f, size, size);

        private static void Fill(Rect rect, Texture2D texture, Color color)
        {
            var previous = GUI.color;
            GUI.color = color * previous;
            GUI.DrawTexture(rect, texture);
            GUI.color = previous;
        }

        /// <summary>The dot (shape by state) with its glow or companions halo. Repaint only.</summary>
        private void DrawBody(DrawnBody body, float x, float y)
        {
            if (body.Companions) Fill(Around(x, y, HaloSize), _skin.Halo, ObservatorySkin.Text);
            var star = body.Shape == MarkShape.Star;
            if (star) Fill(Around(x, y, GlowRadiusSize), _skin.Glow, body.Color);
            Fill(Around(x, y, star ? StarSize : DotSize), body.Shape == MarkShape.Hollow ? _skin.Ring : _skin.Disc,
                body.Color);
        }

        private static float LabelUnder(DrawnBody body) =>
            BelowLabelY + Mathf.Max(0, (body.MoonRows?.Count ?? 0) - 1) * MoonStep;

        /// <summary>The known moons as small rows of dots under their planet, then "+N" beside the last row.</summary>
        private void DrawMoons(DrawnBody body, float x, float y)
        {
            if (body.MoonRows == null) return;
            var next = 0;
            for (var row = 0; row < body.MoonRows.Count; row++)
            {
                var count = body.MoonRows[row];
                var left = x - (count - 1) * MoonStep / 2f;
                var top = y + row * MoonStep;
                if (Event.current.type == EventType.Repaint)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var moon = body.Moons[next + i];
                        Fill(Around(left + i * MoonStep, top, MoonSize), moon.Value ? _skin.SmallRing : _skin.Disc, moon.Key);
                    }
                }
                next += count;
                if (body.MoreMoons != null && row == body.MoonRows.Count - 1)
                    GUI.Label(new Rect(left + count * MoonStep - 4f, top - 8f, 22f, LabelHeight), body.MoreMoons, _smallStyle);
            }
        }

        /// <summary>The summary line of the selected region and its survey. Returns where the line ends.</summary>
        private float DrawSummary(float y)
        {
            EnsureSkyStyles();
            if (_band.Strip == null) return y;
            // A level without sectors has no footer.
            if (_summaryTitle == null && _regionButton == null && !_band.Strip.SectorsOpen) return y;
            y += FooterGap;
            if (_summaryTitle == null && _regionButton == null)
            {
                // The line keeps its place, so choosing a sector does not move what is below.
                Line(new Rect(Padding, y, ContentWidth, ButtonHeight), ObservatoryText.SectorHint, _secondaryStyle);
                return y + ButtonHeight;
            }

            var right = Padding + ContentWidth;
            if (_regionButton != null)
            {
                // The cost and duration beside the button, or the reason it cannot be used.
                var reason = RegionReason;
                var note = reason ?? _regionCost ?? "";
                var noteWidth = WidthFor(note, _secondaryStyle);
                Line(new Rect(right - noteWidth, y, noteWidth, ButtonHeight), note, _secondaryStyle);
                var width = WidthFor(_regionContent.text, _skin.Skin.button) + 12f;
                var button = new Rect(right - noteWidth - Gap - width, y, width, ButtonHeight);
                if (GUI.Button(button, _regionContent, reason == null ? _skin.Skin.button : _skin.Disabled) &&
                    reason == null && ActivityController.Instance != null)
                {
                    if (_selectedSector == 0) ActivityController.Instance.StartSurvey();
                    else ActivityController.Instance.StartSectorSurvey(_selectedSector);
                    _nextPanel = 0f;
                }
                right = button.x - Gap;
            }

            var height = ButtonHeight;
            if (_summaryTitle != null)
            {
                var titleWidth = WidthFor(_summaryTitle, _titleStyle);
                Line(new Rect(Padding, y, titleWidth, ButtonHeight), _summaryTitle, _titleStyle);
                var left = Padding + titleWidth;
                height = Mathf.Max(height, HeightFor(_summary.text, _summaryStyle, right - left));
                var rect = new Rect(left, y, right - left, height);
                GUI.Label(rect, _summary, _summaryStyle);
                Measure(rect, _summary.text, _summaryStyle);
            }
            return y + height;
        }

        // The radius of a view from above, also the half-height of an orbit seen from outside; the planet's line.
        private float EyepieceRadius => (_eyepieceHeight - 38f) / 2f;
        private float EyepieceLineY => EyepieceRadius + 15f;

        private void SizeEyepiece(float room)
        {
            var height = Mathf.Floor(Mathf.Clamp(room, EyepieceMinHeight, EyepieceMaxHeight));
            if (height == _eyepieceHeight) return;
            _eyepieceHeight = height;
            _band.EyepiecePlaced = null;
        }

        /// <summary>
        /// Where a dot of the eyepiece goes. Offsets are Core's: shares of an orbit's half-width and half-height, which are
        /// equal in a view from above and flattened from outside.
        /// </summary>
        private Vector2 EyepieceSpot(Rect area, DrawnBody body)
        {
            var center = new Vector2(area.width / 2f, EyepieceLineY);
            return center + new Vector2(body.Offset.x * OrbitWidth(area), -body.Offset.y * EyepieceRadius);
        }

        private float OrbitWidth(Rect area) => _band.Eyepiece.FromAbove ? EyepieceRadius : area.width / 2f - EyepieceMargin;

        private void DrawOrbit(Vector2 center, float halfWidth, float halfHeight, Color color)
        {
            // Sized in screen pixels, with one more on each side for the line's soft edge.
            var s = Scale;
            var width = Mathf.RoundToInt(halfWidth * 2f * s) + 2;
            var height = Mathf.RoundToInt(halfHeight * 2f * s) + 2;
            var left = Mathf.Round(center.x * s - width / 2f) / s;
            var top = Mathf.Round(center.y * s - height / 2f) / s;
            Fill(new Rect(left, top, width / s, height / s), _skin.Ellipse(width, height), color);
        }

        private void DrawEyepiece(Rect area)
        {
            if (_band.Eyepiece == null) return;
            EnsureSkyStyles();
            GUI.Box(area, GUIContent.none, _skin.Cell);
            var caption = _band.Eyepiece.FromAbove ? ObservatoryText.SurroundingsCaption : ObservatoryText.EyepieceCaption;
            GUI.Label(new Rect(area.x, area.yMax - LabelHeight - 1f, area.width - 5f, LabelHeight), caption, _captionStyle);

            var center = area.position + new Vector2(area.width / 2f, EyepieceLineY);
            if (Event.current.type == EventType.Repaint)
            {
                // One orbit for each moon; with none, a small ring marks the field.
                foreach (var moon in _band.EyepieceMoons)
                {
                    var ring = moon.Offset.magnitude;
                    var shade = moon.Color * OrbitShade;
                    shade.a = 1f;
                    DrawOrbit(center, ring * OrbitWidth(area), ring * EyepieceRadius, shade);
                }
                if (_band.EyepieceMoons.Count == 0) DrawOrbit(center, EyepieceFieldSize / 2f, EyepieceFieldSize / 2f, ObservatorySkin.Separator);
                if (_band.EyepiecePlanet.Companions) Fill(Around(center.x, center.y, 28f), _skin.Halo, ObservatorySkin.Text);
                Fill(Around(center.x, center.y, 15f), _band.EyepiecePlanet.Shape == MarkShape.Hollow ? _skin.Ring : _skin.Disc,
                    _band.EyepiecePlanet.Color);
                foreach (var moon in _band.EyepieceMoons)
                {
                    var at = area.position + EyepieceSpot(area, moon);
                    if (moon.Sector == 1) Fill(Around(at.x, at.y, 14f), _skin.Ring, ObservatorySkin.Text);
                    Fill(Around(at.x, at.y, 8f), moon.Shape == MarkShape.Hollow ? _skin.SmallRing : _skin.Disc, moon.Color);
                }
            }

            PlaceEyepieceLabels(area);
            for (var i = 0; i <= _band.EyepieceMoons.Count; i++)
            {
                var body = i == 0 ? _band.EyepiecePlanet : _band.EyepieceMoons[i - 1];
                var at = area.position + EyepieceSpot(area, body);
                var box = _band.EyepiecePlaced[i];
                if (box.HasValue)
                {
                    BodyName(new Rect(area.x + (float)box.Value.Left, area.y + (float)box.Value.Top,
                        (float)box.Value.Width, LabelHeight), body, _bodyLabelStyle);
                }
                GUI.Label(Around(at.x, at.y, 14f), body.Tip, GUIStyle.none);
            }
        }

        private void PlaceEyepieceLabels(Rect area)
        {
            if (_band.EyepiecePlaced != null) return;
            // The planet chooses first, then a highlighted moon: bodies are listed in that order for the placement.
            var order = new List<int> { 0 };
            for (var i = 0; i < _band.EyepieceMoons.Count; i++)
            {
                if (_band.EyepieceMoons[i].Sector == 1) order.Insert(1, i + 1);
                else order.Add(i + 1);
            }
            var marks = new List<NamedMark>();
            foreach (var index in order)
            {
                var body = index == 0 ? _band.EyepiecePlanet : _band.EyepieceMoons[index - 1];
                body.LabelWidth = _bodyLabelStyle.CalcSize(body.Label).x;
                var at = EyepieceSpot(area, body);
                marks.Add(new NamedMark(at.x, at.y, index != 0 ? 6f : body.Companions ? 15f : 9f, body.LabelWidth, 13f));
            }
            var caption = new LabelBox(area.width - 80f, area.height - 17f, 80f, 17f);
            var placed = MarkLabels.Place(marks, area.width, area.height, new[] { caption });
            var result = new LabelBox?[order.Count];
            for (var i = 0; i < order.Count; i++) result[order[i]] = placed[i];
            _band.EyepiecePlaced = result;
        }

        /// <summary>The tooltip of the control under the mouse, above everything else in the window.</summary>
        private void DrawTooltip()
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(GUI.tooltip)) return;
            var style = _skin.Tooltip;
            if (GUI.tooltip != _tooltip.text)
            {
                _tooltip.text = GUI.tooltip;
                // A tooltip with the funds icon is one line when it fits; longer, it shows the mark in its place.
                var pieces = _funds.Pieces(_tooltip.text);
                var iconWidth = pieces != null ? _funds.WidthOf(pieces, style) + 1f : 0f;
                _tooltipPieces = pieces != null && iconWidth <= TooltipWidth ? pieces : null;
                var width = _tooltipPieces != null ? iconWidth : Mathf.Min(TooltipWidth, style.CalcSize(_tooltip).x + 1f);
                _tooltipSize = new Vector2(width, style.CalcHeight(_tooltip, width));
            }
            var mouse = Event.current.mousePosition;
            var x = Mathf.Clamp(mouse.x + 14f, 4f, Mathf.Max(4f, _windowRect.width - _tooltipSize.x - 4f));
            var y = mouse.y + 18f;
            if (y + _tooltipSize.y > _windowRect.height - 4f) y = Mathf.Max(4f, mouse.y - _tooltipSize.y - 8f);
            var rect = new Rect(x, y, _tooltipSize.x, _tooltipSize.y);
            if (_tooltipPieces == null)
            {
                GUI.Label(rect, _tooltip, style);
                return;
            }
            GUI.Label(rect, GUIContent.none, style);
            _funds.DrawPieces(rect, _tooltipPieces, style);
        }
    }
}
