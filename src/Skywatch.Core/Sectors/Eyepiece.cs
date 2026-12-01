using System;
using System.Collections.Generic;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Sectors
{
    /// <summary>One known moon in the eyepiece.</summary>
    public sealed class EyepieceDot
    {
        public EyepieceDot(string name, double x, bool hollow, bool highlighted, double y = 0)
        {
            Name = name;
            X = x;
            Y = y;
            Hollow = hollow;
            Highlighted = highlighted;
        }

        public string Name { get; }

        /// <summary>
        /// Apparent offset from the planet in half-widths of the band, −1 to 1; positive toward increasing longitude.
        /// </summary>
        public double X { get; }

        /// <summary>Only in a view from above: positive upwards, 0 in a view from outside.</summary>
        public double Y { get; }

        public bool Hollow { get; }
        public bool Highlighted { get; }
    }

    /// <summary>A place in the eyepiece, in shares of its half-width and half-height; positive right and up.</summary>
    public readonly struct EyepiecePlace
    {
        public EyepiecePlace(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }
        public double Y { get; }
    }

    /// <summary>
    /// Where the eyepiece draws its moons: a schematic, so that every one can be told apart (the map is where distances
    /// are). Each moon has its own orbit around the planet, in orbit order; the window draws them as rings seen at an
    /// angle, a place's distance from the centre being its ring. The moons are spread around their orbits; one or two keep
    /// the side they are on.
    /// </summary>
    public static class EyepieceSpacing
    {
        /// <summary>From this many moons on the side each one is on is no longer kept.</summary>
        public const int Many = 3;

        private const double Innermost = 0.3;
        private const double Outermost = 1.0;
        private const double OnlyOrbit = 0.75;

        // In degrees. Each moon is a golden angle past the one inside it, which keeps any number of them apart all
        // around; one or two stand this far off the horizontal, on their side.
        private const double FirstAngle = 35;
        private const double GoldenAngle = 137.5;

        /// <summary>One place for each moon. Offsets (−1 to 1) are given in orbit order, innermost first.</summary>
        public static IList<EyepiecePlace> Schematic(IList<double> offsets)
        {
            var count = offsets.Count;
            var result = new EyepiecePlace[count];
            for (var i = 0; i < count; i++)
            {
                var radius = count == 1 ? OnlyOrbit : Innermost + (Outermost - Innermost) * i / (count - 1);
                double degrees;
                if (count >= Many) degrees = FirstAngle + i * GoldenAngle;
                else
                {
                    // The first stands above the horizontal and the second below it.
                    var above = i == 0 ? FirstAngle : -FirstAngle;
                    degrees = offsets[i] < 0 ? 180 - above : above;
                }
                var angle = degrees * Math.PI / 180;
                result[i] = new EyepiecePlace(radius * Math.Cos(angle), radius * Math.Sin(angle));
            }
            return result;
        }
    }

    /// <summary>A planet and its known moons as they appear from the home world. Never a placeholder dot.</summary>
    public sealed class EyepieceView
    {
        /// <summary>Where the outermost known moon's orbit radius lands, as a share of the half-width.</summary>
        public const double OutermostAt = 0.85;

        // The rings of a view from above, as shares of its radius.
        private const double InnerRing = 0.55;
        private const double OnlyRing = 0.75;

        private EyepieceView(string planet, bool planetHollow, bool companions, IList<EyepieceDot> moons,
            bool fromAbove = false)
        {
            FromAbove = fromAbove;
            Planet = planet;
            PlanetHollow = planetHollow;
            Companions = companions;
            Moons = moons;
        }

        public string Planet { get; }
        public bool PlanetHollow { get; }

        /// <summary>The planet has faint companions (a dashed halo, no dots).</summary>
        public bool Companions { get; }

        public IList<EyepieceDot> Moons { get; }

        /// <summary>
        /// The home planet seen by whoever stands on it: its moons are all around, so they are drawn from above, each in
        /// its direction, on rings in order of distance (the radius says nothing else).
        /// </summary>
        public bool FromAbove { get; }

        /// <summary>
        /// The view of the system a body belongs to; null for stars, the home planet's moons and unknown bodies.
        /// </summary>
        /// <param name="position">Positions in the map's frame, the same moment as the map's.</param>
        public static EyepieceView Build(SkyInput input, string body, Func<string, SkyVector?> position)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var map = input.Map;
            if (body == null) return null;
            // The home system has one view: the home planet's.
            if (map.IsInHomeSystem(body) && body != map.HomePlanet) return null;
            var planet = body == map.HomePlanet ? body : map.SystemBody(body);
            if (planet == null || planet == body && input.Hierarchy.GetParent(body) == null) return null;

            var catalog = ObservatoryCatalog.Build(input.Ledger, input.Hierarchy, input.Descriptors);
            CatalogEntry planetEntry = null;
            var moons = new List<CatalogEntry>();
            foreach (var entry in catalog)
            {
                if (entry.BodyName == planet) planetEntry = entry;
                // The body the observer stands on is never in its own view.
                else if (entry.BodyName != map.HomeWorld && map.SystemBody(entry.BodyName) == planet) moons.Add(entry);
            }
            if (planetEntry == null || planetEntry.Role == BodyRole.Star) return null;
            if (planet == map.HomeWorld) return Above(input, planetEntry, moons, position);

            var observer = position(map.HomeWorld);
            var center = position(planet);
            var across = observer.HasValue && center.HasValue
                ? map.Frame.Across(center.Value - observer.Value)
                : new SkyVector(0, 0, 0);

            double outermost = 0;
            foreach (var moon in moons)
                outermost = Math.Max(outermost, OrbitRadius(input, planet, moon.BodyName));

            var dots = new List<EyepieceDot>();
            foreach (var moon in moons)
            {
                double x = 0;
                var at = position(moon.BodyName);
                if (outermost > 0 && at.HasValue && center.HasValue)
                    x = (at.Value - center.Value).Dot(across) / outermost * OutermostAt;
                if (double.IsNaN(x)) x = 0;
                dots.Add(new EyepieceDot(moon.BodyName, Math.Max(-1, Math.Min(1, x)),
                    moon.VisibleState < DiscoveryState.Surveyed, moon.BodyName == body));
            }

            var companions = input.Companions != null && input.Companions.Contains(planet);
            return new EyepieceView(planet, planetEntry.VisibleState < DiscoveryState.Surveyed, companions, dots);
        }

        private static EyepieceView Above(SkyInput input, CatalogEntry planet, IList<CatalogEntry> moons,
            Func<string, SkyVector?> position)
        {
            var map = input.Map;
            var center = position(planet.BodyName);
            var found = new List<KeyValuePair<CatalogEntry, SkyVector>>();
            foreach (var moon in moons)
            {
                var at = position(moon.BodyName);
                if (at.HasValue && center.HasValue)
                    found.Add(new KeyValuePair<CatalogEntry, SkyVector>(moon, at.Value - center.Value));
            }
            found.Sort((a, b) => a.Value.Length.CompareTo(b.Value.Length));

            var dots = new List<EyepieceDot>();
            for (var i = 0; i < found.Count; i++)
            {
                var ring = found.Count == 1 ? OnlyRing : InnerRing + (1 - InnerRing) * i / (found.Count - 1);
                var angle = map.Frame.Longitude(found[i].Value) * Math.PI / 180;
                dots.Add(new EyepieceDot(found[i].Key.BodyName, ring * Math.Cos(angle),
                    found[i].Key.VisibleState < DiscoveryState.Surveyed, false, ring * Math.Sin(angle)));
            }
            var companions = input.Companions != null && input.Companions.Contains(planet.BodyName);
            return new EyepieceView(planet.BodyName, planet.VisibleState < DiscoveryState.Surveyed, companions, dots, true);
        }

        /// <summary>The semi-major axis of the planet's child that is, or holds, this moon; 0 if unknown.</summary>
        private static double OrbitRadius(SkyInput input, string planet, string moon)
        {
            var current = moon;
            while (current != null && input.Hierarchy.GetParent(current) != planet)
                current = input.Hierarchy.GetParent(current);
            foreach (var d in input.Descriptors)
            {
                if (d.Name == current) return d.SemiMajorAxis > 0 && !double.IsInfinity(d.SemiMajorAxis) ? d.SemiMajorAxis : 0;
            }
            return 0;
        }
    }
}
