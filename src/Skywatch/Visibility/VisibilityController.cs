using System;
using System.Collections;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Patches;
using UnityEngine;

namespace Skywatch.Visibility
{
    /// <summary>
    /// Applies each body's visible discovery state to what the game draws and allows (v0.01 "hide bodies").
    ///
    /// Added by SkywatchScenario.OnAwake, so Start() runs after the scenario's OnLoad. ApplyVisibility() runs
    /// as one batch: body-set check, vessel rule, presentation cache (read every frame by the Harmony patches
    /// for orbit lines, map nodes, focus and targeting), scaled-mesh hiding, camera target list and the
    /// current target. It runs on Start (so nothing hidden is ever drawn), then whenever something marks it
    /// dirty, at most once per frame:
    /// - DiscoveryLedger.StateChanged (DevWindow buttons, reveals): many changes, one apply;
    /// - scene ready: Tracking Station after OnMapEntered once the map nodes exist (300-frame fallback),
    ///   Flight after onFlightReady; then <see cref="SceneReady"/> fires (the self-tests run after it);
    /// - map entry in flight, SOI changes and vessel creation (vessel rule);
    /// - OnTargetObjectChanged (safety net for targets set by paths the patch does not see).
    /// On destroy (scene change, game unloaded) everything Skywatch hid is restored, so no hidden state
    /// leaks into the next scene or another save; the next scene's controller applies again.
    /// </summary>
    internal sealed class VisibilityController : MonoBehaviour
    {
        private const int FallbackFrames = 300;
        private const int MaxNodeWaitFrames = 60;

        /// <summary>Fired once per scene, after the first apply that follows the scene-ready event.</summary>
        public static event Action<string> SceneReady;

        public static VisibilityController Instance { get; private set; }

        private DiscoveryLedger _ledger;
        private bool _dirty = true;
        private bool _checkTarget;
        private bool _sceneReadyScheduled;
        private bool _subscribed;

        /// <summary>How many times visibility was applied in this scene (DevWindow and logs).</summary>
        public int ApplyCount { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            try
            {
                var scenario = SkywatchScenario.Instance;
                if (scenario != null)
                {
                    _ledger = scenario.Ledger;
                    _ledger.StateChanged += OnStateChanged;
                }

                GameEvents.OnMapEntered.Add(OnMapEntered);
                GameEvents.onFlightReady.Add(OnFlightReady);
                GameEvents.onVesselSOIChanged.Add(OnVesselSOIChanged);
                GameEvents.onVesselCreate.Add(OnVesselCreate);
                GameEvents.OnTargetObjectChanged.Add(OnTargetObjectChanged);
                _subscribed = true;

                ApplyVisibility("scene start");
                if (HighLogic.LoadedScene == GameScenes.TRACKSTATION || HighLogic.LoadedSceneIsFlight)
                    StartCoroutine(FallbackSceneReady());
            }
            catch (Exception e)
            {
                Log.Exception(e, "VisibilityController.Start");
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_ledger != null) _ledger.StateChanged -= OnStateChanged;
                if (_subscribed)
                {
                    GameEvents.OnMapEntered.Remove(OnMapEntered);
                    GameEvents.onFlightReady.Remove(OnFlightReady);
                    GameEvents.onVesselSOIChanged.Remove(OnVesselSOIChanged);
                    GameEvents.onVesselCreate.Remove(OnVesselCreate);
                    GameEvents.OnTargetObjectChanged.Remove(OnTargetObjectChanged);
                }
                PresentationCache.Clear();
                ScaledMeshHider.RestoreAll();
                FocusTargets.RestoreAll();
            }
            catch (Exception e)
            {
                Log.Exception(e, "VisibilityController.OnDestroy");
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_dirty) ApplyVisibility("state change");
            if (_checkTarget)
            {
                _checkTarget = false;
                try
                {
                    TargetGuard.ClearIfBlocked("target set by another path");
                }
                catch (Exception e)
                {
                    Log.Exception(e, "target safety net");
                }
            }
        }

        public void MarkDirty() => _dirty = true;

        private void OnStateChanged(string bodyName, DiscoveryState oldState, DiscoveryState newState) => _dirty = true;

        private void OnVesselSOIChanged(GameEvents.HostedFromToAction<Vessel, CelestialBody> data) => _dirty = true;

        private void OnVesselCreate(Vessel vessel) => _dirty = true;

        // Never change the target from inside the event: SetVesselTarget is still running. Next frame.
        private void OnTargetObjectChanged(MapObject mapObject) => _checkTarget = true;

        private void OnMapEntered()
        {
            _dirty = true;
            if (HighLogic.LoadedScene == GameScenes.TRACKSTATION) ScheduleSceneReady("OnMapEntered");
        }

