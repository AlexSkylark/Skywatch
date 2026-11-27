using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch
{
    /// <summary>
    /// Save-game persistence for discovery state (v0.01 "First Light").
    /// Thin adapter: all rules live in Skywatch.Core; this class only converts
    /// ConfigNode <-> DiscoveryLedger and CelestialBody -> BodyDescriptor.
    /// </summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames,
        GameScenes.SPACECENTER, GameScenes.TRACKSTATION, GameScenes.FLIGHT, GameScenes.EDITOR)]
    public sealed class SkywatchScenario : ScenarioModule
    {
        private const string BodiesNodeName = "BODIES";

        public static SkywatchScenario Instance { get; private set; }

        public DiscoveryLedger Ledger { get; } = new DiscoveryLedger();

#if DEBUG
        private Dev.SelfTests.SelfTestRunner _selfTests;
#endif

        public override void OnAwake()
        {
            base.OnAwake();
            Instance = this;
#if DEBUG
            // Added here (not as a KSPAddon) so its Start() is guaranteed to run after OnLoad.
            _selfTests = gameObject.AddComponent<Dev.SelfTests.SelfTestRunner>();
#endif
        }

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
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

                RegisterMissingBodies();
                Log.Debug($"Loaded discovery state for {Ledger.Count} bodies.");
            }
            catch (Exception e)
            {
                Log.Exception(e, nameof(OnLoad));
            }
        }

        public override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            try
            {
                var bodiesNode = node.AddNode(BodiesNodeName);
                foreach (var entry in Ledger.Export())
                    bodiesNode.AddValue(entry.Key, entry.Value);
            }
            catch (Exception e)
            {
                Log.Exception(e, nameof(OnSave));
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
#if DEBUG
            // Scenario modules share the ScenarioRunner's GameObject, which outlives the scene.
            if (_selfTests != null) Destroy(_selfTests);
#endif
        }

        /// <summary>
        /// Gives every body without saved data its default state. Covers new games and planet
        /// packs installed into an existing save. Never overwrites saved progress.
        /// </summary>
        private void RegisterMissingBodies()
        {
            ApplyDefaults(overwrite: false);
        }

#if DEBUG
        /// <summary>
        /// DevWindow only: puts every body back in the state a new game would give it (same rule as
        /// <see cref="RegisterMissingBodies"/>). The change is saved with the game like any other.
        /// </summary>
        /// <returns>How many bodies changed state.</returns>
        internal int ResetToDefaults()
        {
            return ApplyDefaults(overwrite: true);
        }
#endif

        /// <summary>
        /// Applies the default state to every body the game reports. Without <paramref name="overwrite"/>
        /// only unregistered bodies are touched, so saved progress is kept.
        /// </summary>
        /// <returns>How many bodies were registered or changed.</returns>
        private int ApplyDefaults(bool overwrite)
        {
            var home = FlightGlobals.GetHomeBody();
            var homeName = home != null ? home.bodyName : null;
            var changed = 0;

            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null) continue;
                var descriptor = ToDescriptor(body, home);
                var initial = DiscoveryDefaults.InitialState(descriptor, homeName);

                if (Ledger.Register(descriptor.Name, initial))
                {
                    Log.Debug($"Registered {descriptor.Name} as {initial}.");
                    changed++;
                }
                else if (overwrite && Ledger.Get(descriptor.Name) != initial)
                {
                    Log.Debug($"Reset {descriptor.Name}: {Ledger.Get(descriptor.Name)} -> {initial}.");
                    Ledger.ForceSet(descriptor.Name, initial);
                    changed++;
                }
            }
            return changed;
        }

        internal static BodyDescriptor ToDescriptor(CelestialBody body, CelestialBody home)
        {
            var parent = body.referenceBody;
            var isRoot = parent == null || parent == body;
            return new BodyDescriptor(
                body.bodyName,
                isRoot ? null : parent.bodyName,
                isHomeWorld: home != null && body == home,
                isRoot: isRoot);
        }
    }
}
