using System;
using System.Collections.Generic;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Reads the SKYWATCH_SETTINGS node (GameData/Skywatch/Settings.cfg) through GameDatabase, so ModuleManager
    /// patches apply (ConfigNode.Load would read the raw file). Parsing and validation are Core's; this only logs.
    /// Read once per session, on first use (always after the loading screen, when patches are applied).
    /// </summary>
    internal static class SettingsLoader
    {
        public const string NodeName = "SKYWATCH_SETTINGS";

        private static SkywatchSettings _settings;

        public static SkywatchSettings Current
        {
            get
            {
                if (_settings == null) _settings = Load();
                return _settings;
            }
        }

        private static SkywatchSettings Load()
        {
            var warnings = new List<string>();
            var values = new List<KeyValuePair<string, string>>();
            var levels = new List<DataNode>();
            try
            {
                var nodes = GameDatabase.Instance != null ? GameDatabase.Instance.GetConfigNodes(NodeName) : null;
                if (nodes == null || nodes.Length == 0)
                {
                    Log.Warn($"No {NodeName} node found; using built-in defaults.");
                }
                else
                {
                    if (nodes.Length > 1) Log.Warn($"{nodes.Length} {NodeName} nodes found; using the first one.");
                    foreach (ConfigNode.Value value in nodes[0].values)
                    {
                        if (value.name == "name") continue;
                        values.Add(new KeyValuePair<string, string>(value.name, value.value));
                    }
                    foreach (var level in nodes[0].GetNodes("LEVEL"))
                        levels.Add(DataNodeConverter.Read(level));
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "SettingsLoader");
            }

            var settings = SkywatchSettings.Load(values, warnings, levels);
            foreach (var warning in warnings)
                Log.Warn("Settings: " + warning);
            Log.Debug($"Settings loaded ({values.Count} values, {levels.Count} levels, {warnings.Count} warnings).");
            return settings;
        }
    }
}
