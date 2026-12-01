using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Settings
{
    /// <summary>One Observatory level: what the KSC Observatory can do at that level, and what it costs to get there.</summary>
    public sealed class LevelSettings
    {
        /// <summary>The model reference of the built-in placeholder; any other value is a GameData model path.</summary>
        public const string PlaceholderModel = "placeholder";

        /// <summary>The <c>reach</c> that is taken from the loaded system (see SystemReach).</summary>
        public const string AutoReachText = "auto";

        /// <summary>The reach of an automatic level until the system is read: the stock system's.</summary>
        public const double AutoReachFallback = 13;

        public LevelSettings(double reach, double speed, int capacity, double surveyCost, double upgradeFunds = 0,
            double upgradeScience = 0, string model = PlaceholderModel, double modelScale = 1, bool sectors = false,
            bool autoReach = false)
        {
            AutoReach = autoReach;
            Sectors = sectors;
            Reach = reach;
            Speed = speed;
            Capacity = capacity;
            SurveyCost = surveyCost;
            UpgradeFunds = upgradeFunds;
            UpgradeScience = upgradeScience;
            Model = model;
            ModelScale = modelScale;
        }

        public double Reach { get; }

        /// <summary>The reach comes from the loaded system, not from a number in the settings.</summary>
        public bool AutoReach { get; }

        public double Speed { get; }
        public int Capacity { get; }

        /// <summary>Funds paid when a survey starts (Career).</summary>
        public double SurveyCost { get; }

        /// <summary>Price of buying this level in Career; 0 for the first level.</summary>
        public double UpgradeFunds { get; }

        /// <summary>Price of buying this level in Science mode; 0 for the first level.</summary>
        public double UpgradeScience { get; }

        public string Model { get; }
        public double ModelScale { get; }

        /// <summary>The level surveys the sky in sectors.</summary>
        public bool Sectors { get; }

        internal LevelSettings WithReach(double reach) => new LevelSettings(reach, Speed, Capacity, SurveyCost,
            UpgradeFunds, UpgradeScience, Model, ModelScale, Sectors, AutoReach);
    }

    /// <summary>
    /// Reads the LEVEL nodes of the settings, one per level in order. The first three have built-in defaults, so a bad
    /// value there only falls back; later nodes have none, so a bad one ends the list.
    /// </summary>
    internal static class ObservatoryLevels
    {
        private static readonly string[] Keys =
        {
            "reach", "speed", "capacity", "surveyCost", "upgradeFunds", "upgradeScience", "model", "modelScale", "sectors",
        };

        private static LevelSettings[] Defaults() => new[]
        {
            new LevelSettings(1, 1.0, 1, 1000, 0, 0, LevelSettings.PlaceholderModel, 0.8),
            new LevelSettings(6, 1.5, 2, 1500, 75000, 100, LevelSettings.PlaceholderModel, 1.0, true),
            new LevelSettings(LevelSettings.AutoReachFallback, 2.0, 3, 2000, 300000, 250, LevelSettings.PlaceholderModel,
                1.2, true, autoReach: true),
        };

        public static LevelSettings[] Load(IList<DataNode> nodes, IList<string> warnings)
        {
            var defaults = Defaults();
            if (nodes == null || nodes.Count == 0) return defaults;

            var levels = new List<LevelSettings>();
            for (var i = 0; i < nodes.Count; i++)
            {
                var level = Read(nodes[i], i + 1, i < defaults.Length ? defaults[i] : null, warnings);
                if (level == null)
                {
                    warnings.Add($"LEVEL {i + 1} and any later one are ignored.");
                    break;
                }
                levels.Add(level);
            }
            return levels.ToArray();
        }

        /// <summary>Null when the node has no default and is incomplete.</summary>
        private static LevelSettings Read(DataNode node, int number, LevelSettings fallback, IList<string> warnings)
        {
            foreach (var pair in node.Values)
            {
                if (pair.Key != "name" && Array.IndexOf(Keys, pair.Key) < 0)
                    warnings.Add($"LEVEL {number}: unknown key '{pair.Key}' ignored.");
            }

            var reader = new Reader(node, number, fallback != null, warnings);
            var first = number == 1;
            var reach = reader.Reach("reach", fallback, out var autoReach);
            var speed = reader.Number("speed", fallback?.Speed, 1e-6, 1e6);
            var capacity = reader.Integer("capacity", fallback?.Capacity, 1, 1000);
            var surveyCost = reader.Number("surveyCost", fallback?.SurveyCost, 0, 1e12);
            // The first level is where every game starts: it has no price.
            var funds = first ? 0 : reader.Number("upgradeFunds", fallback?.UpgradeFunds, 0, 1e12);
            var science = first ? 0 : reader.Number("upgradeScience", fallback?.UpgradeScience, 0, 1e12);
            var model = reader.Model("model", fallback?.Model);
            var scale = reader.Number("modelScale", fallback?.ModelScale, 0.1, 10);

            var sectors = reader.OptionalFlag("sectors", fallback?.Sectors ?? false);

            return reader.Failed
                ? null
                : new LevelSettings(reach, speed, capacity, surveyCost, funds, science, model, scale, sectors, autoReach);
        }

        private static bool IsModelReference(string text) =>
            !string.IsNullOrEmpty(text) && text.Trim() == text && text.IndexOf('\\') < 0 &&
            !text.StartsWith("/", StringComparison.Ordinal) && !text.Contains("..");

        private sealed class Reader
        {
            private readonly DataNode _node;
            private readonly int _number;
            private readonly bool _hasDefaults;
            private readonly IList<string> _warnings;

            public Reader(DataNode node, int number, bool hasDefaults, IList<string> warnings)
            {
                _node = node;
                _number = number;
                _hasDefaults = hasDefaults;
                _warnings = warnings;
            }

            public bool Failed { get; private set; }

            public double Number(string key, double? fallback, double min, double max)
            {
                var text = _node.Get(key);
                if (text != null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                    !double.IsNaN(value) && !double.IsInfinity(value) && value >= min && value <= max)
                    return value;
                Reject(key, text, fallback?.ToString(CultureInfo.InvariantCulture));
                return fallback ?? 0;
            }

            /// <summary>A number, or <c>auto</c>.</summary>
            public double Reach(string key, LevelSettings fallback, out bool auto)
            {
                var text = _node.Get(key);
                auto = string.Equals(text, LevelSettings.AutoReachText, StringComparison.OrdinalIgnoreCase);
                if (auto) return LevelSettings.AutoReachFallback;
                if (text != null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                    !double.IsNaN(value) && !double.IsInfinity(value))
                    return value;
                auto = fallback != null && fallback.AutoReach;
                Reject(key, text, auto ? LevelSettings.AutoReachText : fallback?.Reach.ToString(CultureInfo.InvariantCulture));
                return fallback?.Reach ?? 0;
            }

            public int Integer(string key, int? fallback, int min, int max)
            {
                var text = _node.Get(key);
                if (text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) &&
                    value >= min && value <= max)
                    return value;
                Reject(key, text, fallback?.ToString(CultureInfo.InvariantCulture));
                return fallback ?? 0;
            }

            public string Model(string key, string fallback)
            {
                var text = _node.Get(key);
                if (IsModelReference(text)) return text;
                Reject(key, text, fallback);
                return fallback;
            }

            /// <summary>A missing flag keeps its default without a warning.</summary>
            public bool OptionalFlag(string key, bool fallback)
            {
                var text = _node.Get(key);
                if (text == null) return fallback;
                if (bool.TryParse(text, out var value)) return value;
                Reject(key, text, fallback ? "true" : "false");
                return fallback;
            }

            private void Reject(string key, string text, string fallback)
            {
                var problem = text == null ? "is missing" : $"has an invalid value '{text}'";
                if (_hasDefaults)
                {
                    _warnings.Add($"LEVEL {_number}: '{key}' {problem}; using the default {fallback}.");
                }
                else
                {
                    _warnings.Add($"LEVEL {_number}: '{key}' {problem}.");
                    Failed = true;
                }
            }
        }
    }
}
