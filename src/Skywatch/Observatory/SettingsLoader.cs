using System;
using System.Collections.Generic;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Reads the SKYWATCH_SETTINGS node (GameData/Skywatch/Settings.cfg) through GameDatabase, so ModuleManager
    /// patches apply (ConfigNode.Load would read the raw file). Parsing and validation are Core's; this only logs.
    /// Read once per session, on first use (always after the loading screen, when patches are applied). Automatic
    /// reaches are filled in once the game has its bodies.
    /// </summary>
    internal static class SettingsLoader
    {
        public const string NodeName = "SKYWATCH_SETTINGS";

        private static SkywatchSettings _settings;
        private static bool _reachResolved;

        public static SkywatchSettings Current
        {
            get
            {
                if (_settings == null) _settings = Load();
                if (!_reachResolved) ResolveReach();
                return _settings;
            }
        }

        /// <summary>
        /// The faintest body of the loaded system, as the automatic reach reads it; null if it cannot be told.
        /// </summary>
        public static SystemReach.Result FaintestBody(double theta0Arcseconds)
        {
            // A planet pack's barycentre is a point with an orbit, not something to find: its scaled body is inactive.
            var points = new HashSet<string>(StringComparer.Ordinal);
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && (body.scaledBody == null || !body.scaledBody.activeSelf)) points.Add(body.bodyName);
            }
            return SystemReach.Derive(SkywatchScenario.DescribeBodies(), theta0Arcseconds, points);
        }

        private static void ResolveReach()
        {
            if (FlightGlobals.fetch == null || FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return;
            _reachResolved = true;
            try
            {
                var faintest = FaintestBody(_settings.Theta0Arcseconds);
                _settings = _settings.ResolveReach(faintest?.Reach);
                // The body is not named: it may be one the player has not found.
                if (faintest == null) Log.Warn("The system's faintest body could not be told; automatic reaches keep the default.");
                else Log.Info($"Automatic reach of this system: {faintest.Reach} (faintest magnitude {faintest.Magnitude:0.00}).");
            }
            catch (Exception e)
            {
                Log.Exception(e, "SettingsLoader.ResolveReach");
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
