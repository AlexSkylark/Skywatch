using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The v0.01 Observatory window: a read-only catalog of known bodies (docs/specs/v0.01-observatory-ui.md),
    /// toggled by a stock toolbar button in the Space Center and Tracking Station.
    ///
    /// Added by SkywatchScenario.OnAwake, so Start() runs after OnLoad; destroyed explicitly with the scenario. The
    /// toolbar keeps mod buttons across scenes (it only hides them), so the button is removed on
    /// onGUIApplicationLauncherUnreadifying and in OnDestroy, and added behind one null guard (now if the launcher is
    /// ready, else on onGUIApplicationLauncherReady). Rows come only from ObservatoryCatalog; body data (display names)
    /// is read only for entries the catalog returned. The catalog is rebuilt once on the next frame after a state
    /// change, never inside OnGUI. While the mouse is over the window an input lock stops clicks reaching KSC
    /// buildings or the Tracking Station map; it is released whenever the window is not under the mouse.
    /// </summary>
    internal sealed class ObservatoryWindow : MonoBehaviour
    {
        private const string LockId = "SkywatchObservatoryWindow";
        private const int WindowId = 0x5357_0002; // "SW" + 2
        private const float WindowWidth = 340f;
        private const float WindowHeight = 420f;

        /// <summary>One drawn row (built at rebuild time, so OnGUI allocates nothing for the list).</summary>
        internal sealed class Row
        {
            public string BodyName;
            public string Label;
            public string DisplayName;
            public string ParentDisplayName;
            public DiscoveryState VisibleState;
            public BodyRole Role;
            public int Depth;
        }

        // Position kept for the rest of the game session (not saved). Width/height grow with content.
        // Stored in unscaled GUI coordinates; _rectScale is the UI scale it was stored under.
        private static Rect _windowRect = new Rect(-1f, -1f, WindowWidth, WindowHeight);
        private static float _rectScale = 1f;

        public static ObservatoryWindow Instance { get; private set; }

        private readonly List<Row> _rows = new List<Row>();
        private DiscoveryLedger _ledger;
        private ApplicationLauncherButton _button;
        private bool _active;
        private bool _open;
        private bool _dirty = true;
        private bool _lockSet;
        private bool _discoveryOff;
        private string _selected;
        private Vector2 _scroll;
        private bool _subscribed;

        /// <summary>The rows the window draws (self-tests read these).</summary>
        internal IList<Row> Rows => _rows;

        internal bool IsDirty => _dirty;

        internal string SelectedBody => _selected;

        internal ApplicationLauncherButton Button => _button;

        internal bool IsOpen => _open;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            try
            {
                var scene = HighLogic.LoadedScene;
                _active = scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION;
                if (!_active) return;

                var scenario = SkywatchScenario.Instance;
                if (scenario != null)
                {
                    _ledger = scenario.Ledger;
                    _ledger.StateChanged += OnStateChanged;
                }

                GameEvents.onGUIApplicationLauncherReady.Add(OnLauncherReady);
                GameEvents.onGUIApplicationLauncherUnreadifying.Add(OnLauncherUnreadifying);
                GameEvents.onGameSceneLoadRequested.Add(OnSceneLoadRequested);
                _subscribed = true;

                if (ApplicationLauncher.Ready) AddButton();
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.Start");
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_ledger != null) _ledger.StateChanged -= OnStateChanged;
                if (_subscribed)
                {
                    GameEvents.onGUIApplicationLauncherReady.Remove(OnLauncherReady);
                    GameEvents.onGUIApplicationLauncherUnreadifying.Remove(OnLauncherUnreadifying);
                    GameEvents.onGameSceneLoadRequested.Remove(OnSceneLoadRequested);
                }
                ReleaseLock();
                RemoveButton();
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.OnDestroy");
            }
            if (Instance == this) Instance = null;
        }

        private void OnStateChanged(string bodyName, DiscoveryState oldState, DiscoveryState newState) => _dirty = true;

        private void OnLauncherReady() => AddButton();

        private void OnLauncherUnreadifying(GameScenes scene) => RemoveButton();

        private void OnSceneLoadRequested(GameScenes scene)
        {
            _open = false;
            ReleaseLock();
        }

        private void AddButton()
        {
            if (!_active || _button != null || ApplicationLauncher.Instance == null) return;
            try
            {
                _button = ApplicationLauncher.Instance.AddModApplication(
                    OnButtonOn, OnButtonOff, null, null, null, null,
                    ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.TRACKSTATION,
                    ToolbarIcon.Get());
                Log.Debug($"Observatory button added in {HighLogic.LoadedScene}.");
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.AddButton");
            }
        }

        private void RemoveButton()
        {
            if (_button == null) return;
            try
            {
                if (ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(_button);
                Log.Debug("Observatory button removed.");
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RemoveButton");
            }
            _button = null;
        }

        private void OnButtonOn()
        {
            _open = true;
            _dirty = true;
        }

        private void OnButtonOff()
        {
            _open = false;
            ReleaseLock();
        }

        private void Close()
        {
            _open = false;
            ReleaseLock();
            if (_button != null) _button.SetFalse(false);
        }

        private void Update()
        {
            if (!_active) return;
            if (_dirty) Rebuild();
            UpdateInputLock();
        }

        /// <summary>Rebuilds the rows from Core. On failure shows nothing rather than stale or partial data.</summary>
        internal void Rebuild()
        {
            _dirty = false;
            _rows.Clear();
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || FlightGlobals.fetch == null || FlightGlobals.Bodies == null) return;

            try
            {
                scenario.EnsureAllBodiesKnown();
                _discoveryOff = !DiscoveryDefaults.HidesBodies(scenario.Mode);

                var bodies = new Dictionary<string, CelestialBody>(StringComparer.Ordinal);
                foreach (var body in FlightGlobals.Bodies)
                {
                    if (body != null && !bodies.ContainsKey(body.bodyName)) bodies[body.bodyName] = body;
                }

                var descriptors = SkywatchScenario.DescribeBodies();
                foreach (var entry in ObservatoryCatalog.Build(scenario.Ledger, scenario.Hierarchy, descriptors))
                {
                    // Body data is read only for entries Core returned.
                    var display = DisplayName(bodies, entry.BodyName);
                    var parentDisplay = entry.ParentName != null ? DisplayName(bodies, entry.ParentName) : null;
                    var label = new string(' ', entry.Depth * 4) + display +
                                (entry.IsHomeWorld ? "  (" + ObservatoryText.HomeTag + ")" : "") +
                                "  -  " + ObservatoryText.State(entry.VisibleState);
                    _rows.Add(new Row
                    {
                        BodyName = entry.BodyName,
                        Label = label,
                        DisplayName = display,
                        ParentDisplayName = parentDisplay,
                        VisibleState = entry.VisibleState,
                        Role = entry.Role,
                        Depth = entry.Depth,
                    });
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.Rebuild");
                _rows.Clear();
            }

            if (_selected != null && FindRow(_selected) == null) _selected = null;
        }

        private static string DisplayName(Dictionary<string, CelestialBody> bodies, string bodyName)
        {
            return bodies.TryGetValue(bodyName, out var body) && body != null
                ? body.displayName.LocalizeRemoveGender()
                : bodyName;
        }

        private Row FindRow(string bodyName)
        {
            for (var i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].BodyName == bodyName) return _rows[i];
            }
            return null;
        }

        private static float Scale => GameSettings.UI_SCALE > 0f ? GameSettings.UI_SCALE : 1f;

        private bool Drawable => _open && ApplicationLauncher.Ready; // hidden while a KSC facility screen is open

        /// <summary>Locks KSC/Tracking Station clicks while the mouse is over the (scaled) window, unlocks otherwise.</summary>
        private void UpdateInputLock()
        {
            var over = false;
            if (Drawable)
            {
                var s = Scale;
                var screenRect = new Rect(_windowRect.x * s, _windowRect.y * s, _windowRect.width * s, _windowRect.height * s);
                var mouse = Input.mousePosition;
                over = screenRect.Contains(new Vector2(mouse.x, Screen.height - mouse.y));
            }

            if (over && !_lockSet)
            {
                // Never KSC_UI together with TIMEWARP: the Space Center pauses time when KSC_ALL is locked.
                var locks = HighLogic.LoadedScene == GameScenes.SPACECENTER
                    ? ControlTypes.KSC_FACILITIES | ControlTypes.CAMERACONTROLS
                    : ControlTypes.MAP_UI | ControlTypes.CAMERACONTROLS | ControlTypes.TARGETING;
                InputLockManager.SetControlLock(locks, LockId);
                _lockSet = true;
            }
            else if (!over && _lockSet)
            {
                ReleaseLock();
            }
        }

        private void ReleaseLock()
        {
            InputLockManager.RemoveControlLock(LockId);
            _lockSet = false;
        }

        internal static bool LockHeld() => InputLockManager.GetControlLock(LockId) != ControlTypes.None;

        private void OnGUI()
        {
            if (!_active || !Drawable) return;
            try
            {
                var s = Scale;
                if (_windowRect.x < 0f)
                {
                    // First open: right side, below the toolbar, away from the vessel list and the Quit button.
                    _windowRect.x = Screen.width / s - WindowWidth - 60f;
                    _windowRect.y = 90f;
                    _rectScale = s;
                }
                else if (!Mathf.Approximately(s, _rectScale))
                {
                    // GUI.matrix scales the position too: keep the top-left corner on the same screen point.
                    _windowRect.x *= _rectScale / s;
                    _windowRect.y *= _rectScale / s;
                    _rectScale = s;
                }
                // Keep the window on screen (in scaled space: the screen is Screen.width / s wide).
                _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width / s - _windowRect.width));
                _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, Screen.height / s - _windowRect.height));

                var previousSkin = GUI.skin;
                var previousMatrix = GUI.matrix;
                GUI.skin = HighLogic.Skin;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
                _windowRect = GUILayout.Window(WindowId, _windowRect, DrawWindow, ObservatoryText.WindowTitle,
                    GUILayout.Width(WindowWidth), GUILayout.Height(WindowHeight));
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.OnGUI");
            }
        }

        private void DrawWindow(int id)
        {
            if (_discoveryOff) GUILayout.Label(ObservatoryText.DiscoveryOff);

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(WindowHeight * 0.55f));
            if (_rows.Count == 0)
            {
                GUILayout.Label(ObservatoryText.NoBodiesKnown);
            }
            for (var i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                var isSelected = row.BodyName == _selected;
                if (GUILayout.Toggle(isSelected, row.Label, GUI.skin.button) != isSelected)
                    _selected = isSelected ? null : row.BodyName;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6f);
            var selected = _selected != null ? FindRow(_selected) : null;
            if (selected == null)
            {
                if (_rows.Count > 0) GUILayout.Label(ObservatoryText.SelectHint);
            }
            else
            {
                GUILayout.Label(selected.DisplayName, GUI.skin.box);
                GUILayout.Label(ObservatoryText.StateLabel + ": " + ObservatoryText.State(selected.VisibleState));
                GUILayout.Label(ObservatoryText.RoleLabel + ": " + ObservatoryText.Role(selected.Role));
                if (selected.ParentDisplayName != null) GUILayout.Label(ObservatoryText.Orbits(selected.ParentDisplayName));
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(ObservatoryText.Close)) Close();
            GUI.DragWindow();
        }
    }
}
