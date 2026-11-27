#if DEBUG
using Skywatch.Core.Discovery;
using UnityEngine;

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
        private Rect _rect = new Rect(80, 80, 420, 480);
        private Vector2 _scroll;
        private bool _visible;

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
                SetAll(ledger, DiscoveryState.Unknown);
            if (GUILayout.Button("All Characterized"))
                SetAll(ledger, DiscoveryState.Characterized);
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

            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var name in new System.Collections.Generic.List<string>(ledger.BodyNames))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(name, GUILayout.Width(110));
                GUILayout.Label(ledger.Get(name).ToString(), GUILayout.Width(95));
                if (GUILayout.Button("U", GUILayout.Width(26))) ledger.ForceSet(name, DiscoveryState.Unknown);
                if (GUILayout.Button("R", GUILayout.Width(26))) ledger.ForceSet(name, DiscoveryState.Resolved);
                if (GUILayout.Button("S", GUILayout.Width(26))) ledger.ForceSet(name, DiscoveryState.Surveyed);
                if (GUILayout.Button("C", GUILayout.Width(26))) ledger.ForceSet(name, DiscoveryState.Characterized);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUI.DragWindow();
        }

        private static void SetAll(DiscoveryLedger ledger, DiscoveryState state)
        {
            foreach (var name in new System.Collections.Generic.List<string>(ledger.BodyNames))
                ledger.ForceSet(name, state);
            Log.Info($"[DEV] All bodies set to {state}.");
        }
    }
}
#endif
