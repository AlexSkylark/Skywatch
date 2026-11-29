using System;
using System.Collections.Generic;
using System.Globalization;

namespace Skywatch.Core.Settings
{
    /// <summary>One Observatory level: what the KSC Observatory can do at that level.</summary>
    public sealed class LevelSettings
    {
        public LevelSettings(double reach, double speed, int capacity, double surveyCost)
        {
            Reach = reach;
            Speed = speed;
            Capacity = capacity;
            SurveyCost = surveyCost;
        }

        public double Reach { get; }
        public double Speed { get; }
        public int Capacity { get; }

        /// <summary>Funds paid when a survey starts (Career).</summary>
        public double SurveyCost { get; }
    }

    /// <summary>
    /// Tunable numbers of the discovery loop. Defaults live here; GameData/Skywatch/Settings.cfg (node
    /// SKYWATCH_SETTINGS, ModuleManager-patchable) only overrides them. Invalid or out-of-range values fall back to
    /// the default with a warning. Every key is listed in docs/settings.md.
    /// </summary>
    public sealed class SkywatchSettings
    {
        public const int LevelCount = 3;

        private readonly LevelSettings[] _levels;

        private SkywatchSettings(LevelSettings[] levels)
        {
            _levels = levels;
        }

        /// <summary>The built-in defaults (docs/roadmap.md, "Discovery loop").</summary>
        public static SkywatchSettings Defaults => Load(null, new List<string>());

        public double SurveyBaseDays { get; private set; } = 4;
        public double ScienceBase { get; private set; } = 15;
        public double ReputationBase { get; private set; } = 3;
        public double ShareResolved { get; private set; } = 0.10;
        public double ShareSurveyed { get; private set; } = 0.30;
        public double ShareCharacterized { get; private set; } = 0.60;
        public double DefaultScienceValue { get; private set; } = 1;
        public double ChanceAtLimit { get; private set; } = 0.5;
        public double ChanceSlope { get; private set; } = 0.225;
        public double ChanceCap { get; private set; } = 0.95;
        public double MoonBonus { get; private set; } = 1.5;
        public double FaintSignalWindow { get; private set; } = 2;
        public double Theta0Arcseconds { get; private set; } = 10;

        public double ObserveBaseDays { get; private set; } = 6;
        public double StudyBaseDays { get; private set; } = 30;
        public double StudyMinDays { get; private set; } = 10;

        /// <summary>Safety cap on a study's days, applied before speed; 0 = no cap.</summary>
        public double StudyMaxDays { get; private set; } = 0;

        public double MarginFactorAtLimit { get; private set; } = 2.5;
        public double MarginFactorFullFrom { get; private set; } = 2;
        public double ObserveCost { get; private set; } = 1000;
        public double StudyCost { get; private set; } = 2000;

        /// <summary>Removes contract offers that name a body not yet Characterized.</summary>
        public bool FilterContracts { get; private set; } = true;

        /// <summary>Level 1..LevelCount; out-of-range levels are clamped.</summary>
        public LevelSettings Level(int level)
        {
            if (level < 1) level = 1;
            if (level > LevelCount) level = LevelCount;
            return _levels[level - 1];
        }