        private void OnFlightReady() => ScheduleSceneReady("onFlightReady");

        private void ScheduleSceneReady(string trigger)
        {
            if (_sceneReadyScheduled) return;
            _sceneReadyScheduled = true;
            StartCoroutine(SceneReadyRoutine(trigger));
        }

        private IEnumerator SceneReadyRoutine(string trigger)
        {
            // Orbit renderers create their map nodes in Start, the frame after OnMapEntered; wait for them,
            // then one more frame so other mods reacting to the same event (Kopernicus) finish first.
            for (var i = 0; i < MaxNodeWaitFrames && !MapNodesReady(); i++)
                yield return null;
            yield return null;
            ApplyVisibility(trigger);
            FireSceneReady(trigger);
        }

        private IEnumerator FallbackSceneReady()
        {
            for (var i = 0; i < FallbackFrames; i++)
                yield return null;
            if (_sceneReadyScheduled) yield break;
            _sceneReadyScheduled = true;
            Log.Debug($"Visibility: scene-ready event not seen after {FallbackFrames} frames; applying anyway.");
            ApplyVisibility("fallback");
            FireSceneReady("fallback");
        }

        private static void FireSceneReady(string trigger)
        {
            try
            {
                if (SceneReady != null) SceneReady(trigger);
            }
            catch (Exception e)
            {
                Log.Exception(e, "VisibilityController.SceneReady");
            }
        }

        private static bool MapNodesReady()
        {
            if (FlightGlobals.fetch == null || FlightGlobals.Bodies == null) return true;
            // The root has no orbit driver, hence no renderer and no node: it is skipped below.
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null || body.orbitDriver == null) continue;
                if (body.orbitDriver.Renderer == null) return false;
                var mapObject = body.MapObject;
                if (mapObject != null && mapObject.uiNode == null) return false;
            }
            return true;
        }

        /// <summary>Applies every body's presentation now. Safe to call from the DevWindow.</summary>
        public void ApplyVisibility(string trigger)
        {
            _dirty = false;
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || FlightGlobals.fetch == null || FlightGlobals.Bodies == null) return;

            try
            {
                scenario.EnsureAllBodiesKnown();
                scenario.RevealBodiesWithVessels(VesselBodies.Current());
            }
            catch (Exception e)
            {
                Log.Exception(e, "ApplyVisibility (rules)");
            }

            var bodies = new List<CelestialBody>(FlightGlobals.Bodies);
            var hidden = 0;
            foreach (var body in bodies)
            {
                if (body == null) continue;
                try
                {
                    // A point shows its derived state (from what orbits it) and its mesh is never touched: there is
                    // nothing to draw, and restoring only what Skywatch disabled keeps what the pack hid.
                    var state = PointRules.StateOf(scenario.Ledger, scenario.Seen, body.bodyName);
                    var presentation = BodyPresentation.For(state);
                    PresentationCache.Set(body, presentation);
                    if (scenario.Seen.IsPoint(body.bodyName)) { }
                    else if (presentation.ShowBody) ScaledMeshHider.Restore(body);
                    else ScaledMeshHider.Hide(body);
                    if (!presentation.IsFull) hidden++;
                }
                catch (Exception e)
                {
                    // Leave this body as the game had it (visible): showing too much is the safer failure.
                    Log.Exception(e, $"ApplyVisibility ({body.bodyName})");
                }
            }

            Compatibility.UnknownBodies.Publish();

            if (HighLogic.LoadedScene == GameScenes.TRACKSTATION || HighLogic.LoadedSceneIsFlight)
            {
                try
                {
                    // First: removing the focused body from the targets would let the game refocus on the nearest one.
                    FixCameraFocus();
                    FocusTargets.Apply(bodies);
                    TargetGuard.ClearIfBlocked("visibility applied");
                }
                catch (Exception e)
                {
                    Log.Exception(e, "ApplyVisibility (focus/target)");
                }
            }

            ApplyCount++;
            Log.Debug($"Visibility applied ({trigger}) in {HighLogic.LoadedScene}: {bodies.Count} bodies, {hidden} not fully visible.");
        }

        /// <summary>If the map camera sits on a body that may no longer be focused, move it to a visible target.</summary>
        private static void FixCameraFocus()
        {
            var camera = PlanetariumCamera.fetch;
            if (camera == null || camera.target == null) return;
            var body = camera.target.celestialBody;
            if (body == null || !PresentationCache.BlocksFocus(body)) return;

            var fallback = PlanetariumCameraSetTargetPatch.Fallback(camera, camera.target);
            if (fallback == null) return;
            Log.Debug($"Camera focus moved off {body.bodyName} to {fallback.name}.");
            camera.SetTarget(fallback);
        }
    }
}
