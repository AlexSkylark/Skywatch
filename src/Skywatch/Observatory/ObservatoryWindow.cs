using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Levels;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The Observatory window: the instrument's panel, the catalog of known bodies (docs/specs/v0.01-observatory-ui.md)
    /// with the selected body's details (other file) and the observation log. Opened by the KSC building (Space Center)
    /// or by a stock toolbar button, which exists wherever Core's entry-point rule asks for one.
    ///
    /// Added by SkywatchScenario.OnAwake, so Start() runs after OnLoad; destroyed explicitly with the scenario. The
    /// toolbar keeps mod buttons across scenes (it only hides them), so the button is removed on
    /// onGUIApplicationLauncherUnreadifying and in OnDestroy, and added behind one null guard (now if the launcher is
    /// ready, else on onGUIApplicationLauncherReady). Rows come only from ObservatoryCatalog; body data (display names)
    /// is read only for entries the catalog returned. The catalog is rebuilt once on the next frame after a state
    /// change, never inside OnGUI. While the mouse is over the window an input lock stops clicks reaching KSC
    /// buildings or the Tracking Station map; it is released whenever the window is not under the mouse.
    /// </summary>
    internal sealed partial class ObservatoryWindow : MonoBehaviour
    {
        private const string LockId = "SkywatchObservatoryWindow";
        private const int WindowId = 0x5357_0002; // "SW" + 2
        // Wide enough for every fixed sentence on one line, with the scroll bar, at any UI scale; report paragraphs wrap.
        private const float WindowWidth = 840f;
        private const float WindowHeight = 600f;
        // Footer toggles share one row; the survey and Close buttons keep a fixed width instead of stretching.
        // Narrow enough to leave room for the body's vertical scrollbar.
        private const float ToggleButtonWidth = WindowWidth / 2f - 35f;
        // With a section open the window grows to this, never past the screen; what does not fit scrolls.
        private const float ExpandedHeight = 900f;
        private const float ScreenMargin = 20f;
        private const float SurveyButtonWidth = 320f;
        private const float CloseButtonWidth = 160f;
        private const float RebuildIntervalSeconds = 5f;
        private const float PanelIntervalSeconds = 1f;
        // A building that never says whether it works must not leave the Space Center without any way in.
        private const float BuildingWaitSeconds = 20f;

        /// <summary>One drawn row (built at rebuild time, so OnGUI allocates nothing for the list).</summary>
        internal sealed class Row
        {
            public string BodyName;
            /// <summary>Display name plus the home tag; indentation and state are drawn separately so columns align.</summary>
            public string Label;
            public string StateText;

            /// <summary>
            /// "magnitude N now" seen from the KSC, with the closest approach for Resolved and Surveyed bodies; ""
            /// for stars, the home world and invalid data.
            /// </summary>
            public string MagnitudeText = "";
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
        private Vector2 _logScroll;
        private Vector2 _bodyScroll;
        private bool _showHow;
        private bool _showLog;
        private float _nextRebuild;
        private float _nextPanel;

        // Observatory panel, rebuilt in Update (once per second and on changes) so OnGUI allocates nothing.
        private readonly List<string> _panelLines = new List<string>();
        private readonly List<string> _logLines = new List<string>();
        // Which log lines are a report's body, drawn indented (by layout, so wrapped lines stay indented too).
        private readonly List<bool> _logIndented = new List<bool>();
        private string _activityText;
        private Core.Survey.Activity _runningActivity;
        private string _surveyLabel;
        private string _surveyDetail;
        private string _surveyReason;
        private string _upgradeLabel;
        private string _upgradeDetail;
        private string _upgradeReason;
        private bool _bringToFront;
        private float _startedAt;
        private bool _subscribed;

        // Non-wrapping styles for everything that shows a body name (the skin's styles wrap at spaces, which split
        // names such as "The Sun" over two lines). Created once, on the first OnGUI, from the game's skin.
        private const float IndentPerDepth = 18f;
        private const float StateColumnWidth = 110f;
        private const float MagnitudeColumnWidth = 370f;

        private static GUIStyle _rowStyle;
        private static GUIStyle _stateStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _textStyle;
        private static GUIStyle _noteStyle;

        /// <summary>The running activity's line, and why the survey button is disabled (the automated tests read these).</summary>
        internal string ActivityText => _activityText;

        internal string SurveyReason => _surveyReason;

        /// <summary>The upgrade button's text (null without one) and why it cannot be used (null if it can).</summary>
        internal string UpgradeLabel => _upgradeLabel;

        internal string UpgradeReason => _upgradeReason;

        /// <summary>Scrolls the observation log to its oldest entry (the automated tests screenshot it).</summary>
        internal void ScrollLogToEnd() => _logScroll.y = 100000f;

        /// <summary>The rows the window draws (self-tests read these).</summary>
        internal IList<Row> Rows => _rows;

        internal bool IsDirty => _dirty;

        internal string SelectedBody => _selected;

        internal ApplicationLauncherButton Button => _button;

        internal bool IsOpen => _open;

        /// <summary>The window in screen pixels, from the top-left corner.</summary>
        internal Rect ScreenRect => new Rect(_windowRect.x * Scale, _windowRect.y * Scale, _windowRect.width * Scale,
            _windowRect.height * Scale);

        /// <summary>Opens or closes the collapsible sections (the automated in-game tests screenshot them).</summary>
        internal void ShowSections(bool observationLog, bool howItWorks)
        {
            _showLog = observationLog;
            _showHow = howItWorks;
        }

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
                _startedAt = Time.unscaledTime;

                SyncButton();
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

        private void OnStateChanged(string bodyName, DiscoveryState oldState, DiscoveryState newState) => MarkDirty();

        private void OnLauncherReady() => SyncButton();

        /// <summary>Whether this scene should have the toolbar button now (Core's entry-point rule).</summary>
        internal bool WantsButton()
        {
            if (!_active) return false;
            var scene = HighLogic.LoadedScene == GameScenes.SPACECENTER
                ? ObservatoryScene.SpaceCenter
                : ObservatoryScene.TrackingStation;
            var availability = Building.BuildingStatus.Availability;
            // While the building is still being set up there is nothing to decide, unless it never reports.
            if (scene == ObservatoryScene.SpaceCenter && availability == Building.BuildingAvailability.Pending &&
                Time.unscaledTime - _startedAt < BuildingWaitSeconds)
                return false;
            return EntryPoints.ShowsToolbarButton(scene, availability == Building.BuildingAvailability.Available,
                SettingsLoader.Current.ToolbarButton);
        }

        private void SyncButton()
        {
            if (!ApplicationLauncher.Ready) return;
            var wanted = WantsButton();
            if (wanted && _button == null)
            {
                AddButton();
                if (_open && _button != null) _button.SetTrue(false);
            }
            else if (!wanted && _button != null)
            {
                RemoveButton();
            }
        }

        /// <summary>The building's click: same window as the button; an open window comes to the front.</summary>
        internal void Open()
        {
            if (!_active) return;
            if (!_open)
            {
                if (_button != null) _button.SetTrue(false);
                OnButtonOn();
            }
            _bringToFront = true;
        }

        private void OnLauncherUnreadifying(GameScenes scene) => RemoveButton();

        private void OnSceneLoadRequested(GameScenes scene)
        {
            _open = false;
            ReleaseLock();
            LevelUpgrade.Abandon();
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

        internal void Close()
        {
            _open = false;
            ReleaseLock();
            if (_button != null) _button.SetFalse(false);
        }

        private void Update()
        {
            if (!_active) return;
            SyncButton();
            var time = Time.unscaledTime;
            if (_open && time >= _nextRebuild) _dirty = true; // magnitudes change with time
            if (_dirty)
            {
                Rebuild();
                _nextRebuild = time + RebuildIntervalSeconds;
                _nextPanel = 0f;
            }
            if (_open && time >= _nextPanel)
            {
                RefreshPanel();
                RefreshDetails();
                _nextPanel = time + PanelIntervalSeconds;
            }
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
                var sky = new Sky(scenario);
                var now = Planetarium.GetUniversalTime();
                foreach (var entry in ObservatoryCatalog.Build(scenario.Ledger, scenario.Hierarchy, descriptors))
                {
                    // Magnitude now, seen from the KSC: only for listed bodies (Core returned them), never for hidden ones.
                    var magnitude = sky.Magnitude(entry.BodyName, now);
                    var magnitudeText = ObservatoryText.MagnitudeNow(magnitude);
                    if (magnitude.HasValue && !_discoveryOff && entry.VisibleState < DiscoveryState.Characterized)
                    {
                        var outlook = ApproachOf(sky, entry.BodyName, now, out _);
                        if (outlook.HasValue) magnitudeText += "  ·  " + ObservatoryText.Approach(outlook.Value);
                    }

                    // Body data is read only for entries Core returned.
                    var display = DisplayName(bodies, entry.BodyName);
                    var parentDisplay = entry.ParentName != null ? DisplayName(bodies, entry.ParentName) : null;
                    var label = display + (entry.IsHomeWorld ? "  (" + ObservatoryText.HomeTag + ")" : "");
                    _rows.Add(new Row
                    {
                        BodyName = entry.BodyName,
                        Label = label,
                        StateText = ObservatoryText.State(entry.VisibleState),
                        MagnitudeText = magnitudeText,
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
            RefreshLog(scenario);
        }

        /// <summary>Marks the catalog, panel and log for a rebuild on the next frame (state changed, report added).</summary>
        internal void MarkDirty()
        {
            _dirty = true;
            ForgetApproaches();
        }

        /// <summary>Observatory panel texts: level, capability, running activity or the survey button and its reason.</summary>
        private void RefreshPanel()
        {
            _panelLines.Clear();
            _activityText = null;
            _runningActivity = null;
            _surveyLabel = null;
            _surveyDetail = null;
            _surveyReason = null;
            _upgradeLabel = null;
            _upgradeDetail = null;
            _upgradeReason = null;
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || scenario.Observatory == null || _discoveryOff) return;

            try
            {
                var capability = KscObservatory.Current().Capability;
                _panelLines.Add(ObservatoryText.LevelLine(
                    LevelPurchase.EffectiveLevel(scenario.Observatory.Level, SettingsLoader.Current)));
                _panelLines.Add(ObservatoryText.ReachLine(capability.Reach) + "  ·  " + ObservatoryText.SpeedLine(capability.Speed));
                _panelLines.Add(ObservatoryText.CapacityLine(capability.ConfirmationCapacity));
                RefreshUpgrade();

                var planet = ActivityController.HomePlanet(scenario);
                var planetName = ReportText.Name(planet);
                var running = scenario.Observatory.ActivityOf(KscObservatory.Id);
                if (running != null)
                {
                    var now = Planetarium.GetUniversalTime();
                    var total = Math.Max(1e-6, running.EndUT - running.StartUT);
                    var progress = Math.Max(0, Math.Min(1, (now - running.StartUT) / total));
                    var name = ReportText.Name(running.TargetBody ?? running.Region);
                    _activityText = ObservatoryText.Running(running.Kind, name, running.EndUT - now, progress);
                    _runningActivity = running;
                }
                // The survey button stays while another kind of activity runs, to say why it cannot be used.
                if (running == null || running.Kind != Core.Survey.ActivityKinds.SurveySurroundings)
                {
                    _surveyReason = ActivityController.WhyNotSurvey(scenario);
                    if (planet != null)
                    {
                        _surveyLabel = ObservatoryText.SurveyButton(planetName);
                        _surveyDetail = ObservatoryText.SurveyCostAndDuration(ActivityController.SurveyCost(scenario),
                            ActivityController.SurveyDurationSeconds(scenario));
                    }
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshPanel");
                _panelLines.Clear();
            }
        }

        /// <summary>The upgrade row; none in a game without discovery.</summary>
        private void RefreshUpgrade()
        {
            var decision = LevelUpgrade.Current();
            if (decision == null || decision.Currency == PurchaseCurrency.None) return;
            if (decision.NextLevel == 0)
            {
                _upgradeReason = ObservatoryText.PurchaseReason(decision.Block);
                return;
            }
            _upgradeLabel = ObservatoryText.UpgradeButton(decision.NextLevel);
            _upgradeDetail = ObservatoryText.Price(decision.Currency, decision.Price);
            if (!decision.CanBuy) _upgradeReason = ObservatoryText.PurchaseReason(decision.Block);
        }

        private void RefreshLog(SkywatchScenario scenario)
        {
            _logLines.Clear();
            _logIndented.Clear();
            if (scenario == null || scenario.Observatory == null) return;
            try
            {
                foreach (var report in scenario.Observatory.Log)
                {
                    _logLines.Add(ReportText.Header(report));
                    _logIndented.Add(false);
                    foreach (var line in ReportText.Lines(report))
                    {
                        _logLines.Add(line);
                        _logIndented.Add(true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshLog");
                _logLines.Clear();
                _logIndented.Clear();
            }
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
                    // First open: centre of the screen (the clamp below handles screens smaller than the window).
                    _windowRect.x = Mathf.Max(0f, (Screen.width / s - WindowWidth) / 2f);
                    _windowRect.y = Mathf.Max(0f, (Screen.height / s - WindowHeight) / 2f);
                    _rectScale = s;
                }
                else if (!Mathf.Approximately(s, _rectScale))
                {
                    // GUI.matrix scales the position too: keep the top-left corner on the same screen point.
                    _windowRect.x *= _rectScale / s;
                    _windowRect.y *= _rectScale / s;
                    _rectScale = s;
                }
                // Fixed height for the current content, within the screen; set before clamping so a taller window moves up.
                var desired = _selected != null || !_discoveryOff && (_showLog || _showHow) ? ExpandedHeight : WindowHeight;
                var height = Mathf.Min(desired, Screen.height / s - ScreenMargin);
                _windowRect.height = height;
                // Keep the window on screen (in scaled space: the screen is Screen.width / s wide).
                _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width / s - _windowRect.width));
                _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, Screen.height / s - _windowRect.height));

                var previousSkin = GUI.skin;
                var previousMatrix = GUI.matrix;
                GUI.skin = HighLogic.Skin;
                EnsureStyles();
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
                _windowRect = GUILayout.Window(WindowId, _windowRect, DrawWindow, ObservatoryText.WindowTitle,
                    GUILayout.Width(WindowWidth), GUILayout.Height(height));
                if (_bringToFront)
                {
                    GUI.BringWindowToFront(WindowId);
                    _bringToFront = false;
                }
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.OnGUI");
            }
        }

        private static void EnsureStyles()
        {
            if (_rowStyle != null) return;
            var skin = GUI.skin;
            _rowStyle = new GUIStyle(skin.button) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _stateStyle = new GUIStyle(skin.button) { wordWrap = false, alignment = TextAnchor.MiddleRight };
            _titleStyle = new GUIStyle(skin.box) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _textStyle = new GUIStyle(skin.label) { wordWrap = false };
            // The skin does not stretch labels, which made wrapped text break long before the window edge.
            _noteStyle = new GUIStyle(skin.label) { wordWrap = true, stretchWidth = true };
        }

        private void DrawWindow(int id)
        {
            // The confirmation dialog is drawn by another UI system: keep clicks on it from reaching this window.
            var wasEnabled = GUI.enabled;
            if (LevelUpgrade.Confirming) GUI.enabled = false;
            // Everything but Close scrolls, so Close stays reachable at any UI scale or screen size.
            _bodyScroll = GUILayout.BeginScrollView(_bodyScroll);
            if (_discoveryOff)
            {
                GUILayout.Label(ObservatoryText.DiscoveryOff, _noteStyle);
                Measure(ObservatoryText.DiscoveryOff, _noteStyle);
            }
            else DrawPanel();

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(WindowHeight * 0.38f));
            if (_rows.Count == 0)
            {
                GUILayout.Label(ObservatoryText.NoBodiesKnown, _noteStyle);
                Measure(ObservatoryText.NoBodiesKnown, _noteStyle);
            }
            for (var i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                var isSelected = row.BodyName == _selected;
                // Indent in pixels (spaces have no fixed width in the skin's font) and keep the state in its own
                // fixed-width column, so names line up per depth and states line up across rows.
                GUILayout.BeginHorizontal();
                GUILayout.Space(row.Depth * IndentPerDepth);
                var clicked = GUILayout.Toggle(isSelected, row.Label, _rowStyle, GUILayout.ExpandWidth(true)) != isSelected;
                Measure(row.Label, _rowStyle);
                if (row.MagnitudeText.Length > 0)
                {
                    clicked |= GUILayout.Toggle(isSelected, row.MagnitudeText, _stateStyle, GUILayout.Width(MagnitudeColumnWidth)) != isSelected;
                    Measure(row.MagnitudeText, _stateStyle);
                }
                clicked |= GUILayout.Toggle(isSelected, row.StateText, _stateStyle, GUILayout.Width(StateColumnWidth)) != isSelected;
                Measure(row.StateText, _stateStyle);
                GUILayout.EndHorizontal();
                if (clicked)
                {
                    _selected = isSelected ? null : row.BodyName;
                    _nextPanel = 0f;
                }
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6f);
            var selected = _selected != null ? FindRow(_selected) : null;
            if (selected == null)
            {
                if (_rows.Count > 0)
                {
                    GUILayout.Label(ObservatoryText.SelectHint, _noteStyle);
                    Measure(ObservatoryText.SelectHint, _noteStyle);
                }
            }
            else
            {
                DrawDetails(selected);
            }

            if (!_discoveryOff)
            {
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                _showLog = GUILayout.Toggle(_showLog, ObservatoryText.ObservationLog, GUI.skin.button,
                    GUILayout.Width(ToggleButtonWidth));
                GUILayout.FlexibleSpace();
                _showHow = GUILayout.Toggle(_showHow, ObservatoryText.HowItWorks, GUI.skin.button,
                    GUILayout.Width(ToggleButtonWidth));
                GUILayout.EndHorizontal();
                if (_showLog)
                {
                    _logScroll = GUILayout.BeginScrollView(_logScroll, GUILayout.Height(WindowHeight * 0.25f));
                    if (_logLines.Count == 0)
                    {
                        GUILayout.Label(ObservatoryText.NoReports, _noteStyle);
                        Measure(ObservatoryText.NoReports, _noteStyle);
                    }
                    for (var i = 0; i < _logLines.Count; i++)
                    {
                        GUILayout.BeginHorizontal();
                        if (_logIndented[i]) GUILayout.Space(IndentPerDepth);
                        GUILayout.Label(_logLines[i], _noteStyle);
                        Measure(_logLines[i], _noteStyle);
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndScrollView();
                }
                if (_showHow)
                {
                    for (var i = 0; i < ObservatoryText.HowItWorksLines.Length; i++)
                    {
                        GUILayout.Label(ObservatoryText.HowItWorksLines[i], _noteStyle);
                        Measure(ObservatoryText.HowItWorksLines[i], _noteStyle);
                    }
                }
            }

            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(ObservatoryText.Close, GUILayout.Width(CloseButtonWidth))) Close();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUI.enabled = wasEnabled;
            GUI.DragWindow();
        }

        private void DrawUpgrade()
        {
            if (_upgradeLabel != null)
            {
                GUILayout.BeginHorizontal();
                var enabled = GUI.enabled;
                GUI.enabled = enabled && _upgradeReason == null;
                if (GUILayout.Button(_upgradeLabel, GUILayout.Width(SurveyButtonWidth)))
                {
                    LevelUpgrade.Request();
                    _nextPanel = 0f;
                }
                GUI.enabled = enabled;
                var note = _upgradeReason == null ? _upgradeDetail : _upgradeDetail + "  ·  " + _upgradeReason;
                GUILayout.Label(note, _noteStyle, GUILayout.ExpandWidth(true));
                Measure(note, _noteStyle);
                GUILayout.EndHorizontal();
            }
            else if (_upgradeReason != null)
            {
                GUILayout.Label(_upgradeReason, _noteStyle);
                Measure(_upgradeReason, _noteStyle);
            }
        }

        private void DrawPanel()
        {
            for (var i = 0; i < _panelLines.Count; i++)
            {
                GUILayout.Label(_panelLines[i], _textStyle);
                Measure(_panelLines[i], _textStyle);
            }
            DrawUpgrade();

            if (_activityText != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(_activityText, _noteStyle, GUILayout.ExpandWidth(true));
                Measure(_activityText, _noteStyle);
                if (GUILayout.Button(ObservatoryText.Cancel, GUILayout.Width(70f)) && ActivityController.Instance != null)
                {
                    ActivityController.Instance.Cancel(_runningActivity);
                    _nextPanel = 0f;
                }
                GUILayout.EndHorizontal();
            }
            if (_surveyLabel != null)
            {
                // Button with its cost and duration (or why it is disabled) beside it.
                GUILayout.BeginHorizontal();
                var enabled = GUI.enabled;
                GUI.enabled = _surveyReason == null;
                if (GUILayout.Button(_surveyLabel, GUILayout.Width(SurveyButtonWidth)) && ActivityController.Instance != null)
                {
                    ActivityController.Instance.StartSurvey();
                    _nextPanel = 0f;
                }
                GUI.enabled = enabled;
                GUILayout.Label(_surveyReason ?? _surveyDetail, _noteStyle, GUILayout.ExpandWidth(true));
                Measure(_surveyReason ?? _surveyDetail, _noteStyle);
                GUILayout.EndHorizontal();
            }
            else if (_surveyReason != null && _activityText == null)
            {
                GUILayout.Label(_surveyReason, _noteStyle);
                Measure(_surveyReason, _noteStyle);
            }
            GUILayout.Space(4f);
        }
    }
}
