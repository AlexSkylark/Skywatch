using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Survey;
using Skywatch.PerSave;
using Skywatch.Visibility;
using Observatory_ = Skywatch.Observatory;

namespace Skywatch
{
    /// <summary>
    /// Save-game persistence for discovery state, and the entry point of the per-game rules.
    /// Thin adapter: all rules live in Skywatch.Core; this class only converts ConfigNode <-> DiscoveryLedger,
    /// CelestialBody -> BodyDescriptor and Game.Modes -> GameModeKind, and logs what the rules changed.
    /// </summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames,
        GameScenes.SPACECENTER, GameScenes.TRACKSTATION, GameScenes.FLIGHT, GameScenes.EDITOR)]
    public sealed class SkywatchScenario : ScenarioModule
    {
        private const string BodiesNodeName = "BODIES";

        public static SkywatchScenario Instance { get; private set; }

        public DiscoveryLedger Ledger { get; } = new DiscoveryLedger();

        /// <summary>Parent links of the bodies in the current game; rebuilt when the body set changes.</summary>
        public BodyHierarchy Hierarchy { get; private set; } = new BodyHierarchy(null);

        /// <summary>The current game's mode, as Core sees it.</summary>
        public GameModeKind Mode => ToModeKind(HighLogic.CurrentGame);

        /// <summary>Observatory data of this game: seed, level, running activities, observation log.</summary>
        public ObservatoryState Observatory { get; private set; } = new ObservatoryState(NewSeed());

        /// <summary>True once this game's discovery state is loaded and complete.</summary>
        public bool LedgerReady { get; private set; }

        private VisibilityController _visibility;
        private ContractFiltering.ContractFilterController _contracts;
        private Observatory_.ObservatoryWindow _observatory;
        private Observatory_.ActivityController _activities;
        private OptionsController _options;
#if DEBUG
        private Dev.SelfTests.SelfTestRunner _selfTests;
#endif
        // Skywatch disabled: this game's data, kept to be written back untouched if the game saves right now.
        private ConfigNode _untouched;

        public override void OnAwake()
        {
            base.OnAwake();
            if (Bootstrap.Disabled)
            {
                // The game keeps the saved node of a scenario module that no longer exists.
                Destroy(this);
                return;
            }
            Instance = this;
            // Added here (not as KSPAddons) so their Start() is guaranteed to run after OnLoad.
            _visibility = gameObject.AddComponent<VisibilityController>();
            _observatory = gameObject.AddComponent<Observatory_.ObservatoryWindow>();
            _activities = gameObject.AddComponent<Observatory_.ActivityController>();
            _options = gameObject.AddComponent<OptionsController>();
            // Before the contract system loads, one frame after the scenarios, to hear its loaded event.
            _contracts = gameObject.AddComponent<ContractFiltering.ContractFilterController>();
#if DEBUG
            _selfTests = gameObject.AddComponent<Dev.SelfTests.SelfTestRunner>();
#endif
        }

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            if (Bootstrap.Disabled)
            {
                _untouched = node.CreateCopy();
                return;
            }
            try
            {
                var entries = new List<KeyValuePair<string, string>>();
                var bodiesNode = node.GetNode(BodiesNodeName);
                if (bodiesNode != null)
                {
                    foreach (ConfigNode.Value value in bodiesNode.values)
                        entries.Add(new KeyValuePair<string, string>(value.name, value.value));
                }

                foreach (var warning in Ledger.Load(entries))
                    Log.Warn("Save data: " + warning);

                var descriptors = BuildHierarchy();
                // Vessel objects do not exist yet at OnLoad: the save's protovessels are the complete list.
                var options = OptionsReader.Current();
                var result = DiscoverySetup.Initialize(Ledger, Hierarchy, descriptors, HomeName(), Mode, options,
                    overwrite: false, bodiesWithVessels: VesselBodies.FromProtoVessels());
                LogSetup(result);
                LedgerReady = true;
                Log.Debug($"Loaded discovery state for {Ledger.Count} bodies ({Mode}).");

                var observatoryWarnings = new List<string>();
                var bodyNames = new List<string>();
                foreach (var descriptor in descriptors) bodyNames.Add(descriptor.Name);
                Observatory = ObservatoryState.Load(
                    Observatory_.DataNodeConverter.Read(node.GetNode(ObservatoryState.NodeName)), NewSeed(),
                    new[] { Observatory_.KscObservatory.Id }, observatoryWarnings, bodyNames,
                    Observatory_.SettingsLoader.Current.LevelCount);
                foreach (var warning in observatoryWarnings)
                    Log.Warn("Save data: " + warning);
                Log.Debug($"Observatory: level {Observatory.Level}, {Observatory.Activities.Count} activities, " +
                          $"{Observatory.Log.Count} reports.");

                // A save with discovery off can still hold running activities (edited by hand, or written by a tool).
                CancelledByOptions = DiscoveryOff.CancelRunning(Observatory, Mode, options);
                LogOptions(options, result, CancelledByOptions);
            }
            catch (Exception e)
            {
                Log.Exception(e, nameof(OnLoad));
            }
        }

        public override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            if (Bootstrap.Disabled)
            {
                WriteUntouched(node);
                return;
            }
            try
            {
                var bodiesNode = node.AddNode(BodiesNodeName);
                foreach (var entry in Ledger.Export())
                    bodiesNode.AddValue(entry.Key, entry.Value);
                Observatory_.DataNodeConverter.WriteInto(node.AddNode(ObservatoryState.NodeName), Observatory.Export());
            }
            catch (Exception e)
            {
                Log.Exception(e, nameof(OnSave));
            }
        }

        /// <summary>
        /// Activities the save's options cancelled when it loaded; the activity controller gives back what they cost and
        /// removes their alarms, once the funds and the alarm clock exist. Empty for a normal save.
        /// </summary>
        internal IList<CancelledActivity> CancelledByOptions { get; set; } = new List<CancelledActivity>();

        /// <summary>One line per load: the options, and what they raised or cancelled in an edited save.</summary>
        private void LogOptions(GameOptions options, SetupResult setup, IList<CancelledActivity> cancelled)
        {
            Log.Debug($"Options: {options} ({Mode}).");
            if (setup.OptionRaises.Count == 0 && cancelled.Count == 0) return;
            double refund = 0;
            foreach (var c in cancelled) refund += c.Refund;
            Log.Info($"Options ({options}) changed this save on load: {setup.OptionRaises.Count} bodies raised, " +
                     $"{cancelled.Count} activities cancelled" + (refund > 0 ? $", {refund} funds refunded." : "."));
        }

        private void WriteUntouched(ConfigNode node)
        {
            if (_untouched == null) return;
            foreach (ConfigNode.Value value in _untouched.values)
            {
                // The game has already written these two.
                if (value.name != "name" && value.name != "scene") node.AddValue(value.name, value.value);
            }
            foreach (ConfigNode child in _untouched.nodes)
                node.AddNode(child.CreateCopy());
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // Scenario modules share the ScenarioRunner's GameObject, which outlives the scene.
            if (_visibility != null) Destroy(_visibility);
            if (_observatory != null) Destroy(_observatory);
            if (_activities != null) Destroy(_activities);
            if (_options != null) Destroy(_options);
            if (_contracts != null) Destroy(_contracts);
#if DEBUG
            if (_selfTests != null) Destroy(_selfTests);
#endif
        }

