using System;
using System.Collections.Generic;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Sectors
{
    /// <summary>State is in the shape, so colour is never the only cue.</summary>
    public enum MarkShape
    {
        /// <summary>A filled dot in the star's colour.</summary>
        Star = 0,

        /// <summary>Resolved: the orbit is known, the body not yet seen.</summary>
        Hollow = 1,

        /// <summary>Surveyed or Characterized.</summary>
        Filled = 2,
    }

    public sealed class MoonMark
    {
        public MoonMark(string name, bool hollow, bool companions = false)
        {
            Name = name;
            Hollow = hollow;
            Companions = companions;
        }

        public string Name { get; }
        public bool Hollow { get; }

        /// <summary>The moon has faint companions of its own.</summary>
        public bool Companions { get; }
    }

    /// <summary>One star or system body drawn on the strip, with its known moons.</summary>
    public sealed class SkyMark
    {
        public SkyMark(string name, double longitude, MarkShape shape, bool companions, IList<MoonMark> moons)
        {
            Name = name;
            Longitude = longitude;
            Shape = shape;
            Companions = companions;
            Moons = moons;
        }

        public string Name { get; }
        public double Longitude { get; }

        /// <summary>Horizontal position: 0 at the left edge of sector 1, 1 at the right edge of sector 8.</summary>
        public double Fraction => Longitude / 360;

        public int Sector => SectorGrid.Of(Longitude);
        public MarkShape Shape { get; }
        public bool Companions { get; }

        /// <summary>Every known moon, in catalog order; moons of moons included.</summary>
        public IList<MoonMark> Moons { get; }

        /// <summary>How many moon marks are drawn; the rest are summed up as "+N".</summary>
        public int DrawnMoons => Math.Min(Moons.Count, SkyStrip.MoonMarkCap);

        public int MoreMoons => Moons.Count - DrawnMoons;
    }

    /// <summary>What the sky view is built from.</summary>
    public sealed class SkyInput
    {
        public DiscoveryLedger Ledger { get; set; }
        public BodyHierarchy Hierarchy { get; set; }
        public IList<BodyDescriptor> Descriptors { get; set; }
        public SectorMap Map { get; set; }

        /// <summary>Bodies marked with faint companions.</summary>
        public ICollection<string> Companions { get; set; }

        /// <summary>The instrument's level surveys sectors.</summary>
        public bool SectorsOpen { get; set; }

        /// <summary>Null: no hints.</summary>
        public RegionHistory History { get; set; }
    }

    /// <summary>
    /// The Sky section's model (docs/specs/v0.1-sky-sectors.md, "Sky section"). Only bodies visible Resolved or above
    /// are ever in it, and nothing of the home system is on the strip.
    /// </summary>
    public sealed class SkyStrip
    {
        /// <summary>Moon marks drawn under a body: two rows of three.</summary>
        public const int MoonMarkCap = 6;

        private const int MoonsInRow = 3;

        /// <summary>
        /// How many moon marks go in each row, top first: rows of two or three, as even as can be; one alone only when
        /// there is only one.
        /// </summary>
        public static IList<int> MoonRows(int count)
        {
            var rows = new List<int>();
            var left = Math.Max(0, count);
            for (var remaining = (left + MoonsInRow - 1) / MoonsInRow; remaining > 0; remaining--)
            {
                var here = (left + remaining - 1) / remaining;
                rows.Add(here);
                left -= here;
            }
            return rows;
        }

        private readonly HashSet<int> _hints = new HashSet<int>();

        private SkyStrip()
        {
        }

        public bool SectorsOpen { get; private set; }

        /// <summary>Stars and system bodies outside the home system, in catalog order.</summary>
        public IList<SkyMark> Marks { get; } = new List<SkyMark>();

        /// <summary>The longitude opposite the root star; null on a level without sectors.</summary>
        public double? AntiStar { get; private set; }

        public string HomePlanet { get; private set; }

        /// <summary>Known bodies of the home system other than the home planet.</summary>
        public IList<MoonMark> HomeMoons { get; } = new List<MoonMark>();

        public bool HomeCompanions { get; private set; }
        public bool HomeHint { get; private set; }

        public bool SectorHint(int sector) => _hints.Contains(sector);

        public IList<SkyMark> MarksIn(int sector)
        {
            var result = new List<SkyMark>();
            foreach (var mark in Marks)
            {
                if (mark.Sector == sector) result.Add(mark);
            }
            return result;
        }

        /// <summary>"Known here" of a sector: the planets with their known moons.</summary>
        public IList<SkyMark> PlanetsIn(int sector) => Of(sector, false);

        /// <summary>Known stars standing in a sector.</summary>
        public IList<SkyMark> StarsIn(int sector) => Of(sector, true);

        private IList<SkyMark> Of(int sector, bool stars)
        {
            var result = new List<SkyMark>();
            foreach (var mark in MarksIn(sector))
            {
                if (mark.Shape == MarkShape.Star == stars) result.Add(mark);
            }
            return result;
        }

        public SkyMark Mark(string name)
        {
            foreach (var mark in Marks)
            {
                if (mark.Name == name) return mark;
            }
            return null;
        }

        public static SkyStrip Build(SkyInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var map = input.Map;
            var strip = new SkyStrip
            {
                SectorsOpen = input.SectorsOpen,
                HomePlanet = map.HomePlanet,
            };
            var companions = input.Companions ?? new List<string>();
            var catalog = ObservatoryCatalog.Build(input.Ledger, input.Hierarchy, input.Descriptors);

            strip.HomeCompanions = map.HomePlanet != null && companions.Contains(map.HomePlanet);
            foreach (var entry in catalog)
            {
                if (map.IsInHomeSystem(entry.BodyName) && entry.BodyName != map.HomePlanet)
                    strip.HomeMoons.Add(Moon(entry, companions));
            }

            foreach (var entry in catalog)
            {
                var mark = MarkFor(entry, catalog, map, companions, input.SectorsOpen);
                if (mark != null) strip.Marks.Add(mark);
            }

            if (input.SectorsOpen)
            {
                var root = map.LongitudeOf(map.RootStar);
                if (root.HasValue) strip.AntiStar = SectorGrid.Wrap(root.Value + 180);
            }

            if (input.History != null) strip.ReadHints(input.History);
            return strip;
        }

        /// <summary>
        /// The mark of a body heading its own system outside the home system, with its listed moons; null for any other body,
        /// and for every body but the root star while the level has no sectors.
        /// </summary>
        private static SkyMark MarkFor(CatalogEntry entry, IList<CatalogEntry> catalog, SectorMap map,
            ICollection<string> companions, bool sectorsOpen)
        {
            var name = entry.BodyName;
            if (map.IsInHomeSystem(name) || map.SystemBody(name) != name) return null;
            if (!sectorsOpen && name != map.RootStar) return null;
            var longitude = map.LongitudeOf(name);
            if (!longitude.HasValue) return null;

            var moons = new List<MoonMark>();
            foreach (var moon in catalog)
            {
                if (moon.BodyName != name && !map.IsInHomeSystem(moon.BodyName) && map.SystemBody(moon.BodyName) == name)
                    moons.Add(Moon(moon, companions));
            }
            var shape = entry.Role == BodyRole.Star ? MarkShape.Star
                : entry.VisibleState >= DiscoveryState.Surveyed ? MarkShape.Filled : MarkShape.Hollow;
            return new SkyMark(name, longitude.Value, shape, companions.Contains(name), moons);
        }

        /// <summary>Which regions' last survey left a hint of something more to find.</summary>
        private void ReadHints(RegionHistory history)
        {
            HomeHint = history.Get(SectorKeys.Surroundings)?.HasHint ?? false;
            for (var sector = 1; sector <= SectorGrid.Count; sector++)
            {
                if (history.Get(SectorKeys.History(sector))?.HasHint ?? false) _hints.Add(sector);
            }
        }

        private static MoonMark Moon(CatalogEntry entry, ICollection<string> companions) =>
            new MoonMark(entry.BodyName, entry.VisibleState < DiscoveryState.Surveyed, companions.Contains(entry.BodyName));
    }

    /// <summary>One name to place under the strip, measured by the layer.</summary>
    public readonly struct StripLabel
    {
        public StripLabel(double center, double width, int sector)
        {
            Center = center;
            Width = width;
            Sector = sector;
        }

        public double Center { get; }
        public double Width { get; }
        public int Sector { get; }
    }

    public readonly struct PlacedLabel
    {
        public PlacedLabel(bool drawn, double left, int row)
        {
            Drawn = drawn;
            Left = left;
            Row = row;
        }

        /// <summary>False: the name only shows in the tooltip.</summary>
        public bool Drawn { get; }

        public double Left { get; }
        public int Row { get; }
    }

    /// <summary>
    /// Names never overlap. There are two rows (the layer draws them on either side of the line the bodies sit on): each
    /// name takes the first row where it is free, so names that would collide alternate between them. The names of the
    /// selected sector are placed first; a name with no free row is left to the tooltip.
    /// </summary>
    public static class StripLabels
    {
        public const int Rows = 2;

        public static IList<PlacedLabel> Place(IList<StripLabel> labels, double stripWidth, int selectedSector)
        {
            var result = new PlacedLabel[labels.Count];
            var taken = new List<int>();
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < labels.Count; i++)
                {
                    if (labels[i].Sector == selectedSector != (pass == 0)) continue;
                    var left = Math.Max(0, Math.Min(stripWidth - labels[i].Width, labels[i].Center - labels[i].Width / 2));
                    for (var row = 0; row < Rows; row++)
                    {
                        var free = true;
                        foreach (var j in taken)
                        {
                            if (result[j].Row == row && Overlap(left, labels[i].Width, result[j].Left, labels[j].Width))
                                free = false;
                        }
                        if (!free) continue;
                        result[i] = new PlacedLabel(true, left, row);
                        taken.Add(i);
                        break;
                    }
                }
            }
            return result;
        }

        private static bool Overlap(double a, double aWidth, double b, double bWidth) =>
            a < b + bWidth && b < a + aWidth;
    }
}
