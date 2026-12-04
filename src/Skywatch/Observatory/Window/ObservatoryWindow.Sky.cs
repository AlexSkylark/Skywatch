using System;
using System.Collections.Generic;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using UnityEngine;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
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
                var line = scenario.Observatory.History.Line(key, scenario.Ledger, scenario.Seen,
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
    }
}