#if DEBUG
        /// <summary>
        /// DevWindow only: puts every body back in the state a new game of this mode would give it, then runs
        /// the home-world and vessel rules. The change is saved with the game like any other.
        /// </summary>
        /// <returns>How many bodies changed state through the defaults.</returns>
        internal int ResetToDefaults()
        {
            var descriptors = BuildHierarchy();
            var result = DiscoverySetup.Initialize(Ledger, Hierarchy, descriptors, HomeName(), Mode,
                OptionsReader.Current(), overwrite: true, bodiesWithVessels: VesselBodies.Current());
            LogSetup(result);
            return result.Defaults.Count;
        }
#endif

        /// <summary>
        /// If the game reports bodies the hierarchy does not contain (added by another mod after load), rebuilds
        /// the hierarchy and registers the missing bodies with their defaults. Unregistered bodies would
        /// otherwise count as Unknown and be hidden by accident.
        /// </summary>
        internal void EnsureAllBodiesKnown()
        {
            var bodies = FlightGlobals.Bodies;
            if (bodies == null) return;

            var changed = false;
            foreach (var body in bodies)
            {
                if (body != null && (!Hierarchy.Contains(body.bodyName) || !Ledger.IsRegistered(body.bodyName)))
                {
                    changed = true;
                    break;
                }
            }
            if (!changed) return;

            var descriptors = BuildHierarchy();
            var defaults = DiscoverySetup.ApplyDefaults(Ledger, descriptors, HomeName(), Mode, OptionsReader.Current(),
                overwrite: false);
            Log.Info($"Body set changed after load: hierarchy rebuilt, {defaults.Count} bodies registered.");
            foreach (var change in defaults)
                Log.Debug(change.ToString());
        }

        /// <summary>The vessel rule: bodies hosting a vessel are revealed as Characterized (ancestors included).</summary>
        internal void RevealBodiesWithVessels(IEnumerable<string> bodiesWithVessels)
        {
            foreach (var change in DiscoveryVisibility.RevealBodiesWithVessels(Ledger, Hierarchy, bodiesWithVessels))
                Log.Info("Revealed " + change);
        }

        private List<BodyDescriptor> BuildHierarchy()
        {
            var home = FlightGlobals.GetHomeBody();
            var descriptors = new List<BodyDescriptor>();
            if (FlightGlobals.Bodies != null)
            {
                foreach (var body in FlightGlobals.Bodies)
                {
                    if (body != null) descriptors.Add(ToDescriptor(body, home));
                }
            }

            Hierarchy = new BodyHierarchy(descriptors);
            foreach (var warning in Hierarchy.Warnings)
                Log.Warn("Body hierarchy: " + warning);
            return descriptors;
        }

        private static void LogSetup(SetupResult result)
        {
            foreach (var change in result.Defaults)
                Log.Debug(change.ToString() + ".");
            foreach (var change in result.Reveals)
                Log.Info("Revealed " + change);
        }

        /// <summary>A new game seed (created on the first load of a game with this version, then saved).</summary>
        private static ulong NewSeed() => StableHash.Fnv1a(Guid.NewGuid().ToString());

        private static string HomeName()
        {
            var home = FlightGlobals.GetHomeBody();
            return home != null ? home.bodyName : null;
        }

        internal static GameModeKind ToModeKind(Game game)
        {
            if (game == null) return GameModeKind.Other;
            switch (game.Mode)
            {
                case Game.Modes.CAREER: return GameModeKind.Career;
                case Game.Modes.SCIENCE_SANDBOX: return GameModeKind.Science;
                case Game.Modes.SANDBOX: return GameModeKind.Sandbox;
                default: return GameModeKind.Other;
            }
        }

        /// <summary>Descriptors of every body the game reports, in FlightGlobals.Bodies order (first of duplicate names).</summary>
        internal static List<BodyDescriptor> DescribeBodies()
        {
            var result = new List<BodyDescriptor>();
            if (FlightGlobals.fetch == null || FlightGlobals.Bodies == null) return result;
            var home = FlightGlobals.GetHomeBody();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && seen.Add(body.bodyName)) result.Add(ToDescriptor(body, home));
            }
            return result;
        }

        internal static BodyDescriptor ToDescriptor(CelestialBody body, CelestialBody home)
        {
            var parent = body.referenceBody;
            var isRoot = parent == null || parent == body;
            // CelestialBody.orbit is null for the root (no orbit driver).
            var orbit = isRoot || body.orbitDriver == null ? null : body.orbit;
            return new BodyDescriptor(
                body.bodyName,
                isRoot ? null : parent.bodyName,
                isHomeWorld: home != null && body == home,
                isRoot: isRoot,
                radius: body.Radius,
                semiMajorAxis: orbit != null ? orbit.semiMajorAxis : 0,
                isStar: IsStar(body),
                isPoint: IsPoint(body));
        }

        /// <summary>
        /// A point the system does not draw: a planet pack's barycenter. Its scaled body is inactive and it has no
        /// surface (Kopernicus turns a body into a barycenter by switching the scaled body off and removing the PQS).
        /// </summary>
        private static bool IsPoint(CelestialBody body) =>
            !IsStar(body) && (body.scaledBody == null || !body.scaledBody.activeSelf) && body.pqsController == null;

        /// <summary>
        /// The game's star flag, or a star shader on the scaled body: Kopernicus treats a body with a
        /// SunShaderController as a star even when its config does not set isStar (no Kopernicus reference needed).
        /// </summary>
        private static bool IsStar(CelestialBody body)
        {
            if (body.isStar) return true;
            return body.scaledBody != null && body.scaledBody.GetComponentInChildren<SunShaderController>(true) != null;
        }
    }
}
