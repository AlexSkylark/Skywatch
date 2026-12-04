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
        private const float SkyTitleHeight = 20f;
        private const float FooterGap = 3f;
        private const float TooltipWidth = 320f;

        private readonly SkyBand _band = new SkyBand();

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

        private float _eyepieceHeight = EyepieceMaxHeight;

        private GUIStyle _smallStyle;
        private GUIStyle _numberStyle;
        private GUIStyle _bodyLabelStyle;
        private GUIStyle _starLabelStyle;
        private GUIStyle _summaryStyle;
        private GUIStyle _captionStyle;

        private readonly GUIContent _tooltip = new GUIContent();
        private Vector2 _tooltipSize;

        internal SkyStrip Strip => _band.Strip;

        /// <summary>
        /// Every body the band and the eyepiece are drawing now, other than the home planet, which is always shown (the
        /// self-tests read these).
        /// </summary>
        internal IEnumerable<string> DrawnNames
        {
            get
            {
                foreach (var body in _band.Bodies) yield return body.Name;
                if (_band.Eyepiece == null) yield break;
                if (_band.EyepiecePlanet.Name != _band.Strip?.HomePlanet) yield return _band.EyepiecePlanet.Name;
                foreach (var moon in _band.EyepieceMoons) yield return moon.Name;
            }
        }
        internal EyepieceView Eyepiece => _band.Eyepiece;
        internal ICollection<string> Companions => _band.Companions;
        internal int SelectedSector => _selectedSector;
        internal IList<string> RegionLines => _regionLines;
        internal string RegionButton => _regionButton;
        internal string HistoryText => _historyText;
        internal string RegionReason => _selectedSector == 0 ? _status.SurveyReason : _sectorReason;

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
                if (_band.Strip != null && !_band.Strip.SectorsOpen)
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
                if (_band.Strip != null) AddSectorKnown(_selectedSector);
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
            foreach (var star in _band.Strip.StarsIn(sector))
                _regionLines.Add(ObservatoryText.StarInSector(ReportText.Name(star.Name)));

            var entries = new List<string>();
            foreach (var planet in _band.Strip.PlanetsIn(sector))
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

    }
}
