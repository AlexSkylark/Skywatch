using System;
using System.Collections.Generic;
using Skywatch.Core.Sectors;
using UnityEngine;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>A body as drawn: its colour and cached texts, so OnGUI allocates nothing.</summary>
    internal sealed class DrawnBody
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

    /// <summary>
    /// What the sky band and the eyepiece show (docs/specs/v0.1-sky-sectors.md): positions, faint companions, the strip's
    /// marks and the eyepiece view of the selected body, with the label layouts the drawing caches for them. Computed when the
    /// window refreshes (a change, a new level, a new game day) and moved along while time runs fast, never per frame.
    /// </summary>
    internal sealed class SkyBand
    {
        private const float TickSeconds = 0.2f;
        private const double TickGameSeconds = 3600;

        // What the last full refresh used, kept to move the marks without recomputing the rest.
        private Sky _sky;
        private double _positionsAt;
        private float _nextTick;
        private readonly Dictionary<string, Color> _bodyColors = new Dictionary<string, Color>(StringComparer.Ordinal);
        private double _day = double.NaN;
        private int _level;

        public SkyPositions Positions { get; private set; }
        public SkyInput Input { get; private set; }
        public SkyStrip Strip { get; private set; }
        public ICollection<string> Companions { get; private set; } = new List<string>();

        /// <summary>What each listed body says about undiscovered moons; null if it could not be computed.</summary>
        public IDictionary<string, CompanionSign> Signs { get; private set; }

        /// <summary>Set when something changed; the next refresh recomputes everything.</summary>
        public bool Stale { get; private set; } = true;

        public string Title { get; private set; }

        /// <summary>The strip's marks, in strip order.</summary>
        public List<DrawnBody> Bodies { get; } = new List<DrawnBody>();

        // Label layouts, computed by the drawing on first need and dropped here whenever what they place changes.
        public IList<PlacedLabel> Placed;
        public int PlacedSector;
        public IList<LabelBox?> EyepiecePlaced;

        public EyepieceView Eyepiece { get; private set; }
        public DrawnBody EyepiecePlanet { get; private set; }
        public List<DrawnBody> EyepieceMoons { get; } = new List<DrawnBody>();

        public void MarkStale() => Stale = true;

        /// <summary>Positions, companions and the strip for "now"; each part fails on its own.</summary>
        public void Refresh(SkywatchScenario scenario, Sky sky, IList<string> catalog, double now, bool discoveryOff)
        {
            var day = Math.Floor(now / Math.Max(1, KSPUtil.dateTimeFormatter.Day));
            var level = scenario.Observatory.Level;
            if (!Stale && day == _day && level == _level) return;
            Stale = false;
            _day = day;
            _level = level;
            Clear();
            if (discoveryOff) return;

            var capability = KscObservatory.Current().Capability;
            try
            {
                Signs = FaintCompanions.Signs(catalog, SkyCompanions.Request(sky, scenario, now, capability.Reach));
                Companions = FaintCompanions.Marked(Signs);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Faint companions");
            }

            try
            {
                Positions = SkyPositions.At(sky, scenario, now);
                if (Positions.Map == null) return;
                Input = new SkyInput
                {
                    Ledger = scenario.Ledger,
                    Hierarchy = scenario.Hierarchy,
                    Descriptors = sky.System.Bodies,
                    Map = Positions.Map,
                    Companions = Companions,
                    SectorsOpen = capability.Supports(Core.Observation.ObservationTypes.SectorSurvey),
                    History = scenario.Observatory.History,
                };
                Strip = SkyStrip.Build(Input);
                _sky = sky;
                _positionsAt = now;
                CacheStrip(sky);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Sky strip");
                Strip = null;
                Bodies.Clear();
            }
        }

        /// <summary>
        /// Moves the marks to where the bodies are now while time runs fast. Faint companions, hints and colours stay as
        /// the last full refresh left them. Called from Update, never from OnGUI.
        /// </summary>
        public void FollowTime()
        {
            if (Strip == null || Input == null || _sky == null || Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + TickSeconds;
            var scenario = SkywatchScenario.Instance;
            var now = Planetarium.GetUniversalTime();
            if (scenario == null || Math.Abs(now - _positionsAt) < TickGameSeconds) return;

            try
            {
                var positions = SkyPositions.At(_sky, scenario, now);
                if (positions.Map == null) return;
                _positionsAt = now;
                Positions = positions;
                Input.Map = positions.Map;
                Strip = SkyStrip.Build(Input);
                Bodies.Clear();
                Placed = null;
                CacheStrip(_sky);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Sky positions");
                _sky = null; // no retry until the next full refresh
            }
        }

        public void Clear()
        {
            _sky = null;
            _bodyColors.Clear();
            Companions = new List<string>();
            Signs = null;
            Positions = null;
            Input = null;
            Strip = null;
            Bodies.Clear();
            Placed = null;
        }

        private Color ColorOf(Sky sky, string name, bool star)
        {
            if (_bodyColors.TryGetValue(name, out var color)) return color;
            color = star ? SkyColors.Star(sky.Body(name)) : SkyColors.Body(sky.Body(name));
            _bodyColors[name] = color;
            return color;
        }

        private void CacheStrip(Sky sky)
        {
            foreach (var mark in Strip.Marks)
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
                Bodies.Add(drawn);
            }

            Title = ObservatoryText.SkyTitle(ReportText.Name(sky.Home.bodyName));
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

        /// <summary>No eyepiece until the next one is built (the selection changed).</summary>
        public void ForgetEyepiece()
        {
            Eyepiece = null;
            EyepiecePlaced = null;
        }

        public void BuildEyepiece(Sky sky, string body, bool discoveryOff)
        {
            Eyepiece = null;
            EyepiecePlanet = null;
            EyepieceMoons.Clear();
            EyepiecePlaced = null;
            if (discoveryOff || Input == null || Positions == null) return;
            try
            {
                Eyepiece = EyepieceView.Build(Input, body, Positions.Position);
                if (Eyepiece == null) return;
                EyepiecePlanet = Drawn(Eyepiece.Planet, Eyepiece.PlanetHollow ? MarkShape.Hollow : MarkShape.Filled,
                    SkyColors.Body(sky.Body(Eyepiece.Planet)), Eyepiece.Companions);
                EyepiecePlanet.Tip = new GUIContent("", EyepiecePlanet.Label.text);
                EyepiecePlanet.Offset = Vector2.zero;
                foreach (var moon in Eyepiece.Moons)
                {
                    var drawn = Drawn(moon.Name, moon.Hollow ? MarkShape.Hollow : MarkShape.Filled,
                        SkyColors.Body(sky.Body(moon.Name)), false);
                    drawn.Offset = new Vector2((float)moon.X, (float)moon.Y);
                    drawn.Sector = moon.Highlighted ? 1 : 0;
                    drawn.Tip = new GUIContent("", drawn.Label.text);
                    EyepieceMoons.Add(drawn);
                }
                if (!Eyepiece.FromAbove)
                {
                    var offsets = new List<double>();
                    foreach (var moon in Eyepiece.Moons) offsets.Add(moon.X);
                    var spaced = EyepieceSpacing.Schematic(offsets);
                    for (var i = 0; i < EyepieceMoons.Count; i++)
                        EyepieceMoons[i].Offset = new Vector2((float)spaced[i].X, (float)spaced[i].Y);
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "Eyepiece view");
                Eyepiece = null;
            }
        }
    }
}
