#if DEBUG
using Skywatch.Core.Discovery;
using UnityEngine;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Window;
using Skywatch.Core.Activities;

namespace Skywatch.Dev
{
    /// <summary>
    /// Developer-only window (Debug builds only). Toggle with Ctrl+Alt+W.
    /// Lets you jump straight to any discovery state instead of playing to reach it.
    /// Add a button here whenever a new feature needs a test shortcut.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public sealed class DevWindow : MonoBehaviour
    {
        private const int WindowId = 0x5357_0001; // "SW" + 1, any unique int works
        private Rect _rect = new Rect(80, 80, 460, 560);
        private Vector2 _scroll;
        private bool _visible;

        internal static DevWindow Instance { get; private set; }

        private void Awake()
        {
            if (Bootstrap.Disabled)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        /// <summary>Opens or closes the window (the automated tests screenshot it).</summary>
        internal void Show(bool visible) => _visible = visible;

        private void Update()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (ctrl && alt && Input.GetKeyDown(KeyCode.W))
                _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_visible) return;
            _rect = GUILayout.Window(WindowId, _rect, DrawWindow, "Skywatch Dev");
        }

        /// <summary>The placement tool of the Observatory building: moves are logged, nothing is saved.</summary>
        private static void DrawBuildingTools()
        {
            var building = Building.BuildingController.Instance;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Building:", GUILayout.Width(60));
            if (building != null)
            {
                if (GUILayout.Button("X-10")) building.Nudge(-10, 0, 0);
                if (GUILayout.Button("X-1")) building.Nudge(-1, 0, 0);
                if (GUILayout.Button("X+1")) building.Nudge(1, 0, 0);
                if (GUILayout.Button("X+10")) building.Nudge(10, 0, 0);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Space(60);
            if (building != null)
            {
                if (GUILayout.Button("Y-10")) building.Nudge(0, -10, 0);
                if (GUILayout.Button("Y-1")) building.Nudge(0, -1, 0);
                if (GUILayout.Button("Y+1")) building.Nudge(0, 1, 0);
                if (GUILayout.Button("Y+10")) building.Nudge(0, 10, 0);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (building != null)
            {
                if (GUILayout.Button("Turn -5")) building.Nudge(0, 0, -5);
                if (GUILayout.Button("Turn +5")) building.Nudge(0, 0, 5);
                if (GUILayout.Button("Log building offset")) building.LogPlacement();
            }
            if (GUILayout.Button("Force building failure"))
            {
                Building.BuildingController.FailNextSpaceCenter = true;
                Log.Info("[DEV] The building will fail in the next Space Center scene.");
            }
            GUILayout.EndHorizontal();
        }

        private void DrawWindow(int id)
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null)
            {
                GUILayout.Label("No SkywatchScenario in this scene (load a save).");
                GUI.DragWindow();
                return;
            }

            var ledger = scenario.Ledger;
            GUILayout.Label($"Bodies tracked: {ledger.Count}");
            GUILayout.Label("Changes here are saved with the game on the next save or scene change.");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Dump to log"))
            {
                foreach (var entry in ledger.Export())
                    Log.Info($"[DEV] {entry.Key} = {entry.Value}");
            }
            if (GUILayout.Button("All Unknown"))
                SetAll(scenario, DiscoveryState.Unknown);
            if (GUILayout.Button("All Characterized"))
                SetAll(scenario, DiscoveryState.Characterized);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset to defaults"))
                Log.Info($"[DEV] Reset to defaults: {scenario.ResetToDefaults()} bodies changed.");
            if (GUILayout.Button("Run self-tests"))
            {
                var runner = SelfTests.SelfTestRunner.Instance;
                if (runner == null)
                    Log.Warn("[DEV] No self-test runner in this scene.");
                else
                    Log.Info($"[DEV] Self-tests: ran {runner.RunAll()} checks in {HighLogic.LoadedScene}.");
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply visibility now"))
            {
                var visibility = Visibility.VisibilityController.Instance;
                if (visibility == null)
                    Log.Warn("[DEV] No visibility controller in this scene.");
                else
                {
                    visibility.ApplyVisibility("DevWindow");
                    Log.Info($"[DEV] Visibility applied ({visibility.ApplyCount} applies in this scene).");
                }
            }
            if (GUILayout.Button("Log presentation"))
                LogPresentation(scenario);
            if (GUILayout.Button("Log sky"))
                LogSky(scenario);
            if (GUILayout.Button("Clear history"))
            {
                scenario.Observatory.History.Clear();
                if (Observatory.Window.ObservatoryWindow.Instance != null) Observatory.Window.ObservatoryWindow.Instance.MarkDirty();
                Log.Info("[DEV] Region history cleared.");
            }
            if (GUILayout.Button("Log catalog"))
                LogCatalog(scenario);
            if (GUILayout.Button("Log points"))
                LogPoints(scenario);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Observatory level {scenario.Observatory.Level}:", GUILayout.Width(140));
            for (var level = 1; level <= Config.SettingsLoader.Current.LevelCount; level++)
            {
                if (GUILayout.Button(level.ToString(), GUILayout.Width(30)))
                {
                    scenario.Observatory.Level = level;
                    Log.Info($"[DEV] Observatory level set to {level}.");
                }
            }
            GUILayout.EndHorizontal();

            DrawBuildingTools();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Finish activity now"))
            {
                if (Observatory.Activities.ActivityController.Instance == null) Log.Warn("[DEV] No survey controller in this scene.");
                else
                {
                    Observatory.Activities.ActivityController.Instance.FinishNow();
                    Log.Info($"[DEV] {scenario.Observatory.Activities.Count} activities set to finish now.");
                }
            }
            if (GUILayout.Button("Log survey odds"))
                LogSurveyOdds(scenario);
            if (GUILayout.Button("Log observe/study"))
                LogObserveStudy(scenario);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Log contracts"))
                LogContracts(scenario);
            if (GUILayout.Button("Generate contracts"))
                Log.Info($"[DEV] Generate contracts: {GenerateContracts(1)} new offers.");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Log archive"))
                Archive.ArchiveFilter.LogArchive();
            var fail = Archive.ArchiveFilter.ForceFailure;
            if (GUILayout.Button(fail ? "Fail archive patch: ON" : "Fail archive patch: off"))
            {
                Archive.ArchiveFilter.ForceFailure = !fail;
                Log.Info($"[DEV] Archive patches forced to fail: {!fail} (from the next time the R&D is opened).");
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("Compatibility:");
            foreach (var integration in Compatibility.CompatRegistry.Integrations) integration.DrawDevBlock();

            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var name in new System.Collections.Generic.List<string>(ledger.BodyNames))
            {
                GUILayout.BeginHorizontal();
                // A point shows the state its children give it; its buttons act on its primary.
                var point = scenario.Seen.IsPoint(name);
                GUILayout.Label(point ? name + " (point)" : name, GUILayout.Width(110));
                GUILayout.Label(point ? PointRules.StateOf(ledger, scenario.Seen, name) + " (derived)" : ledger.Get(name).ToString(),
                    GUILayout.Width(95));
                if (GUILayout.Button("U", GUILayout.Width(26))) SetBody(scenario, name, DiscoveryState.Unknown);
                if (GUILayout.Button("R", GUILayout.Width(26))) SetBody(scenario, name, DiscoveryState.Resolved);
                if (GUILayout.Button("S", GUILayout.Width(26))) SetBody(scenario, name, DiscoveryState.Surveyed);
                if (GUILayout.Button("C", GUILayout.Width(26))) SetBody(scenario, name, DiscoveryState.Characterized);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUI.DragWindow();
        }

        /// <summary>One line per body: own and visible state, expected presentation, what the game shows.</summary>
        private static void LogPresentation(SkywatchScenario scenario)
        {
            Log.Info($"[DEV] Presentation in {HighLogic.LoadedScene} (observed: y = shown, n = hidden, - = not observable):");
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null) continue;
                var visible = PointRules.StateOf(scenario.Ledger, scenario.Seen, body.bodyName);
                var expected = BodyPresentation.For(visible);
                var o = SelfTests.PresentationObserver.Observe(body, expected);
                Log.Info($"[DEV] {body.bodyName}: own={scenario.Ledger.Get(body.bodyName)} visible={visible} | " +
                         $"expected {expected} | observed body={Mark(o.ShowBody)} orbit={Mark(o.ShowOrbit)} " +
                         $"name={Mark(o.ShowName)} focus={Mark(o.Focusable)} target={Mark(o.Targetable)}");
            }
        }

