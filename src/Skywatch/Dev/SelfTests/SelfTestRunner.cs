#if DEBUG
using System;
using System.Collections;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Visibility;
using UnityEngine;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Runs the in-game self-tests (Debug builds only) and logs one "[SELFTEST] PASS/FAIL" line per check.
    ///
    /// Added by SkywatchScenario.OnAwake, so Start() always runs after the scenario's OnLoad. Auto-runs once
    /// per scene load in Tracking Station and Flight, right after the first visibility apply that follows
    /// the scene-ready event (<see cref="VisibilityController.SceneReady"/>), so the checks never observe the
    /// scene before Skywatch has applied. If that never arrives, a fallback runs after
    /// <see cref="FallbackFrames"/> frames. A check returning null was skipped and logs nothing.
    /// </summary>
    internal sealed class SelfTestRunner : MonoBehaviour
    {
        private const int FallbackFrames = 300;

        private static readonly ISelfTest[] Tests =
        {
            new LedgerCoversAllBodiesTest(),
            new PresentationStateTest("unknown-bodies-hidden", DiscoveryState.Unknown),
            new PresentationStateTest("resolved-orbit-only", DiscoveryState.Resolved),
            new PresentationStateTest("surveyed-not-targetable", DiscoveryState.Surveyed),
            new PresentationStateTest("characterized-full", DiscoveryState.Characterized),
            new MoonsCappedByParentTest(),
            new ObservatoryCatalogMatchesTest(),
            new ObservatoryButtonRegisteredTest(),
            new ObservatoryEntryPointTest(),
            new ObservatoryBuildingLevelTest(),
            new ObservatoryActivityValidTest(),
            new ObservationLogNoUnknownTest(),
            new SkyStripNoUnknownTest(),
            new ReportVariantsCompleteTest(),
            new CampaignSubjectsVisibleTest(),
            new OffersReferenceKnownBodiesTest(),
        };

        public static SelfTestRunner Instance { get; private set; }

        private bool _autoRunDone;
        private bool _subscribed;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            try
            {
                var scene = HighLogic.LoadedScene;
                if (scene != GameScenes.TRACKSTATION && scene != GameScenes.FLIGHT) return;
                VisibilityController.SceneReady += OnSceneReady;
                _subscribed = true;
                StartCoroutine(FallbackRun());
            }
            catch (Exception e)
            {
                Log.Exception(e, "SelfTestRunner.Start");
            }
        }

        private void OnDestroy()
        {
            if (_subscribed) VisibilityController.SceneReady -= OnSceneReady;
            if (Instance == this) Instance = null;
        }

        private void OnSceneReady(string trigger)
        {
            if (_autoRunDone) return;
            _autoRunDone = true;
            Log.Debug($"Self-tests: auto-run in {HighLogic.LoadedScene} (after visibility applied, {trigger}).");
            RunAll();
        }

        private IEnumerator FallbackRun()
        {
            for (var i = 0; i < FallbackFrames; i++)
                yield return null;
            if (_autoRunDone) yield break;
            _autoRunDone = true;
            Log.Debug($"Self-tests: visibility not reported ready after {FallbackFrames} frames; running anyway.");
            RunAll();
        }

        /// <summary>Runs every check valid for the current scene. Returns how many logged a result.</summary>
        public int RunAll()
        {
            var scene = HighLogic.LoadedScene;
            var ran = 0;
            foreach (var test in Tests)
            {
                SelfTestResult result;
                try
                {
                    if (!test.CanRun(scene)) continue;
                    result = test.Run();
                    if (result == null) continue; // skipped: nothing to check in this state
                }
                catch (Exception e)
                {
                    result = SelfTestResult.FromException(test.Id, e);
                }

                if (result.Passed) Log.Info(result.ToLogLine());
                else Log.Warn(result.ToLogLine());
                ran++;
            }
            return ran;
        }
    }
}
#endif
