using System;
using System.Collections.Generic;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The sky (docs/specs/v0.1-sky-sectors.md): the band of 8 sectors, the summary line of
    /// the selected region and the eyepiece view. Core decides everything that is shown; the positions and marks are
    /// computed when the window refreshes (a change, a new level, a new game day), never per frame.
    /// </summary>
    internal sealed partial class ObservatoryWindow
    {
        private const float BandHeight = 118f;
        // Heights inside the band, from its top.
        private const float EclipticY = 52f;
        private const float AboveLabelY = 24f;
        // The first row of moon marks; the name goes under the last one.
        private const float MoonRowY = 66f;
        private const float BelowLabelY = 72f;
        private const float LongitudeY = 101f;
        private const float DotSize = 12f;
        private const float StarSize = 18f;
        private const float GlowRadiusSize = 46f;
        private const float HaloSize = 24f;
        private const float MoonSize = 8f;
        private const float MoonStep = 9f;
        private const float LabelHeight = 16f;
        private const float OppositionWidth = 62f;
        private const float EyepieceWidth = 200f;
        // The eyepiece gives up height, down to the minimum, when the details under it need the room.
        private const float EyepieceMaxHeight = 170f;
        private const float EyepieceMinHeight = 130f;
        private const float EyepieceMargin = 14f;
        private const float EyepieceFieldSize = 52f;
        // An orbit is drawn in its moon's colour, this much darker.
        private const float OrbitShade = 0.65f;
        // While time warps, the band's positions follow it: at most this often, and only after this much game time.
        private const float SkyTickSeconds = 0.2f;
        private const double SkyTickGameSeconds = 3600;
        private const float SkyTitleHeight = 20f;
        private const float FooterGap = 3f;
        private const float TooltipWidth = 320f;

        /// <summary>A body as drawn: its colour and cached texts, so OnGUI allocates nothing.</summary>
        private sealed class DrawnBody
        {
            public string Name;
            public GUIContent Label;
            public GUIContent Tip;
            public Color Color;
            public MarkShape Shape;
            public float LabelWidth = -1f;
            // Eyepiece only: the dot's place in the box, −1 to 1.
            public Vector2 Offset;
            public bool Companions;
            public float Fraction;
            public int Sector;
            public readonly List<KeyValuePair<Color, bool>> Moons = new List<KeyValuePair<Color, bool>>();
            public string MoreMoons;
            // How many of the moon marks go in each row.
            public IList<int> MoonRows;
        }

        private SkyPositions _skyPositions;
        private SkyInput _skyInput;
        private SkyStrip _strip;
        private ICollection<string> _companions = new List<string>();
        // What each listed body says about undiscovered moons; null if it could not be computed.
        private IDictionary<string, CompanionSign> _signs;
        private bool _skyStale = true;
        // What the last full refresh used, kept to move the marks without recomputing the rest.
        private Sky _sky;
        private double _positionsAt;
        private float _nextSkyTick;
        private string _skyTitle;
        private readonly Dictionary<string, Color> _bodyColors = new Dictionary<string, Color>(StringComparer.Ordinal);
        private double _skyDay = double.NaN;
        private int _skyLevel;

        private readonly List<DrawnBody> _stripBodies = new List<DrawnBody>();
        private IList<PlacedLabel> _placed;
        private int _placedSector;

        // 0 is no sector (the default on open).
        private int _selectedSector;

        // The parts of the summary line, and the full history sentence shown as its tooltip.
        private readonly List<string> _regionLines = new List<string>();
        private readonly GUIContent _summary = new GUIContent();
        private string _summaryTitle;
        private readonly GUIContent _regionContent = new GUIContent();
        private string _regionCost;
        private string _historyText;
        private string _regionButton;
        private string _regionDetail;
        private string _sectorReason;
        private string _sectorsClosed;

        private EyepieceView _eyepiece;
        private float _eyepieceHeight = EyepieceMaxHeight;
        private DrawnBody _eyepiecePlanet;
        private readonly List<DrawnBody> _eyepieceMoons = new List<DrawnBody>();
        private IList<LabelBox?> _eyepiecePlaced;

        private GUIStyle _smallStyle;
        private GUIStyle _numberStyle;
        private GUIStyle _bodyLabelStyle;
        private GUIStyle _starLabelStyle;
        private GUIStyle _summaryStyle;
        private GUIStyle _captionStyle;

        private readonly GUIContent _tooltip = new GUIContent();
        private Vector2 _tooltipSize;

        internal SkyStrip Strip => _strip;

        /// <summary>
        /// Every body the band and the eyepiece are drawing now, other than the home planet, which is always shown (the
        /// self-tests read these).
        /// </summary>
        internal IEnumerable<string> DrawnNames
        {
            get
            {
                foreach (var body in _stripBodies) yield return body.Name;
                if (_eyepiece == null) yield break;
                if (_eyepiecePlanet.Name != _strip?.HomePlanet) yield return _eyepiecePlanet.Name;
                foreach (var moon in _eyepieceMoons) yield return moon.Name;
            }
        }
        internal EyepieceView Eyepiece => _eyepiece;
        internal ICollection<string> Companions => _companions;
        internal int SelectedSector => _selectedSector;
        internal IList<string> RegionLines => _regionLines;
        internal string RegionButton => _regionButton;
        internal string HistoryText => _historyText;
        internal string RegionReason => _selectedSector == 0 ? _surveyReason : _sectorReason;

        /// <summary>Why a sector survey cannot start now, or null.</summary>
        internal string SectorReason => _sectorReason;

        /// <summary>Selects the surroundings (0) or a sector, as a click would.</summary>
        internal void SelectRegion(int sector)
        {
            _selectedSector = SectorGrid.IsValid(sector) ? sector : 0;
            if (_selectedSector == 0) SelectHomePlanet();
            RefreshPanel();
        }

        /// <summary>Shows the home planet's details, where its surroundings are surveyed.</summary>
        private void SelectHomePlanet()
        {
            try
            {
                var planet = ActivityController.HomePlanet(SkywatchScenario.Instance);
                if (planet != null) _selected = planet;
                _nextPanel = 0f;
            }
            catch (Exception e)
            {
                Log.Exception(e, "Home planet selection");
            }
        }

        /// <summary>Positions, companions and the strip for "now"; each part fails on its own.</summary>
        private void RefreshSky(SkywatchScenario scenario, Sky sky, IList<string> catalog, double now)
        {
            var day = Math.Floor(now / Math.Max(1, KSPUtil.dateTimeFormatter.Day));
            var level = scenario.Observatory.Level;
            if (!_skyStale && day == _skyDay && level == _skyLevel) return;
            _skyStale = false;
            _skyDay = day;
            _skyLevel = level;
            ClearSky();
            if (_discoveryOff) return;

            var capability = KscObservatory.Current().Capability;
            try
            {
                _signs = FaintCompanions.Signs(catalog, SkyCompanions.Request(sky, scenario, now, capability.Reach));
                _companions = FaintCompanions.Marked(_signs);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Faint companions");
            }

            try
            {
                _skyPositions = SkyPositions.At(sky, scenario, now);
                if (_skyPositions.Map == null) return;
                _skyInput = new SkyInput
                {
                    Ledger = scenario.Ledger,
                    Hierarchy = scenario.Hierarchy,
                    Descriptors = sky.System.Bodies,
                    Map = _skyPositions.Map,
                    Companions = _companions,
                    SectorsOpen = capability.Supports(Core.Observation.ObservationTypes.SectorSurvey),
                    History = scenario.Observatory.History,
                };
                _strip = SkyStrip.Build(_skyInput);
                _sky = sky;
                _positionsAt = now;
                CacheStrip(sky);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Sky strip");
                _strip = null;
                _stripBodies.Clear();
            }
        }

        /// <summary>
        /// Moves the marks to where the bodies are now while time runs fast. Faint companions, hints and colours stay as
        /// the last full refresh left them. Called from Update, never from OnGUI.
        /// </summary>
        private void FollowTime()
        {
            if (_strip == null || _skyInput == null || _sky == null || Time.unscaledTime < _nextSkyTick) return;
            _nextSkyTick = Time.unscaledTime + SkyTickSeconds;
            var scenario = SkywatchScenario.Instance;
            var now = Planetarium.GetUniversalTime();
            if (scenario == null || Math.Abs(now - _positionsAt) < SkyTickGameSeconds) return;

            try
            {
                var positions = SkyPositions.At(_sky, scenario, now);
                if (positions.Map == null) return;
                _positionsAt = now;
                _skyPositions = positions;
                _skyInput.Map = positions.Map;
                _strip = SkyStrip.Build(_skyInput);
                _stripBodies.Clear();
                _placed = null;
                CacheStrip(_sky);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Sky positions");
                _sky = null; // no retry until the next full refresh
            }
        }

        private Color ColorOf(Sky sky, string name, bool star)
        {
            if (_bodyColors.TryGetValue(name, out var color)) return color;
            color = star ? SkyColors.Star(sky.Body(name)) : SkyColors.Body(sky.Body(name));
            _bodyColors[name] = color;
            return color;
        }

        private void ClearSky()
        {
            _sky = null;
            _bodyColors.Clear();
            _companions = new List<string>();
            _signs = null;
            _skyPositions = null;
            _skyInput = null;
            _strip = null;
            _stripBodies.Clear();
            _placed = null;
        }

        private void CacheStrip(Sky sky)
        {
            foreach (var mark in _strip.Marks)
            {
                var drawn = Drawn(mark.Name, mark.Shape, ColorOf(sky, mark.Name, mark.Shape == MarkShape.Star),
                    mark.Companions);
                drawn.Fraction = (float)mark.Fraction;
                drawn.Sector = mark.Sector;
                for (var i = 0; i < mark.DrawnMoons; i++)
                    drawn.Moons.Add(new KeyValuePair<Color, bool>(ColorOf(sky, mark.Moons[i].Name, false), mark.Moons[i].Hollow));
                drawn.MoonRows = SkyStrip.MoonRows(mark.DrawnMoons);
                if (mark.MoreMoons > 0) drawn.MoreMoons = "+" + mark.MoreMoons;
                drawn.Tip = new GUIContent("", ObservatoryText.SkyTooltip(drawn.Label.text, Names(mark.Moons), mark.Companions));
                _stripBodies.Add(drawn);
            }

            _skyTitle = ObservatoryText.SkyTitle(ReportText.Name(sky.Home.bodyName));
        }

        private static DrawnBody Drawn(string name, MarkShape shape, Color color, bool companions) => new DrawnBody
        {
            Name = name,
            Label = new GUIContent(ReportText.Name(name)),
            Shape = shape,
            Color = color,
            Companions = companions,
        };

        private static List<string> Names(IList<MoonMark> moons)
        {
            var names = new List<string>();
            foreach (var moon in moons) names.Add(ReportText.Name(moon.Name));
            return names;
        }

        /// <summary>The line under the band: what is known in the selected region, its history and its survey.</summary>
        private void RefreshRegion(SkywatchScenario scenario)
        {
            _regionLines.Clear();
            _summary.text = "";
            _summary.tooltip = "";
            _summaryTitle = null;
            _regionContent.text = "";
            _regionContent.tooltip = "";
            _regionCost = null;
            _historyText = null;
            _regionButton = null;
            _regionDetail = null;
            _sectorReason = null;
            _sectorsClosed = null;
            if (scenario == null || scenario.Observatory == null || _discoveryOff) return;

            try
            {
                _sectorReason = ActivityController.WhyNotSector(scenario);
                var level = SurveyStartRules.FirstSectorLevel(SettingsLoader.Current);
                if (_strip != null && !_strip.SectorsOpen)
                {
                    _selectedSector = 0;
                    if (level > 0) _sectorsClosed = ObservatoryText.SectorsOpenAt(level);
                }

                // The surroundings have no summary: they are in the home planet's details.
                if (_selectedSector == 0) return;

                var running = scenario.Observatory.ActivityOf(KscObservatory.Id);
                if (running == null || running.Kind != ActivityKinds.SurveySector ||
                    running.Region != SectorKeys.Region(_selectedSector))
                {
                    var cost = ActivityController.SurveyCost(scenario);
                    var seconds = ActivityController.SurveyDurationSeconds(scenario);
                    _regionButton = ObservatoryText.SurveySectorButton(_selectedSector);
                    _regionDetail = ObservatoryText.SurveyCostAndDuration(cost, seconds);
                    _regionContent.text = _regionButton;
                    _regionContent.tooltip = _regionDetail;
                    _regionCost = ObservatoryText.ShortCost(cost, seconds);
                }

                _regionLines.Add(ObservatoryText.SectorTitle(_selectedSector));
                if (_strip != null) AddSectorKnown(_selectedSector);
                AddHistory(scenario, SectorKeys.History(_selectedSector));
                _summaryTitle = ObservatoryText.SectorName(_selectedSector);
                var all = string.Join(ObservatoryText.Separator, _regionLines.ToArray());
                _summary.text = all.Substring(_summaryTitle.Length);
                _summary.tooltip = _historyText ?? "";
            }
            catch (Exception e)
            {
                Log.Exception(e, "Sky region details");
            }
        }

        private void AddSectorKnown(int sector)
        {
            foreach (var star in _strip.StarsIn(sector))
                _regionLines.Add(ObservatoryText.StarInSector(ReportText.Name(star.Name)));

            var entries = new List<string>();
            foreach (var planet in _strip.PlanetsIn(sector))
            {
                var entry = ObservatoryText.WithCompanions(ReportText.Name(planet.Name), planet.Companions);
                var moons = new List<string>();
                foreach (var moon in planet.Moons)
                    moons.Add(ObservatoryText.WithCompanions(ReportText.Name(moon.Name), moon.Companions));
                if (moons.Count > 0) entry += ObservatoryText.MoonsSeparator + Loc.Join(moons);
                entries.Add(entry);
            }
            _regionLines.Add(ObservatoryText.KnownHere(Loc.JoinWith(entries, ObservatoryText.EntrySeparator)));
        }

        private void AddHistory(SkywatchScenario scenario, string key)
        {
            try
            {
                var line = scenario.Observatory.History.Line(key, scenario.Ledger, scenario.Hierarchy,
                    Planetarium.GetUniversalTime(), KSPUtil.dateTimeFormatter.Day);
                _historyText = ObservatoryText.History(line);
                _regionLines.Add(line == null
                    ? ObservatoryText.NeverSurveyedShort
                    : ObservatoryText.LastSurveyed(line.DaysAgo));
            }
            catch (Exception e)
            {
                Log.Exception(e, "Region history");
            }
        }

        private void RefreshEyepiece(Sky sky, string body)
        {
            _eyepiece = null;
            _eyepiecePlanet = null;
            _eyepieceMoons.Clear();
            _eyepiecePlaced = null;
            if (_discoveryOff || _skyInput == null || _skyPositions == null) return;
            try
            {
                _eyepiece = EyepieceView.Build(_skyInput, body, _skyPositions.Position);
                if (_eyepiece == null) return;
                _eyepiecePlanet = Drawn(_eyepiece.Planet, _eyepiece.PlanetHollow ? MarkShape.Hollow : MarkShape.Filled,
                    SkyColors.Body(sky.Body(_eyepiece.Planet)), _eyepiece.Companions);
                _eyepiecePlanet.Tip = new GUIContent("", _eyepiecePlanet.Label.text);
                _eyepiecePlanet.Offset = Vector2.zero;
                foreach (var moon in _eyepiece.Moons)
                {
                    var drawn = Drawn(moon.Name, moon.Hollow ? MarkShape.Hollow : MarkShape.Filled,
                        SkyColors.Body(sky.Body(moon.Name)), false);
                    drawn.Offset = new Vector2((float)moon.X, (float)moon.Y);
                    drawn.Sector = moon.Highlighted ? 1 : 0;
                    drawn.Tip = new GUIContent("", drawn.Label.text);
                    _eyepieceMoons.Add(drawn);
                }
                if (!_eyepiece.FromAbove)
                {
                    var offsets = new List<double>();
                    foreach (var moon in _eyepiece.Moons) offsets.Add(moon.X);
                    var spaced = EyepieceSpacing.Schematic(offsets);
                    for (var i = 0; i < _eyepieceMoons.Count; i++)
                        _eyepieceMoons[i].Offset = new Vector2((float)spaced[i].X, (float)spaced[i].Y);
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "Eyepiece view");
                _eyepiece = null;
            }
        }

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
            if (_strip == null) return y;
            Line(new Rect(Padding, y, ContentWidth, SkyTitleHeight), _skyTitle, _sectionStyle);
            y += SkyTitleHeight + 10f;
            var sky = new Rect(Padding, y, ContentWidth, BandHeight);
            var sector = sky.width / SectorGrid.Count;
            if (_strip.SectorsOpen)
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
            if (!_strip.SectorsOpen) GUI.color = ObservatorySkin.ClosedContent * previous;
            for (var i = 0; i < SectorGrid.Count; i++)
            {
                var x = sky.x + i * sector + 4f;
                GUI.Label(new Rect(x, sky.y + 2f, sector - 4f, LabelHeight),
                    _strip.SectorHint(i + 1) ? HintNumbers[i] : Numbers[i], _numberStyle);
                GUI.Label(new Rect(x, sky.y + LongitudeY, sector - 4f, LabelHeight), Longitudes[i], _numberStyle);
            }
            DrawMarks(sky);
            GUI.color = previous;
            if (!_strip.SectorsOpen && _sectorsClosed != null) DrawClosedNotice(sky);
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

            for (var i = 0; i < _stripBodies.Count; i++)
            {
                var body = _stripBodies[i];
                if (body.Shape != MarkShape.Star || !_strip.SectorsOpen) continue;
                Fill(new Rect(sky.x + (body.Sector - 1) * sector, sky.y, sector, sky.height), _skin.Pixel,
                    ObservatorySkin.StarSectorTint);
            }

            if (!_strip.SectorsOpen)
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

            if (_strip.AntiStar.HasValue)
            {
                var x = Snap(sky.x + (float)(_strip.AntiStar.Value / 360) * sky.width, scale);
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
            if (_strip.AntiStar.HasValue)
            {
                var sector = sky.width / SectorGrid.Count;
                var x = (float)(_strip.AntiStar.Value / 360) * sky.width;
                var start = Mathf.Floor(x / sector) * sector;
                var left = Mathf.Clamp(x - OppositionWidth / 2f, start + 22f, start + sector - OppositionWidth);
                GUI.Label(new Rect(sky.x + left, sky.y + 2f, OppositionWidth, LabelHeight), ObservatoryText.Opposition,
                    _numberStyle);
            }

            for (var i = 0; i < _stripBodies.Count; i++)
            {
                var body = _stripBodies[i];
                // A body at either end of the band stays whole.
                var x = Mathf.Clamp(sky.x + body.Fraction * sky.width, sky.x + StarSize / 2f, sky.xMax - StarSize / 2f);
                if (Event.current.type == EventType.Repaint) DrawBody(body, x, sky.y + EclipticY);
                DrawMoons(body, x, sky.y + MoonRowY);
                var label = _placed[i];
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
            if (_placed != null && _placed.Count == _stripBodies.Count && _placedSector == _selectedSector) return;
            var labels = new List<StripLabel>();
            foreach (var body in _stripBodies)
            {
                if (body.LabelWidth < 0f)
                {
                    var style = body.Shape == MarkShape.Star ? _starLabelStyle : _bodyLabelStyle;
                    body.LabelWidth = style.CalcSize(body.Label).x;
                }
                labels.Add(new StripLabel(body.Fraction * width, body.LabelWidth + 4f, body.Sector));
            }
            _placed = StripLabels.Place(labels, width, _selectedSector);
            _placedSector = _selectedSector;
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
            if (_strip == null) return y;
            // A level without sectors has no footer.
            if (_summaryTitle == null && _regionButton == null && !_strip.SectorsOpen) return y;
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

        /// <summary>A button that stays opaque and grey when it cannot be used.</summary>
        private bool SkinButton(Rect rect, string label, bool enabled)
        {
            if (enabled) return GUI.Button(rect, label);
            GUI.Button(rect, label, _skin.Disabled);
            return false;
        }

        // The radius of a view from above, also the half-height of an orbit seen from outside; the planet's line.
        private float EyepieceRadius => (_eyepieceHeight - 38f) / 2f;
        private float EyepieceLineY => EyepieceRadius + 15f;

        private void SizeEyepiece(float room)
        {
            var height = Mathf.Floor(Mathf.Clamp(room, EyepieceMinHeight, EyepieceMaxHeight));
            if (height == _eyepieceHeight) return;
            _eyepieceHeight = height;
            _eyepiecePlaced = null;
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

        private float OrbitWidth(Rect area) => _eyepiece.FromAbove ? EyepieceRadius : area.width / 2f - EyepieceMargin;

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
            if (_eyepiece == null) return;
            EnsureSkyStyles();
            GUI.Box(area, GUIContent.none, _skin.Cell);
            var caption = _eyepiece.FromAbove ? ObservatoryText.SurroundingsCaption : ObservatoryText.EyepieceCaption;
            GUI.Label(new Rect(area.x, area.yMax - LabelHeight - 1f, area.width - 5f, LabelHeight), caption, _captionStyle);

            var center = area.position + new Vector2(area.width / 2f, EyepieceLineY);
            if (Event.current.type == EventType.Repaint)
            {
                // One orbit for each moon; with none, a small ring marks the field.
                foreach (var moon in _eyepieceMoons)
                {
                    var ring = moon.Offset.magnitude;
                    var shade = moon.Color * OrbitShade;
                    shade.a = 1f;
                    DrawOrbit(center, ring * OrbitWidth(area), ring * EyepieceRadius, shade);
                }
                if (_eyepieceMoons.Count == 0) DrawOrbit(center, EyepieceFieldSize / 2f, EyepieceFieldSize / 2f, ObservatorySkin.Separator);
                if (_eyepiecePlanet.Companions) Fill(Around(center.x, center.y, 28f), _skin.Halo, ObservatorySkin.Text);
                Fill(Around(center.x, center.y, 15f), _eyepiecePlanet.Shape == MarkShape.Hollow ? _skin.Ring : _skin.Disc,
                    _eyepiecePlanet.Color);
                foreach (var moon in _eyepieceMoons)
                {
                    var at = area.position + EyepieceSpot(area, moon);
                    if (moon.Sector == 1) Fill(Around(at.x, at.y, 14f), _skin.Ring, ObservatorySkin.Text);
                    Fill(Around(at.x, at.y, 8f), moon.Shape == MarkShape.Hollow ? _skin.SmallRing : _skin.Disc, moon.Color);
                }
            }

            PlaceEyepieceLabels(area);
            for (var i = 0; i <= _eyepieceMoons.Count; i++)
            {
                var body = i == 0 ? _eyepiecePlanet : _eyepieceMoons[i - 1];
                var at = area.position + EyepieceSpot(area, body);
                var box = _eyepiecePlaced[i];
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
            if (_eyepiecePlaced != null) return;
            // The planet chooses first, then a highlighted moon: bodies are listed in that order for the placement.
            var order = new List<int> { 0 };
            for (var i = 0; i < _eyepieceMoons.Count; i++)
            {
                if (_eyepieceMoons[i].Sector == 1) order.Insert(1, i + 1);
                else order.Add(i + 1);
            }
            var marks = new List<NamedMark>();
            foreach (var index in order)
            {
                var body = index == 0 ? _eyepiecePlanet : _eyepieceMoons[index - 1];
                body.LabelWidth = _bodyLabelStyle.CalcSize(body.Label).x;
                var at = EyepieceSpot(area, body);
                marks.Add(new NamedMark(at.x, at.y, index != 0 ? 6f : body.Companions ? 15f : 9f, body.LabelWidth, 13f));
            }
            var caption = new LabelBox(area.width - 80f, area.height - 17f, 80f, 17f);
            var placed = MarkLabels.Place(marks, area.width, area.height, new[] { caption });
            var result = new LabelBox?[order.Count];
            for (var i = 0; i < order.Count; i++) result[order[i]] = placed[i];
            _eyepiecePlaced = result;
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
                var pieces = Pieces(_tooltip.text);
                var iconWidth = pieces != null ? WidthOf(pieces, style) + 1f : 0f;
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
            DrawPieces(rect, _tooltipPieces, style);
        }
    }
}