        /// <summary>The Observatory catalog as Core builds it, one line per entry in display order.</summary>
        /// <summary>
        /// Debug only (names hidden bodies): for every registered Unknown body of the KSC's surroundings, its magnitude
        /// now, margin, survey chance and whether it is a candidate, plus its science multipliers for balancing.
        /// </summary>
        private static void LogSurveyOdds(SkywatchScenario scenario)
        {
            try
            {
                var instrument = Observatory.Instrument.KscObservatory.Current().AsInstrument();
                var region = Observatory.Activities.ActivityController.HomePlanet(scenario);
                var settings = Config.SettingsLoader.Current;
                var targets = Observatory.Activities.ActivityController.BuildTargets(scenario, region, new[] { instrument },
                    Planetarium.GetUniversalTime(), out _);
                var count = 0;
                foreach (var target in targets)
                {
                    if (!scenario.Ledger.IsRegistered(target.Id) || scenario.Ledger.Get(target.Id) != DiscoveryState.Unknown) continue;
                    var magnitude = target.MagnitudeFor(instrument.Id);
                    var margin = target.AlwaysWithinReach ? double.PositiveInfinity
                        : magnitude.HasValue ? Core.Observation.Magnitude.Margin(instrument.Capability.Reach, magnitude.Value) : double.NaN;
                    var chance = target.AlwaysWithinReach ? settings.ChanceCap : Core.Observation.Magnitude.SurveyChance(margin, target.Bonus, settings);
                    var science = "";
                    foreach (var b in FlightGlobals.Bodies)
                    {
                        if (b != null && b.bodyName == target.Id && b.scienceValues != null)
                            science = $" inSpaceHigh={b.scienceValues.InSpaceHighDataValue} recovery={b.scienceValues.RecoveryValue}";
                    }
                    Log.Info($"[DEV] Odds: {target.Id} mag={(magnitude.HasValue ? magnitude.Value.ToString("0.00") : "-")} " +
                             $"margin={margin:0.00} chance={chance:0.000} candidate={target.Eligible}{science}");
                    count++;
                }
                Log.Info($"[DEV] Odds: {count} Unknown bodies in the surroundings of {region}, reach {instrument.Capability.Reach}.");
            }
            catch (System.Exception e)
            {
                Log.Exception(e, "[DEV] Log survey odds");
            }
        }

