using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Levels;
using UnityEngine;
using Skywatch.PerSave;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The Observatory window, top to bottom: a header line (and the running activity), the sky band with its summary line
    /// (other file), the catalog of known bodies (docs/specs/v0.01-observatory-ui.md) beside the selected body's details
    /// (other file), and the Observation log / How it works tabs. Everything is placed with explicit rectangles from texts
    /// built outside OnGUI; the only scrolling areas are the catalog and the tabs.
    /// Drawn with its own dark skin. Opened by the KSC building (Space Center)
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
        private const float WindowWidth = 880f;
        // Without discovery there is only the catalog and the details.
        private const float WindowHeight = 600f;
        // With the sky the window grows to this, never past the screen: the log takes what is left.
        private const float ExpandedHeight = 860f;
        // The game's bar with funds, reputation and science, in the window's units (it scales with the UI too): the
        // window stays under it.
        internal const float TopBar = 40f;
        // The bar under the last divider, with the Close button.
        internal const float FooterHeight = ButtonHeight + 2f * SectionGap;
        private const float BottomMargin = 6f;

        private const float Padding = 14f;
        internal const float TitleHeight = 32f;
        private const float ContentWidth = WindowWidth - 2f * Padding;
        private const float Gap = 8f;
        // Space on each side of the line between two sections.
        private const float SectionGap = 10f;
        private const float LineHeight = 18f;
        // Extra space above and below the header (the level line and the running activity).
        private const float HeaderAir = 8f;
        private const float ButtonHeight = 24f;
        private const float CatalogWidth = 400f;
        private const float RowHeight = 26f;
        private const float MarkerSize = 10f;
        private const float ColumnsMaxHeight = 340f;
        private const float ColumnsMinHeight = 220f;
        private const float LogMinHeight = 60f;
        // Minimum widths: a language whose text is longer widens them (measured, see FitWidths).
        private const float CancelButtonWidth = 70f;
        private const float CloseButtonWidth = 100f;
        private float _cancelWidth = CancelButtonWidth;
        private float _closeWidth = CloseButtonWidth;
        private const float RebuildIntervalSeconds = 5f;
        private const float PanelIntervalSeconds = 1f;
        // A building that never says whether it works must not leave the Space Center without any way in.
        private const float BuildingWaitSeconds = 20f;

        /// <summary>One drawn row (built at rebuild time, so OnGUI allocates nothing for the list).</summary>
        internal sealed class Row
        {
            public string BodyName;
            /// <summary>Display name.</summary>
            public string Label;
            public string StateText;

            /// <summary>"magnitude N now" seen from the KSC; "" for stars, the home world and invalid data.</summary>
            public string MagnitudeText = "";
            public string DisplayName;
            public string ParentDisplayName;
            public DiscoveryState VisibleState;
            public BodyRole Role;
            public int Depth;
            /// <summary>The row says "faint companions" and its marker has the halo.</summary>
            public bool Companions;
            /// <summary>The quiet text after the name: home, magnitude, faint companions.</summary>
            public string Info = "";
            /// <summary>The same without the "faint companions" tag (the halo says it too), for a language where it does not fit.</summary>
            public string InfoShort = "";
            public Color Color;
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
        private bool _showHow;
        private float _nextRebuild;
        private float _nextPanel;

        // Header and activity, rebuilt in Update (once per second and on changes) so OnGUI allocates nothing.
        private string _levelText;
        private string _statsText;
        private string _activityTitle;
        private string _activityRest;
        private readonly List<string> _logLines = new List<string>();
        // How it works, with the home planet's name.
        private readonly List<string> _howLines = new List<string>();
        // Which log lines are a report's body, drawn indented (by layout, so wrapped lines stay indented too).
        private readonly List<bool> _logIndented = new List<bool>();
        private string _activityText;
        private Core.Survey.Activity _runningActivity;
        private string _surveyReason;
        private string _upgradeLabel;
        private readonly GUIContent _upgradeButton = new GUIContent();
        private string _upgradeReason;
        private bool _bringToFront;
        private float _startedAt;
        private bool _subscribed;

        private const float IndentPerDepth = 20f;
        private const float StateColumnWidth = 100f;
        private float _stateWidth = StateColumnWidth;

        // The skin and the styles built from it die with the window, so none of them is static.
        private ObservatorySkin _skin;
        private GUIStyle _textStyle;
        private GUIStyle _noteStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _nameStyle;
        private GUIStyle _infoStyle;
        private GUIStyle _rightStyle;
        private GUIStyle _warningStyle;
        private GUIStyle _activityStyle;
        private GUIStyle _secondaryStyle;
        private GUIStyle _secondaryNoteStyle;
        private GUIStyle _italicStyle;
        private GUIStyle _headingStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _tabActiveStyle;
        private readonly GUIStyle[] _stateStyles = new GUIStyle[4];

        // Reused so that measuring a text does not allocate.
        private readonly GUIContent _scratch = new GUIContent();
        private readonly GUIContent _titleContent = new GUIContent();
        private GUI.WindowFunction _drawWindow;

        // The catalog's area inside the window, as last drawn.
        private Rect _catalogRect;

        // Wrapped heights of the tab's lines, measured when the lines change.
        private readonly List<float> _tabHeights = new List<float>();
        private bool _tabStale = true;
        private bool _tabMeasuredHow;
        private float _tabHeight;

        /// <summary>The running activity's line, and why the survey button is disabled (the automated tests read these).</summary>
        internal string ActivityText => _activityText;

        /// <summary>Why a survey of the surroundings cannot start now, or null.</summary>
        internal string SurveyReason => _surveyReason;

        /// <summary>The upgrade button's text (null without one) and why it cannot be used (null if it can).</summary>
        internal string UpgradeLabel => _upgradeLabel;

        internal string UpgradeReason => _upgradeReason;

        /// <summary>Scrolls the observation log to its oldest entry (the automated tests screenshot it).</summary>
        internal void ScrollLogToEnd() => _logScroll.y = 100000f;

        /// <summary>A catalog row's place inside the window, as drawn (the automated tests click it).</summary>
        internal Rect CatalogRowRect(int index) =>
            new Rect(_catalogRect.x, _catalogRect.y - _scroll.y + index * RowHeight, _catalogRect.width, RowHeight);

        /// <summary>The rows the window draws (self-tests read these).</summary>
        internal IList<Row> Rows => _rows;

        internal bool IsDirty => _dirty;

        internal string SelectedBody => _selected;

        internal ApplicationLauncherButton Button => _button;

        internal bool IsOpen => _open;

        /// <summary>The window in screen pixels, from the top-left corner.</summary>
        internal Rect ScreenRect => new Rect(_windowRect.x * Scale, _windowRect.y * Scale, _windowRect.width * Scale,
            _windowRect.height * Scale);

        /// <summary>Chooses the tab: How it works when asked, the observation log otherwise.</summary>
        internal void ShowSections(bool observationLog, bool howItWorks)
        {
            _showHow = howItWorks;
            _logScroll = Vector2.zero;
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
                Loc.Changed += OnLanguageChanged;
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
                    Loc.Changed -= OnLanguageChanged;
                }
                ReleaseLock();
                RemoveButton();
                if (_skin != null) _skin.Destroy();
                _skin = null;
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

        /// <summary>The language changed while the game runs: every text is built again at the next update.</summary>
        private void OnLanguageChanged()
        {
            _dirty = true;
            _skyStale = true;
            _tabStale = true;
            _nextPanel = 0f;
        }

        private void OnButtonOn()
        {
            _open = true;
            _dirty = true;
            _skyStale = true;
            _selectedSector = 0;
            if (_selected == null) SelectHomePlanet();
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
            if (_open) FollowTime();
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
                _discoveryOff = !DiscoveryDefaults.HidesBodies(scenario.Mode, OptionsReader.Current());

                var bodies = new Dictionary<string, CelestialBody>(StringComparer.Ordinal);
                foreach (var body in FlightGlobals.Bodies)
                {
                    if (body != null && !bodies.ContainsKey(body.bodyName)) bodies[body.bodyName] = body;
                }

                var descriptors = scenario.Seen.Seen;
                var sky = new Sky(scenario);
                var now = Planetarium.GetUniversalTime();
                var catalog = ObservatoryCatalog.Build(scenario.Ledger, scenario.Hierarchy, descriptors);
                var listed = new List<string>();
                foreach (var entry in catalog) listed.Add(entry.BodyName);
                if (_open) RefreshSky(scenario, sky, listed, now);
                else if (_skyStale) ClearSky(); // a closed window keeps nothing that may be out of date

                foreach (var entry in catalog)
                {
                    // Magnitude now, seen from the KSC: only for listed bodies (Core returned them), never for hidden ones.
                    var magnitudeText = ObservatoryText.MagnitudeShort(sky.Magnitude(entry.BodyName, now));

                    // Body data is read only for entries Core returned.
                    var display = DisplayName(bodies, entry.BodyName);
                    var parentDisplay = entry.ParentName != null ? DisplayName(bodies, entry.ParentName) : null;
                    var companions = !_discoveryOff && _companions.Contains(entry.BodyName);
                    var info = new List<string>();
                    if (entry.IsHomeWorld) info.Add(ObservatoryText.HomeTag);
                    if (magnitudeText.Length > 0) info.Add(magnitudeText);
                    var infoShort = string.Join(ObservatoryText.Separator, info.ToArray());
                    if (companions) info.Add(ObservatoryText.FaintCompanionsShort);
                    _rows.Add(new Row
                    {
                        InfoShort = infoShort,
                        BodyName = entry.BodyName,
                        Label = display,
                        Info = string.Join(ObservatoryText.Separator, info.ToArray()),
                        StateText = ObservatoryText.State(entry.VisibleState),
                        MagnitudeText = magnitudeText,
                        DisplayName = display,
                        ParentDisplayName = parentDisplay,
                        VisibleState = entry.VisibleState,
                        Role = entry.Role,
                        Depth = entry.Depth,
                        Companions = companions,
                        Color = sky.IsStar(entry.BodyName)
                            ? SkyColors.Star(sky.Body(entry.BodyName))
                            : SkyColors.Body(sky.Body(entry.BodyName)),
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
            _skyStale = true;
            ForgetApproaches();
        }

        /// <summary>Header and activity texts, the survey reason and the region under the sky band.</summary>
        private void RefreshPanel()
        {
            _levelText = null;
            _statsText = null;
            _activityText = null;
            _runningActivity = null;
            _surveyReason = null;
            _upgradeLabel = null;
            _upgradeButton.text = "";
            _upgradeButton.tooltip = "";
            _upgradeReason = null;
            var scenario = SkywatchScenario.Instance;
            RefreshRegion(scenario);
            if (scenario == null || scenario.Observatory == null || _discoveryOff) return;

            try
            {
                var capability = KscObservatory.Current().Capability;
                _levelText = ObservatoryText.Level(
                    LevelPurchase.EffectiveLevel(scenario.Observatory.Level, SettingsLoader.Current));
                _statsText = ObservatoryText.Stats(capability.Reach, capability.Speed, capability.ConfirmationCapacity);
                RefreshUpgrade();

                var running = scenario.Observatory.ActivityOf(KscObservatory.Id);
                if (running != null)
                {
                    var now = Planetarium.GetUniversalTime();
                    var total = Math.Max(1e-6, running.EndUT - running.StartUT);
                    var progress = Math.Max(0, Math.Min(1, (now - running.StartUT) / total));
                    var name = running.Kind == Core.Survey.ActivityKinds.SurveySector
                        ? running.Region
                        : ReportText.Name(running.TargetBody ?? running.Region);
                    _activityTitle = ObservatoryText.RunningTitle(running.Kind, name);
                    _activityRest = ObservatoryText.RunningRest(running.EndUT - now, progress);
                    _activityText = _activityTitle + ObservatoryText.Separator + _activityRest;
                    _runningActivity = running;
                }
                if (running == null || running.Kind != Core.Survey.ActivityKinds.SurveySurroundings)
                    _surveyReason = ActivityController.WhyNotSurvey(scenario);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshPanel");
                _levelText = null;
                _statsText = null;
            }
        }

        /// <summary>The upgrade row; none in a game without discovery.</summary>
        private void RefreshUpgrade()
        {
            var state = LevelUpgrade.CurrentState();
            if (state == null || state.Decision.Currency == PurchaseCurrency.None) return;
            var decision = state.Decision;
            if (state.Project != null)
            {
                // The level shown stays the current one; pressing the button prioritises, then offers to cancel.
                _upgradeLabel = ObservatoryText.UnderConstruction(decision.BuildingLevel);
                _upgradeButton.text = ObservatoryText.UnderConstruction(decision.BuildingLevel) + " · " +
                                      ObservatoryText.ConstructionLeft(state.Remaining) +
                                      (state.Project.IsPriority ? " · " + ObservatoryText.ConstructionPriority : "");
                _upgradeButton.tooltip = ObservatoryText.ConstructionLeft(state.Remaining);
                return;
            }
            if (decision.NextLevel == 0)
            {
                _upgradeReason = ObservatoryText.PurchaseReason(decision.Block, decision.BuildingLevel);
                return;
            }
            _upgradeLabel = ObservatoryText.UpgradeButton(decision.NextLevel);
            _upgradeButton.text = ObservatoryText.UpgradeShort(decision.NextLevel, decision.Currency, decision.Price);
            _upgradeButton.tooltip = ObservatoryText.Price(decision.Currency, decision.Price);
            if (!decision.CanBuy) _upgradeReason = ObservatoryText.PurchaseReason(decision.Block, decision.BuildingLevel);
        }

        private void RefreshLog(SkywatchScenario scenario)
        {
            _logLines.Clear();
            _logIndented.Clear();
            _tabStale = true;
            if (scenario == null || scenario.Observatory == null) return;
            try
            {
                var homePlanet = ReportText.Name(ActivityController.HomePlanet(scenario));
                _howLines.Clear();
                _howLines.AddRange(ObservatoryText.HowItWorksLines(homePlanet));
                _howLines.Add(ObservatoryText.Legend);
                _howLines.AddRange(ObservatoryText.LegendLines());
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
            var previousSkin = GUI.skin;
            var previousMatrix = GUI.matrix;
            try
            {
                var s = Scale;
                if (_windowRect.x < 0f)
                {
                    // First open: centre of the screen (the clamp below handles screens smaller than the window).
                    _windowRect.x = Mathf.Max(0f, (Screen.width / s - WindowWidth) / 2f);
                    _windowRect.y = Mathf.Max(0f, (Screen.height / s - (_discoveryOff ? WindowHeight : ExpandedHeight)) / 2f);
                    _rectScale = s;
                }
                else if (!Mathf.Approximately(s, _rectScale))
                {
                    // GUI.matrix scales the position too: keep the top-left corner on the same screen point.
                    _windowRect.x *= _rectScale / s;
                    _windowRect.y *= _rectScale / s;
                    _rectScale = s;
                }
                // Fixed height, within the screen; set before clamping so a taller window moves up.
                var desired = _discoveryOff ? WindowHeight : ExpandedHeight;
                _windowRect.width = WindowWidth;
                _windowRect.height = Mathf.Min(desired, Screen.height / s - TopBar - BottomMargin);
                // Keep the window on screen (in scaled space: the screen is Screen.width / s wide), on whole pixels so
                // that the thin lines and the sky texture stay sharp.
                _windowRect.x = Snap(Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width / s - _windowRect.width)), s);
                _windowRect.y = Snap(Mathf.Clamp(_windowRect.y, TopBar,
                    Mathf.Max(TopBar, Screen.height / s - _windowRect.height)), s);

                EnsureStyles();
                GUI.skin = _skin.Skin;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
                _titleContent.text = ObservatoryText.WindowTitle; // cached by Loc: no allocation
                _windowRect = GUI.Window(WindowId, _windowRect, _drawWindow, _titleContent);
                if (_bringToFront)
                {
                    GUI.BringWindowToFront(WindowId);
                    _bringToFront = false;
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.OnGUI");
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
            }
        }

        private static float Snap(float value, float scale) => Mathf.Round(value * scale) / scale;

        private void EnsureStyles()
        {
            if (_skin != null) return;
            _skin = new ObservatorySkin(HighLogic.Skin);
            _drawWindow = DrawWindow;
            _smallStyle = null;
            _tabStale = true;
            var label = _skin.Skin.label;
            _textStyle = new GUIStyle(label) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _noteStyle = new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            _titleStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold };
            _nameStyle = new GUIStyle(_textStyle) { clipping = TextClipping.Clip };
            _infoStyle = new GUIStyle(_nameStyle) { fontSize = 12 };
            // The faint-companions note is a short row: no vertical padding to cut its letters.
            _infoStyle.padding = new RectOffset(_infoStyle.padding.left, _infoStyle.padding.right, 0, 0);
            _infoStyle.normal.textColor = ObservatorySkin.SecondaryText;
            _rightStyle = new GUIStyle(_infoStyle) { alignment = TextAnchor.MiddleRight };
            _warningStyle = Coloured(_textStyle, ObservatorySkin.Warning);
            _activityStyle = Coloured(_textStyle, ObservatorySkin.Activity);
            _secondaryStyle = Coloured(_textStyle, ObservatorySkin.SecondaryText);
            _secondaryNoteStyle = Coloured(_noteStyle, ObservatorySkin.SecondaryText);
            _italicStyle = new GUIStyle(_secondaryNoteStyle) { fontStyle = FontStyle.Italic };
            _headingStyle = new GUIStyle(_titleStyle) { fontSize = 16 };
            _sectionStyle = new GUIStyle(_titleStyle);
            _tabStyle = new GUIStyle(_secondaryStyle) { alignment = TextAnchor.MiddleLeft };
            _tabStyle.hover.textColor = ObservatorySkin.Text;
            _tabActiveStyle = new GUIStyle(_textStyle);
            for (var i = 0; i < _stateStyles.Length; i++)
            {
                _stateStyles[i] = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleRight };
                _stateStyles[i].normal.textColor = ObservatorySkin.StateColor((DiscoveryState)i);
            }
            ApplyFonts();
        }

        // Michroma for headings, Nunito for the small dim texts; the rest keeps the skin's Saira.
        private void ApplyFonts()
        {
            ObservatoryFonts.Use(_titleStyle, ObservatoryFonts.Bold);
            ObservatoryFonts.Use(_headingStyle, ObservatoryFonts.Title, 14);
            ObservatoryFonts.Use(_sectionStyle, ObservatoryFonts.Title, 13);
            foreach (var style in new[] { _infoStyle, _rightStyle, _secondaryStyle, _secondaryNoteStyle, _italicStyle })
                ObservatoryFonts.Use(style, ObservatoryFonts.Small);
            // The tabs are copies of a dim style but are not small print.
            ObservatoryFonts.Use(_tabStyle, ObservatoryFonts.Text);
        }

        private static GUIStyle Coloured(GUIStyle basis, Color color)
        {
            var style = new GUIStyle(basis);
            style.normal.textColor = color;
            return style;
        }

        /// <summary>A line across the window between two sections; returns where the next one starts.</summary>
        private float Divider(float y)
        {
            y += SectionGap;
            if (Event.current.type == EventType.Repaint)
                Fill(new Rect(1f, y, WindowWidth - 2f, 1f), _skin.Pixel, ObservatorySkin.Separator);
            return y + 1f + SectionGap;
        }

        /// <summary>One line of text.</summary>
        private void Line(Rect rect, string text, GUIStyle style)
        {
            DrawText(rect, text, style);
            Measure(rect, text, style);
        }

        /// <summary>A wrapped text; returns the height it takes.</summary>
        private float Wrapped(float x, float y, float width, string text, GUIStyle style)
        {
            var height = HeightFor(text, style, width);
            var rect = new Rect(x, y, width, height);
            GUI.Label(rect, text, style);
            Measure(rect, text, style);
            return height;
        }

        private float HeightFor(string text, GUIStyle style, float width)
        {
            _scratch.text = text;
            return style.CalcHeight(_scratch, width);
        }

        private float WidthFor(string text, GUIStyle style)
        {
            var pieces = Pieces(text);
            if (pieces != null) return WidthOf(pieces, style);
            _scratch.text = text;
            return style.CalcSize(_scratch).x;
        }

        /// <summary>
        /// Widths that hold text follow the text of the language: the fixed numbers are minimums, so a longer word widens
        /// its button or column instead of being cut. Measuring allocates nothing.
        /// </summary>
        private void FitWidths()
        {
            const float ButtonPadding = 20f;
            var button = _skin.Skin.button;
            _cancelWidth = Mathf.Max(CancelButtonWidth, WidthFor(ObservatoryText.Cancel, button) + ButtonPadding);
            _closeWidth = Mathf.Max(CloseButtonWidth, WidthFor(ObservatoryText.Close, button) + ButtonPadding);
            var widest = StateColumnWidth;
            for (var i = (int)DiscoveryState.Resolved; i <= (int)DiscoveryState.Characterized; i++)
                widest = Mathf.Max(widest, WidthFor(ObservatoryText.State((DiscoveryState)i), _stateStyles[i]) + 4f);
            _stateWidth = widest;
        }

        private void DrawWindow(int id)
        {
            // The confirmation dialog is drawn by another UI system: keep clicks on it from reaching this window.
            var wasEnabled = GUI.enabled;
            if (LevelUpgrade.Confirming) GUI.enabled = false;

            FitWidths();
            var close = new Rect((WindowWidth - _closeWidth) / 2f, _windowRect.height - ButtonHeight - SectionGap,
                _closeWidth, ButtonHeight);
            var bottom = close.y - 2f * SectionGap - 1f;
            if (Event.current.type == EventType.Repaint)
                Fill(new Rect(1f, TitleHeight, WindowWidth - 2f, 1f), _skin.Pixel, ObservatorySkin.Separator);
            var y = TitleHeight + SectionGap;
            if (_discoveryOff)
            {
                y += Wrapped(Padding, y, ContentWidth, ObservatoryText.DiscoveryOff, _noteStyle);
                y = Divider(y);
                DrawColumns(y, bottom - y);
            }
            else
            {
                y = DrawHeader(y + HeaderAir) + HeaderAir;
                y = DrawBand(y);
                y = DrawSummary(y);
                y = Divider(y);
                var tabs = 2f * SectionGap + 1f + ButtonHeight + Gap + LogMinHeight;
                var columns = Mathf.Clamp(bottom - y - tabs, ColumnsMinHeight, ColumnsMaxHeight);
                DrawColumns(y, columns);
                y = Divider(y + columns);
                DrawTabs(y, bottom);
            }

            Divider(bottom);
            if (GUI.Button(close, ObservatoryText.Close)) Close();
            DrawTooltip();
            GUI.enabled = wasEnabled;
            GUI.DragWindow();
        }

        private float DrawHeader(float y)
        {
            var right = Padding + ContentWidth;
            var textRight = right;
            if (_upgradeReason != null)
            {
                var style = _upgradeLabel != null ? _warningStyle : _secondaryStyle;
                var width = WidthFor(_upgradeReason, style);
                Line(new Rect(textRight - width, y, width, ButtonHeight), _upgradeReason, style);
                textRight -= width + Gap;
            }
            if (_upgradeLabel != null)
            {
                var width = WidthFor(_upgradeButton.text, _skin.Skin.button) + 12f;
                var button = new Rect(textRight - width, y, width, ButtonHeight);
                if (DrawButton(button, _upgradeButton, _upgradeReason == null ? _skin.Skin.button : _skin.Disabled) &&
                    _upgradeReason == null)
                {
                    LevelUpgrade.Request();
                    _nextPanel = 0f;
                }
            }
            if (_levelText != null)
            {
                var width = WidthFor(_levelText, _titleStyle);
                Line(new Rect(Padding, y, width, ButtonHeight), _levelText, _titleStyle);
                Line(new Rect(Padding + width + Gap, y, WidthFor(_statsText, _secondaryStyle), ButtonHeight), _statsText,
                    _secondaryStyle);
            }
            y += ButtonHeight + Gap;

            if (_activityText == null) return y;
            if (Event.current.type == EventType.Repaint)
                Fill(new Rect(Padding, y + 9f, 7f, 7f), _skin.Disc, ObservatorySkin.Activity);
            var titleWidth = WidthFor(_activityTitle, _activityStyle);
            var x = Padding + 13f;
            Line(new Rect(x, y, titleWidth, ButtonHeight), _activityTitle, _activityStyle);
            Line(new Rect(x + titleWidth + Gap, y, WidthFor(_activityRest, _secondaryStyle), ButtonHeight), _activityRest,
                _secondaryStyle);
            if (GUI.Button(new Rect(right - _cancelWidth, y, _cancelWidth, ButtonHeight), ObservatoryText.Cancel) &&
                ActivityController.Instance != null)
            {
                ActivityController.Instance.Cancel(_runningActivity);
                _nextPanel = 0f;
            }
            return y + ButtonHeight + Gap;
        }

        private void DrawColumns(float y, float height)
        {
            var catalog = new Rect(Padding - 6f, y, CatalogWidth, height);
            var divider = catalog.xMax + 8f;
            if (Event.current.type == EventType.Repaint)
            {
                // From the line above the columns to the line under them.
                Fill(new Rect(divider, y - SectionGap, 1f, height + 2f * SectionGap), _skin.Pixel,
                    ObservatorySkin.Separator);
            }
            DrawCatalog(catalog);
            var details = new Rect(divider + 12f, y, Padding + ContentWidth - divider - 12f, height);
            DrawDetails(details, _selected != null ? FindRow(_selected) : null);
        }

        private void DrawCatalog(Rect area)
        {
            _catalogRect = area;
            if (_rows.Count == 0)
            {
                Wrapped(area.x + 6f, area.y, area.width - 12f, ObservatoryText.NoBodiesKnown, _noteStyle);
                return;
            }

            var total = _rows.Count * RowHeight;
            var width = total > area.height ? area.width - ScrollbarSpace : area.width;
            _scroll = BeginVerticalScroll(area, _scroll, new Rect(0f, 0f, width, total));
            for (var i = 0; i < _rows.Count; i++) DrawRow(_rows[i], i * RowHeight, width);
            GUI.EndScrollView();
        }

        private void DrawRow(Row row, float y, float width)
        {
            var rect = new Rect(0f, y, width, RowHeight - 1f);
            var selected = row.BodyName == _selected;
            if (GUI.Button(rect, GUIContent.none, selected ? _skin.RowSelected : _skin.Row))
            {
                _selected = selected ? null : row.BodyName;
                _nextPanel = 0f;
            }

            var x = 8f + row.Depth * IndentPerDepth;
            if (Event.current.type == EventType.Repaint) DrawMarker(row, x + MarkerSize / 2f, rect.center.y);
            x += MarkerSize + 8f;
            var state = new Rect(width - _stateWidth - 8f, y, _stateWidth, rect.height);
            var name = new Rect(x, y, Mathf.Min(WidthFor(row.Label, _nameStyle), state.x - x), rect.height);
            Line(name, row.Label, _nameStyle);
            if (row.Info.Length > 0)
            {
                var room = state.x - name.xMax - 4f;
                var info = row.Info != row.InfoShort && WidthFor(row.Info, _infoStyle) > room ? row.InfoShort : row.Info;
                Line(new Rect(name.xMax + 4f, y, room, rect.height), info, _infoStyle);
            }
            Line(state, row.StateText, _stateStyles[(int)row.VisibleState]);
        }

        /// <summary>The body's mark, as on the sky band: hollow while only its orbit is known.</summary>
        private void DrawMarker(Row row, float x, float y)
        {
            if (row.Companions) Fill(Around(x, y, MarkerSize + 7f), _skin.Halo, row.Color);
            var hollow = row.VisibleState == DiscoveryState.Resolved && row.Role != BodyRole.Star;
            Fill(Around(x, y, MarkerSize), hollow ? _skin.Ring : _skin.Disc, row.Color);
        }

        private float ScrollbarSpace
        {
            get
            {
                var bar = _skin.Skin.verticalScrollbar;
                return bar.fixedWidth + bar.margin.left + bar.margin.right + 2f;
            }
        }

        private Vector2 BeginVerticalScroll(Rect area, Vector2 scroll, Rect content) =>
            GUI.BeginScrollView(area, scroll, content, false, false, GUIStyle.none, _skin.Skin.verticalScrollbar);

        /// <summary>A tab: its name, underlined when chosen.</summary>
        private bool Tab(ref float x, float y, string label, bool active)
        {
            var style = active ? _tabActiveStyle : _tabStyle;
            var rect = new Rect(x, y, WidthFor(label, style), ButtonHeight - 4f);
            x = rect.xMax + 2f * Gap;
            if (active && Event.current.type == EventType.Repaint)
                Fill(new Rect(rect.x, rect.yMax + 1f, rect.width, 2f), _skin.Pixel, ObservatorySkin.SelectedBorder);
            return GUI.Button(rect, label, style) && !active;
        }

        private void DrawTabs(float y, float bottom)
        {
            var x = Padding;
            if (Tab(ref x, y, ObservatoryText.ObservationLog, !_showHow)) ShowSections(true, false);
            if (Tab(ref x, y, ObservatoryText.HowItWorks, _showHow)) ShowSections(false, true);
            y += ButtonHeight + Gap;

            var area = new Rect(Padding, y, ContentWidth, Mathf.Max(0f, bottom - y));
            var lines = _showHow ? _howLines : _logLines;
            if (lines.Count == 0)
            {
                if (!_showHow) Wrapped(area.x, area.y, area.width, ObservatoryText.NoReports, _secondaryNoteStyle);
                return;
            }

            var width = area.width - ScrollbarSpace;
            if (_tabStale || _tabMeasuredHow != _showHow || _tabHeights.Count != lines.Count)
            {
                _tabStale = false;
                _tabMeasuredHow = _showHow;
                _tabHeights.Clear();
                _tabHeight = 0f;
                for (var i = 0; i < lines.Count; i++)
                {
                    var height = HeightFor(lines[i], _noteStyle, width - IndentOf(i));
                    _tabHeights.Add(height);
                    _tabHeight += SpaceBefore(i) + height + 2f;
                }
            }

            _logScroll = BeginVerticalScroll(area, _logScroll, new Rect(0f, 0f, width, _tabHeight));
            var top = 0f;
            for (var i = 0; i < lines.Count; i++)
            {
                top += SpaceBefore(i);
                var rect = new Rect(IndentOf(i), top, width - IndentOf(i), _tabHeights[i]);
                GUI.Label(rect, lines[i], _noteStyle);
                Measure(rect, lines[i], _noteStyle);
                top += _tabHeights[i] + 2f;
            }
            GUI.EndScrollView();
        }

        // A blank line before each log entry after the first (an entry starts with its unindented header).
        private float SpaceBefore(int line) => !_showHow && line > 0 && !_logIndented[line] ? LineHeight : 0f;

        private float IndentOf(int line) => !_showHow && _logIndented[line] ? IndentPerDepth : 0f;
    }
}
