using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Observation
{
    /// <summary>One point of the biome sampling grid, in radians, weighted by the area it stands for.</summary>
    public readonly struct GridPoint
    {
        public GridPoint(double latitude, double longitude, double weight)
        {
            Latitude = latitude;
            Longitude = longitude;
            Weight = weight;
        }

        public double Latitude { get; }
        public double Longitude { get; }
        public double Weight { get; }
    }

    /// <summary>The biome covering the largest share of a surface.</summary>
    public sealed class Terrain
    {
        public Terrain(string name, int sharePercent)
        {
            Name = name;
            SharePercent = sharePercent;
        }

        public string Name { get; }

        /// <summary>Rounded to the nearest 5%, at least 5.</summary>
        public int SharePercent { get; }
    }

    /// <summary>
    /// What the Observatory learns about a Surveyed body (docs/specs/v0.1-body-profile.md): classification code,
    /// prominent terrain, atmosphere and ocean. Derived from the body; only reports keep a copy.
    /// </summary>
    public sealed class BodyProfile
    {
        private const int HomeDigit = 5;

        public BodyProfile(bool isStar, bool hasSolidSurface, int? sizeDigit, bool atmosphere, bool ocean, Terrain terrain)
        {
            IsStar = isStar;
            HasSolidSurface = hasSolidSurface;
            SizeDigit = sizeDigit;
            Atmosphere = atmosphere;
            Ocean = ocean;
            Terrain = hasSolidSurface && !isStar ? terrain : null;
        }

        public bool IsStar { get; }
        public bool HasSolidSurface { get; }

        /// <summary>0–9 on a log2 scale where the home world is 5; null if a radius is missing.</summary>
        public int? SizeDigit { get; }

        public bool Atmosphere { get; }
        public bool Ocean { get; }

        /// <summary>Null without a solid surface or without a biome map.</summary>
        public Terrain Terrain { get; }

        /// <summary>Letter + digit + suffixes ("R5ao"); empty for stars.</summary>
        public string Code =>
            IsStar
                ? ""
                : (HasSolidSurface ? "R" : "G") +
                  (SizeDigit.HasValue ? SizeDigit.Value.ToString(CultureInfo.InvariantCulture) : "") +
                  (Atmosphere ? "a" : "") + (Ocean ? "o" : "");

        /// <summary>The plain-language reading of the code; empty for stars.</summary>
        public string Translation(string homeName)
        {
            if (IsStar) return "";
            var text = HasSolidSurface ? "rocky" : "gaseous";
            if (SizeDigit.HasValue) text += ", " + SizeWords(SizeDigit.Value, homeName);
            if (Atmosphere) return text + (Ocean ? ", with an atmosphere and an ocean" : ", with an atmosphere");
            return text + (Ocean ? ", with an ocean, no atmosphere" : ", no atmosphere");
        }

        public static string SizeWords(int digit, string homeName)
        {
            var radius = homeName + "'s radius";
            switch (digit)
            {
                case 0: return "less than 1/32 of " + radius;
                case 1: return "about a sixteenth of " + radius;
                case 2: return "about an eighth of " + radius;
                case 3: return "about a quarter of " + radius;
                case 4: return "about half of " + radius;
                case HomeDigit: return "about the size of " + homeName;
                case 6: return "about twice " + radius;
                case 7: return "about 4 times " + radius;
                case 8: return "about 8 times " + radius;
                default: return "more than 16 times " + radius;
            }
        }

        /// <summary><c>5 + round(log2(radius ÷ home radius))</c>, clamped to 0–9; null if either is unusable.</summary>
        public static int? Digit(double radius, double homeRadius)
        {
            if (!(radius > 0) || !(homeRadius > 0) || double.IsInfinity(radius) || double.IsInfinity(homeRadius))
                return null;
            var steps = Math.Round(Math.Log(radius / homeRadius) / Math.Log(2), MidpointRounding.AwayFromZero);
            return (int)Math.Max(0, Math.Min(9, HomeDigit + steps));
        }

        /// <summary>Whether a body visible at this stage shows its profile.</summary>
        public static bool Shows(DiscoveryState visibleState) => visibleState >= DiscoveryState.Surveyed;

        /// <summary>Cell centres of a latitude/longitude grid, weighted by the cosine of the latitude (area).</summary>
        public static IEnumerable<GridPoint> Grid(int latitudes, int longitudes)
        {
            for (var i = 0; i < latitudes; i++)
            {
                var latitude = -Math.PI / 2 + Math.PI * (i + 0.5) / latitudes;
                var weight = Math.Cos(latitude);
                for (var j = 0; j < longitudes; j++)
                    yield return new GridPoint(latitude, -Math.PI + 2 * Math.PI * (j + 0.5) / longitudes, weight);
            }
        }

        /// <summary>
        /// The biome with the largest total weight. <paramref name="biomeOrder"/> is the body's own list (a tie goes to
        /// the first of it); samples of names outside it are ignored. Null without samples.
        /// </summary>
        public static Terrain Prominent(IList<string> biomeOrder, IEnumerable<KeyValuePair<string, double>> samples)
        {
            if (biomeOrder == null || samples == null) return null;
            var totals = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var name in biomeOrder)
            {
                if (!string.IsNullOrEmpty(name)) totals[name] = 0;
            }

            double all = 0;
            foreach (var sample in samples)
            {
                if (sample.Key == null || !(sample.Value > 0) || !totals.ContainsKey(sample.Key)) continue;
                totals[sample.Key] += sample.Value;
                all += sample.Value;
            }
            if (!(all > 0)) return null;

            string best = null;
            double bestTotal = 0;
            foreach (var name in biomeOrder)
            {
                // The tolerance keeps equal areas, summed in another order, a tie.
                if (string.IsNullOrEmpty(name) || totals[name] <= bestTotal + all * 1e-9) continue;
                best = name;
                bestTotal = totals[name];
            }
            if (best == null) return null;

            var percent = (int)(Math.Round(bestTotal / all * 20, MidpointRounding.AwayFromZero) * 5);
            return new Terrain(best, Math.Max(5, percent));
        }
    }
}