        /// <summary>
        /// One line per registered body outside the home system, hidden ones included (Debug only): state, longitude,
        /// sector, magnitude and what a look around it would see; then the colours the strip would use.
        /// </summary>
        internal static void LogSky(SkywatchScenario scenario)
        {
            try
            {
                var sky = new Observatory.Instrument.Sky(scenario);
                var now = Planetarium.GetUniversalTime();
                var map = Observatory.Instrument.SkyPositions.At(sky, scenario, now).Map;
                if (map == null)
                {
                    Log.Warn("[DEV] Sky: no usable ecliptic.");
                    return;
                }
                var reach = Observatory.Instrument.KscObservatory.Current().Capability.Reach;
                var request = Observatory.Instrument.SkyCompanions.Request(sky, scenario, now, reach);
                var count = 0;
                foreach (var descriptor in sky.System.Bodies)
                {
                    var name = descriptor.Name;
                    var longitude = map.LongitudeOf(name);
                    if (!scenario.Ledger.IsRegistered(name) || !longitude.HasValue) continue;
                    var magnitude = sky.Magnitude(name, now);
                    var sign = Core.Sectors.FaintCompanions.Evaluate(name, request);
                    var body = sky.Body(name);
                    Log.Info($"[DEV] Sky: {name} state={scenario.Ledger.Get(name)} lon={longitude.Value:0.0} " +
                             $"sector={map.SectorOf(name)} mag={(magnitude.HasValue ? magnitude.Value.ToString("0.00") : "-")} " +
                             $"companions={sign == Core.Sectors.CompanionSign.Companions} " +
                             $"traces={sign == Core.Sectors.CompanionSign.Traces} " +
                             $"color={ColorUtility.ToHtmlStringRGB(sky.IsStar(name) ? Observatory.Window.SkyColors.Star(body) : Observatory.Window.SkyColors.Body(body))}");
                    count++;
                }
                Log.Info($"[DEV] Sky: {count} bodies, home planet {map.HomePlanet}, reach {reach}, " +
                         $"color space {QualitySettings.activeColorSpace}.");
            }
            catch (System.Exception e)
            {
                Log.Exception(e, "[DEV] Log sky");
            }
        }

