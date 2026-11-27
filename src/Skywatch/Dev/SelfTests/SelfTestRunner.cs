#if DEBUG
using System;
using System.Collections;
using Skywatch.Core.Diagnostics;
using UnityEngine;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Runs the in-game self-tests (Debug builds only) and logs one "[SELFTEST] PASS/FAIL" line per check.
    ///
    /// Added by SkywatchScenario.OnAwake, so Start() always runs after the scenario's OnLoad (the
    /// game loads scenarios from inside SpaceTracking.Start / FlightDriver.Start, and an addon's Start
    /// has no defined order against those). Auto-runs once per scene load, when bodies are set up:
    /// - Tracking Station: GameEvents.OnMapEntered (MapView fires it after creating orbit renderers);
    ///   if it never arrives, a fallback runs after <see cref="FallbackFrames"/> frames.
    /// - Flight: GameEvents.onFlightReady.
    /// Both wait one more frame so other mods reacting to the same event (Kopernicus) finish first.
    /// </summary>
    internal sealed class SelfTestRunner : MonoBehaviour
    {
        private const int FallbackFrames = 300;

        private static readonly ISelfTest[] Tests =
        {
            new LedgerCoversAllBodiesTest(),
        };

        public static SelfTestRunner Instance { get; private set; }

        private bool _autoRunScheduled;
        private bool _subscribedMap;
        private bool _subscribedFlight;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            try
            {
                var scene = HighLogic.LoadedScene;
                if (scene == GameScenes.TRACKSTATION)
                {
                    GameEvents.OnMapEntered.Add(OnMapEntered);
                    _subscribedMap = true;
                    StartCoroutine(FallbackRun());
                }
                else if (scene == GameScenes.FLIGHT)
                {
                    GameEvents.onFlightReady.Add(OnFlightReady);
                    _subscribedFlight = true;
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "SelfTestRunner.Start");
            }
        }

        private void OnDestroy()
        {
            if (_subscribedMap) GameEvents.OnMapEntered.Remove(OnMapEntered);
            if (_subscribedFlight) GameEvents.onFlightReady.Remove(OnFlightReady);
            if (Instance == this) Instance = null;
        }

        private void OnMapEntered() => ScheduleAutoRun("OnMapEntered");

        private void OnFlightReady() => ScheduleAutoRun("onFlightReady");

        private void ScheduleAutoRun(string trigger)
        {
            if (_autoRunScheduled) return;
            _autoRunScheduled = true;
            StartCoroutine(RunNextFrame(trigger));
        }

        private IEnumerator RunNextFrame(string trigger)
        {
            yield return null;
            Log.Debug($"Self-tests: auto-run in {HighLogic.LoadedScene} ({trigger}).");
            RunAll();
        }

        private IEnumerator FallbackRun()
        {
            for (var i = 0; i < FallbackFrames; i++)
                yield return null;
            if (_autoRunScheduled) yield break;
            _autoRunScheduled = true;
            Log.Debug($"Self-tests: OnMapEntered not seen after {FallbackFrames} frames; running anyway.");
            RunAll();
        }

        /// <summary>Runs every check valid for the current scene. Returns how many ran.</summary>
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
                    result = test.Run() ?? SelfTestResult.Fail(test.Id, "check returned no result");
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
