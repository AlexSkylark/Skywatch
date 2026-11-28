using System;
using System.Collections.Generic;
using System.Diagnostics;
using Skywatch.Core.Observation;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Observation profiles of bodies: reads the game's data for Core. The biome map is sampled once per body per
    /// scene. Only ever asked about bodies Surveyed or above (or about to become so).
    /// </summary>
    internal sealed class BodyProfiles
    {
        private const int Latitudes = 36;
        private const int Longitudes = 72;

        private readonly Dictionary<string, BodyProfile> _cache = new Dictionary<string, BodyProfile>(StringComparer.Ordinal);

        public BodyProfile Get(Sky sky, string bodyName)
        {
            if (_cache.TryGetValue(bodyName, out var cached)) return cached;
            var body = sky.Body(bodyName);
            if (body == null) return null;

            var star = sky.IsStar(bodyName);
            var profile = new BodyProfile(star, body.hasSolidSurface,
                sky.Home != null ? BodyProfile.Digit(body.Radius, sky.Home.Radius) : null,
                body.atmosphere, body.ocean, !star && body.hasSolidSurface ? Prominent(body) : null);
            _cache[bodyName] = profile;
            return profile;
        }

        private static Terrain Prominent(CelestialBody body)
        {
            var map = body.BiomeMap;
            if (map == null || map.Attributes == null || map.Attributes.Length == 0) return null;

            var watch = Stopwatch.StartNew();
            var order = new List<string>();
            var displayNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var attribute in map.Attributes)
            {
                if (attribute == null || string.IsNullOrEmpty(attribute.name) || displayNames.ContainsKey(attribute.name))
                    continue;
                order.Add(attribute.name);
                displayNames[attribute.name] =
                    string.IsNullOrEmpty(attribute.displayname) ? attribute.name : attribute.displayname.LocalizeRemoveGender();
            }

            var samples = new List<KeyValuePair<string, double>>(Latitudes * Longitudes);
            foreach (var point in BodyProfile.Grid(Latitudes, Longitudes))
            {
                var attribute = map.GetAtt(point.Latitude, point.Longitude);
                if (attribute != null) samples.Add(new KeyValuePair<string, double>(attribute.name, point.Weight));
            }

            var terrain = BodyProfile.Prominent(order, samples);
            Log.Debug($"Biomes of {body.bodyName} sampled in {watch.ElapsedMilliseconds} ms.");
            return terrain != null ? new Terrain(displayNames[terrain.Name], terrain.SharePercent) : null;
        }
    }
}