        /// <summary>One line per body visible Resolved or Surveyed: magnitude, durations and closest approach.</summary>
        internal static void LogObserveStudy(SkywatchScenario scenario)
        {
            try
            {
                var sky = new Observatory.Instrument.Sky(scenario);
                var now = Planetarium.GetUniversalTime();
                var day = KSPUtil.dateTimeFormatter.Day;
                var reach = Observatory.Instrument.KscObservatory.Current().Capability.Reach;
                var count = 0;
                foreach (var entry in Core.Catalog.ObservatoryCatalog.Build(scenario.Ledger, scenario.Hierarchy,
                             scenario.Seen.Seen))
                {
                    if (entry.VisibleState != DiscoveryState.Resolved && entry.VisibleState != DiscoveryState.Surveyed)
                        continue;
                    var magnitude = sky.Magnitude(entry.BodyName, now);
                    var margin = magnitude.HasValue ? reach - magnitude.Value : (double?)null;
                    var observe = Observatory.Activities.ActivityController.DurationSeconds(sky, entry.BodyName,
                        Core.Activities.BodyAction.Observe, margin) / day;
                    var study = Observatory.Activities.ActivityController.DurationSeconds(sky, entry.BodyName,
                        Core.Activities.BodyAction.Study, margin) / day;
                    var outlook = sky.Outlook(entry.BodyName, now);
                    Log.Info($"[DEV] Plan: {entry.BodyName} state={entry.VisibleState} mag={magnitude:0.00} " +
                             $"margin={margin:0.00} observeDays={observe:0.0} studyDays={study:0.0} " +
                             $"best={outlook?.Magnitude:0.00} bestInDays={outlook?.Delay / day:0.0}");
                    count++;
                }
                Log.Info($"[DEV] Plan: {count} bodies, reach {reach}.");
            }
            catch (System.Exception e)
            {
                Log.Exception(e, "[DEV] Log observe/study");
            }
        }

