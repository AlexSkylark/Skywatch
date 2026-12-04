using System;
using System.Collections.Generic;
using Skywatch.Core.Compatibility;
using Skywatch.Observatory.Text;
using UnityEngine;

namespace Skywatch
{
    /// <summary>
    /// Runs once when KSP loads the assembly. Its log line is the first smoke test:
    /// "[Skywatch] Skywatch x.y.z loaded" in KSP.log means the build pipeline works.
    /// Also a handy first breakpoint for testing the debugger. Applies the Harmony patches once, unless a mod
    /// Skywatch cannot run with is installed: then Skywatch stays off for the session and says so in the main menu.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class Bootstrap : MonoBehaviour
    {
        /// <summary>True for the whole session when Skywatch must not do anything.</summary>
        internal static bool Disabled { get; private set; }

        private bool _waitingForMenu;

        private void Awake()
        {
#if DEBUG
            Dev.PerfProbe.Install();
            var probeStart = System.Diagnostics.Stopwatch.GetTimestamp();
            try { AwakeCore(); }
            finally { Dev.PerfProbe.Manual("Bootstrap.Awake", probeStart); }
        }

        private void AwakeCore()
        {
#endif
            var version = typeof(Bootstrap).Assembly.GetName().Version;
            Log.Info($"Skywatch {version} loaded");
            DontDestroyOnLoad(this);
            GameEvents.onLanguageSwitched.Add(OnLanguageSwitched);
            Disabled = ResearchBodiesInstalled();
            if (!Disabled)
            {
                Patches.PatchRegistry.ApplyAll();
                Compatibility.CompatRegistry.ApplyAll();
                return;
            }
            Log.Warn("ResearchBodies is installed: Skywatch is disabled.");
            GameEvents.onLevelWasLoadedGUIReady.Add(OnLevelLoaded);
            _waitingForMenu = true;
        }

        private void OnDestroy()
        {
            GameEvents.onLanguageSwitched.Remove(OnLanguageSwitched);
            StopWaiting();
        }

        private void OnLanguageSwitched() => Loc.OnLanguageSwitched();

        private void OnLevelLoaded(GameScenes scene)
        {
            if (scene != GameScenes.MAINMENU) return;
            StopWaiting();
            try
            {
                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("SkywatchDisabled", ObservatoryText.DisabledText, ObservatoryText.DisabledTitle, HighLogic.UISkin,
                        new DialogGUIButton(ObservatoryText.DialogOk, () => { })),
                    false, HighLogic.UISkin);
                Log.Info("Disabled message shown.");
            }
            catch (Exception e)
            {
                Log.Exception(e, "Bootstrap.OnLevelLoaded");
            }
        }

        private void StopWaiting()
        {
            if (!_waitingForMenu) return;
            _waitingForMenu = false;
            GameEvents.onLevelWasLoadedGUIReady.Remove(OnLevelLoaded);
        }

        private static bool ResearchBodiesInstalled()
        {
            try
            {
                // Every plugin assembly is loaded before the Instantly addons start.
                var names = new List<string>();
                foreach (var loaded in AssemblyLoader.loadedAssemblies)
                {
                    if (loaded != null && loaded.assembly != null) names.Add(loaded.assembly.GetName().Name);
                }
                return ConflictingMods.HasResearchBodies(names);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Bootstrap.ResearchBodiesInstalled");
                return false;
            }
        }
    }
}
