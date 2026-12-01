using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Skywatch.Core.Levels;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Settings
{
    /// <summary>
    /// Tunable numbers of the discovery loop. Defaults live here; GameData/Skywatch/Settings.cfg (node
    /// SKYWATCH_SETTINGS, ModuleManager-patchable) only overrides them. Invalid or out-of-range values fall back to
    /// the default with a warning. Every key is listed in docs/settings.md.
    /// </summary>
    public sealed class SkywatchSettings
    {
        private static readonly Regex OldLevelKey =
            new Regex("^level[0-9]+(Reach|Speed|Capacity|SurveyCost)$", RegexOptions.IgnoreCase);

        private LevelSettings[] _levels;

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

        /// <summary>How the Observatory window is reached in the Space Center.</summary>
        public ToolbarButtonMode ToolbarButton { get; private set; } = ToolbarButtonMode.Auto;

        /// <summary>The building's spot on the ground, in metres from the KSC along its own axes.</summary>
        public double BuildingOffsetX { get; private set; } = DefaultBuildingOffsetX;

        public double BuildingOffsetY { get; private set; } = DefaultBuildingOffsetY;

        /// <summary>Degrees around the vertical, relative to the KSC.</summary>
        public double BuildingRotation { get; private set; } = DefaultBuildingRotation;

        public const double DefaultBuildingOffsetX = 60;
        public const double DefaultBuildingOffsetY = -420;
        public const double DefaultBuildingRotation = 0;

        /// <summary>How many levels the list has (at least one).</summary>
        public int LevelCount => _levels.Length;

        /// <summary>Level 1..LevelCount; out-of-range levels are clamped.</summary>
        public LevelSettings Level(int level)
        {
            if (level < 1) level = 1;
            if (level > LevelCount) level = LevelCount;
            return _levels[level - 1];
        }

        /// <summary>
        /// A copy with every automatic level set to the loaded system's reach (the stock system's when there is none),
        /// never below the level before it.
        /// </summary>
        public SkywatchSettings ResolveReach(double? systemReach)
        {
            var levels = (LevelSettings[])_levels.Clone();
            for (var i = 0; i < levels.Length; i++)
            {
                if (!levels[i].AutoReach) continue;
                var reach = systemReach ?? LevelSettings.AutoReachFallback;
                if (i > 0) reach = Math.Max(reach, levels[i - 1].Reach);
                levels[i] = levels[i].WithReach(reach);
            }
            var copy = (SkywatchSettings)MemberwiseClone();
            copy._levels = levels;
            return copy;
        }

        /// <summary>
        /// Builds settings from key/value pairs (the values of the SKYWATCH_SETTINGS node). Unknown keys are reported;
        /// missing keys keep their default; invalid values keep the default and add a warning. Numbers use the invariant
        /// culture ("1.5"). <paramref name="levelNodes"/> are the node's LEVEL children, in order.
        /// </summary>
        public static SkywatchSettings Load(IEnumerable<KeyValuePair<string, string>> values, IList<string> warnings,
            IList<DataNode> levelNodes = null)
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
            var settings = new SkywatchSettings(ObservatoryLevels.Load(levelNodes, warnings));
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

            settings.ToolbarButton = reader.Choice("toolbarButton", settings.ToolbarButton);
            settings.BuildingOffsetX = reader.Number("buildingOffsetX", settings.BuildingOffsetX, -5000, 5000);
            settings.BuildingOffsetY = reader.Number("buildingOffsetY", settings.BuildingOffsetY, -5000, 5000);
            settings.BuildingRotation = reader.Number("buildingRotation", settings.BuildingRotation, -360, 360);

            foreach (var key in map.Keys)
            {
                if (reader.Used.Contains(key)) continue;
                warnings.Add(OldLevelKey.IsMatch(key)
                    ? $"Unknown setting '{key}' ignored: Observatory levels are now LEVEL nodes."
                    : $"Unknown setting '{key}' ignored.");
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

            public ToolbarButtonMode Choice(string key, ToolbarButtonMode fallback)
            {
                Used.Add(key);
                if (!_map.TryGetValue(key, out var text)) return fallback;
                if (string.Equals(text, "auto", StringComparison.OrdinalIgnoreCase)) return ToolbarButtonMode.Auto;
                if (string.Equals(text, "always", StringComparison.OrdinalIgnoreCase)) return ToolbarButtonMode.Always;
                _warnings.Add($"Setting '{key}' has an invalid value '{text}'; using the default " +
                              $"{(fallback == ToolbarButtonMode.Always ? "always" : "auto")}.");
                return fallback;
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