        /// <summary>
        /// Builds settings from key/value pairs (the values of the SKYWATCH_SETTINGS node). Unknown keys are reported;
        /// missing keys keep their default; invalid values keep the default and add a warning. Numbers use the invariant
        /// culture ("1.5").
        /// </summary>
        public static SkywatchSettings Load(IEnumerable<KeyValuePair<string, string>> values, IList<string> warnings)
        {
            if (warnings == null) throw new ArgumentNullException(nameof(warnings));
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (values != null)
            {
                foreach (var pair in values)
                {
                    if (string.IsNullOrEmpty(pair.Key)) continue;
                    if (map.ContainsKey(pair.Key)) warnings.Add($"Setting '{pair.Key}' appears more than once; last value wins.");
                    map[pair.Key] = pair.Value;
                }
            }

            var reader = new Reader(map, warnings);
            var defaults = new[]
            {
                new LevelSettings(1, 1.0, 1, 1000),
                new LevelSettings(5, 1.5, 2, 1500),
                new LevelSettings(9, 2.0, 3, 2000),
            };
            var levels = new LevelSettings[LevelCount];
            for (var i = 0; i < LevelCount; i++)
            {
                var n = i + 1;
                var d = defaults[i];
                levels[i] = new LevelSettings(
                    reader.Number($"level{n}Reach", d.Reach, double.MinValue, double.MaxValue),
                    reader.Number($"level{n}Speed", d.Speed, 1e-6, 1e6),
                    reader.Integer($"level{n}Capacity", d.Capacity, 1, 1000),
                    reader.Number($"level{n}SurveyCost", d.SurveyCost, 0, 1e12));
            }

            var settings = new SkywatchSettings(levels);
            settings.SurveyBaseDays = reader.Number("surveyBaseDays", settings.SurveyBaseDays, 1e-6, 1e6);
            settings.ScienceBase = reader.Number("scienceBase", settings.ScienceBase, 0, 1e9);
            settings.ReputationBase = reader.Number("reputationBase", settings.ReputationBase, 0, 1e9);
            settings.ShareResolved = reader.Number("shareResolved", settings.ShareResolved, 0, 1);
            settings.ShareSurveyed = reader.Number("shareSurveyed", settings.ShareSurveyed, 0, 1);
            settings.ShareCharacterized = reader.Number("shareCharacterized", settings.ShareCharacterized, 0, 1);
            settings.DefaultScienceValue = reader.Number("defaultScienceValue", settings.DefaultScienceValue, 1e-6, 1e6);
            settings.ChanceAtLimit = reader.Number("chanceAtLimit", settings.ChanceAtLimit, 0, 1);
            settings.ChanceSlope = reader.Number("chanceSlope", settings.ChanceSlope, 0, 10);
            settings.ChanceCap = reader.Number("chanceCap", settings.ChanceCap, 0, 1);
            settings.MoonBonus = reader.Number("moonBonus", settings.MoonBonus, 0, 100);
            settings.FaintSignalWindow = reader.Number("faintSignalWindow", settings.FaintSignalWindow, 0, 100);
            settings.Theta0Arcseconds = reader.Number("theta0Arcseconds", settings.Theta0Arcseconds, 1e-9, 1e9);

            settings.ObserveBaseDays = reader.Number("observeBaseDays", settings.ObserveBaseDays, 1e-6, 1e6);
            settings.StudyBaseDays = reader.Number("studyBaseDays", settings.StudyBaseDays, 1e-6, 1e6);
            settings.StudyMinDays = reader.Number("studyMinDays", settings.StudyMinDays, 0, 1e6);
            settings.StudyMaxDays = reader.Number("studyMaxDays", settings.StudyMaxDays, 0, 1e6);
            settings.MarginFactorAtLimit = reader.Number("marginFactorAtLimit", settings.MarginFactorAtLimit, 1, 1000);
            settings.MarginFactorFullFrom = reader.Number("marginFactorFullFrom", settings.MarginFactorFullFrom, 1e-6, 1000);
            settings.ObserveCost = reader.Number("observeCost", settings.ObserveCost, 0, 1e12);
            settings.StudyCost = reader.Number("studyCost", settings.StudyCost, 0, 1e12);
            settings.FilterContracts = reader.Flag("filterContracts", settings.FilterContracts);

            foreach (var key in map.Keys)
            {
                if (!reader.Used.Contains(key)) warnings.Add($"Unknown setting '{key}' ignored.");
            }
            return settings;
        }

        private sealed class Reader
        {
            private readonly Dictionary<string, string> _map;
            private readonly IList<string> _warnings;

            public Reader(Dictionary<string, string> map, IList<string> warnings)
            {
                _map = map;
                _warnings = warnings;
            }

            public HashSet<string> Used { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public double Number(string key, double fallback, double min, double max)
            {
                Used.Add(key);
                if (!_map.TryGetValue(key, out var text)) return fallback;
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                    double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max)
                {
                    _warnings.Add($"Setting '{key}' has an invalid value '{text}'; using the default {fallback.ToString(CultureInfo.InvariantCulture)}.");
                    return fallback;
                }
                return value;
            }

            public bool Flag(string key, bool fallback)
            {
                Used.Add(key);
                if (!_map.TryGetValue(key, out var text)) return fallback;
                if (bool.TryParse(text, out var value)) return value;
                _warnings.Add($"Setting '{key}' has an invalid value '{text}'; using the default {(fallback ? "true" : "false")}.");
                return fallback;
            }

            public int Integer(string key, int fallback, int min, int max)
            {
                Used.Add(key);
                if (!_map.TryGetValue(key, out var text)) return fallback;
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ||
                    value < min || value > max)
                {
                    _warnings.Add($"Setting '{key}' has an invalid value '{text}'; using the default {fallback}.");
                    return fallback;
                }
                return value;
            }
        }
    }
}
