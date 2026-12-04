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
    ///
    /// In the Space Center it also runs the science archive check each time the R&amp;D archive is built.
    /// </summary>
    internal sealed class SelfTestRunner : MonoBehaviour
    {
        private const int FallbackFrames = 300;

        // Frames between the archive's first rows and its check: a planet pack mod rebuilds the list after the game.
        private const int ArchiveSettleFrames = 10;

        private static readonly ISelfTest ArchiveTest = new ArchiveListsVisibleBodiesTest();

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
            new TopReachCoversSystemTest(),
            new ObservatoryActivityValidTest(),
            new ObservationLogNoUnknownTest(),
            new SkyStripNoUnknownTest(),
            new ReportVariantsCompleteTest(),
            new PointsReadOnceTest(),
            new PointsFollowChildrenTest(),
            new LocalizationKeysPresentTest(),
            new CampaignSubjectsVisibleTest(),
            new OffersReferenceKnownBodiesTest(),
            new OptionsNodePresentTest(),
            new OptionsLockedTest(),
            new Compatibility.CompatConsistentTest(),
            new Compatibility.Mods.Astrogator.AstrogatorNoUnknownTransfersTest(),
            new Compatibility.Mods.Principia.PrincipiaNoUnknownTrajectoriesTest(),
            new Compatibility.Mods.Principia.PrincipiaSelectorRowsTest(),
            new Compatibility.Mods.Bureaucracy.BureaucracyObservatoryFacilityTest(),
            ArchiveTest,
        };

        public static SelfTestRunner Instance { get; private set; }

        private bool _autoRunDone;
        private bool _subscribed;
        private bool _watchingRnD;
        private Coroutine _archiveWatch;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            try
            {
                var scene = HighLogic.LoadedScene;
                if (scene == GameScenes.SPACECENTER)
                {
                    GameEvents.onGUIRnDComplexSpawn.Add(OnRnDOpened);
                    GameEvents.onGUIRnDComplexDespawn.Add(OnRnDClosed);
                    _watchingRnD = true;
                    return;
                }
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
            if (_watchingRnD)
            {
                GameEvents.onGUIRnDComplexSpawn.Remove(OnRnDOpened);
                GameEvents.onGUIRnDComplexDespawn.Remove(OnRnDClosed);
            }
            if (Instance == this) Instance = null;
        }

        private void OnRnDOpened()
        {
            OnRnDClosed();
            _archiveWatch = StartCoroutine(CheckArchiveWhenBuilt());
        }

        private void OnRnDClosed()
        {
            if (_archiveWatch != null) StopCoroutine(_archiveWatch);
            _archiveWatch = null;
        }

        /// <summary>Frames only: the game's time is stopped while the R&amp;D is open.</summary>
        private IEnumerator CheckArchiveWhenBuilt()
        {
            while (ArchiveListsVisibleBodiesTest.Built() == null) yield return null;
            for (var i = 0; i < ArchiveSettleFrames; i++) yield return null;
            if (ArchiveTest.CanRun(HighLogic.LoadedScene)) Run(ArchiveTest);
            _archiveWatch = null;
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
                if (test.CanRun(scene) && Run(test)) ran++;
            }
            return ran;
        }

        /// <summary>Runs one check and logs its result; false if it was skipped.</summary>
        private static bool Run(ISelfTest test)
        {
            SelfTestResult result;
            try
            {
                result = test.Run();
                if (result == null) return false; // skipped: nothing to check in this state
            }
            catch (Exception e)
            {
                result = SelfTestResult.FromException(test.Id, e);
            }

            if (result.Passed) Log.Info(result.ToLogLine());
            else Log.Warn(result.ToLogLine());
            return true;
        }
    }
}
#endif