        /// <summary>One line per contract the system holds, with what the filter reads and decides.</summary>
        internal static void LogContracts(SkywatchScenario scenario)
        {
            try
            {
                var system = Contracts.ContractSystem.Instance;
                if (system == null)
                {
                    Log.Info("[DEV] Contracts: no contract system in this game.");
                    return;
                }
                var bodies = ContractFiltering.ContractFilterController.Bodies();
                var names = new System.Collections.Generic.List<string>();
                foreach (var body in bodies)
                {
                    names.Add(body.Name);
                    if (body.DisplayName != body.Name) names.Add(body.DisplayName);
                }
                foreach (var contract in ContractFiltering.ContractFilterController.Held(system))
                {
                    var stage = contract.ContractState == Contracts.Contract.State.Offered
                        ? Core.Filtering.ContractStage.Offered : Core.Filtering.ContractStage.Other;
                    var facts = ContractFiltering.ContractReader.Read(contract, stage);
                    var decision = ContractFiltering.ContractFilterController.Judge(scenario, contract, stage, bodies);
                    var references = new System.Collections.Generic.HashSet<string>(facts.FieldBodies);
                    var found = Core.Filtering.NameScan.Find(facts.Texts, names, null);
                    Log.Info($"[DEV] Contract: {contract.ContractState} {contract.GetType().Name} " +
                             $"refs={string.Join(",", System.Linq.Enumerable.ToArray(references))} " +
                             $"text={string.Join(",", System.Linq.Enumerable.ToArray(found))} " +
                             $"decision={(decision != null && decision.Remove ? "remove" : "keep")}");
                }
                Log.Info($"[DEV] Contracts: {system.Contracts.Count} held, {system.ContractsFinished.Count} finished.");
            }
            catch (System.Exception e)
            {
                Log.Exception(e, "[DEV] Log contracts");
            }
        }

        /// <summary>Asks stock for up to <paramref name="perTier"/> more offers of each prestige.</summary>
        internal static int GenerateContracts(int perTier)
        {
            var system = Contracts.ContractSystem.Instance;
            if (system == null) return 0;
            var before = system.Contracts.Count;
            var seed = UnityEngine.Random.Range(0, int.MaxValue / 2);
            foreach (Contracts.Contract.ContractPrestige prestige in
                     System.Enum.GetValues(typeof(Contracts.Contract.ContractPrestige)))
                system.GenerateContracts(ref seed, prestige, perTier);
            GameEvents.Contract.onContractsListChanged.Fire();
            return system.Contracts.Count - before;
        }

        internal static void LogCatalog(SkywatchScenario scenario)
        {
            var entries = Core.Catalog.ObservatoryCatalog.Build(scenario.Ledger, scenario.Hierarchy,
                scenario.Seen.Seen);
            foreach (var entry in entries)
                Log.Info("[DEV] Catalog: " + entry);
            Log.Info($"[DEV] Catalog: {entries.Count} entries.");
        }

        private static string Mark(bool? value) => value.HasValue ? (value.Value ? "y" : "n") : "-";

        private static void SetAll(SkywatchScenario scenario, DiscoveryState state)
        {
            // A point has no state of its own to set: what orbits it decides.
            foreach (var name in new System.Collections.Generic.List<string>(scenario.Ledger.BodyNames))
            {
                if (!scenario.Seen.IsPoint(name)) scenario.Ledger.ForceSet(name, state);
            }
            Log.Info($"[DEV] All bodies set to {state}.");
        }

        /// <summary>Sets a body's state; for a point, its primary's (an empty point has none: nothing happens).</summary>
        private static void SetBody(SkywatchScenario scenario, string name, DiscoveryState state)
        {
            if (!scenario.Seen.IsPoint(name))
            {
                scenario.Ledger.ForceSet(name, state);
                return;
            }
            var primary = scenario.Seen.PrimaryOf(name);
            if (primary == null) Log.Info($"[DEV] {name} is an empty point: nothing to set.");
            else scenario.Ledger.ForceSet(primary, state);
        }

        /// <summary>One line per point: its primary, the state it shows, the one it has saved and what orbits it.</summary>
        internal static void LogPoints(SkywatchScenario scenario)
        {
            foreach (var point in scenario.Seen.Points)
            {
                var primary = scenario.Seen.PrimaryOf(point);
                Log.Info($"[DEV] Point: {point} primary={primary ?? "none"} " +
                         $"derived={PointRules.StateOf(scenario.Ledger, scenario.Seen, point)} " +
                         $"saved={(scenario.Ledger.IsRegistered(point) ? scenario.Ledger.Get(point).ToString() : "unregistered")} " +
                         $"children={string.Join(",", new System.Collections.Generic.List<string>(scenario.Seen.RealChildren(point)).ToArray())}");
            }
            Log.Info($"[DEV] Points: {scenario.Seen.Points.Count}.");
        }
    }
}
#endif
