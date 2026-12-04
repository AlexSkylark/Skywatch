using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Levels;
using UnityEngine;
using Skywatch.PerSave;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The Observatory window (docs/specs/v0.01-observatory-ui.md): header, sky band, catalog beside the selected body's details, and the
    /// log / how-it-works tabs, placed with explicit rectangles from texts built outside OnGUI. Added by SkywatchScenario.OnAwake.
    /// The toolbar keeps mod buttons across scenes, so the button is removed on Unreadifying and OnDestroy. The catalog is rebuilt on the
    /// frame after a state change, never inside OnGUI; an input lock holds while the mouse is over the window.
    /// </summary>
    internal sealed partial class ObservatoryWindow : MonoBehaviour
    {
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
        private ToolbarButton _toolbar;
        private bool _active;
        private bool _open;
        private bool _dirty = true;
        private readonly WindowInputLock _inputLock = new WindowInputLock();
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
        private readonly FundsText _funds = new FundsText();
        private string[] _tooltipPieces; // the tooltip's text split around the funds glyph, or null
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
#if DEBUG
        /// <summary>How many funds glyphs the window has drawn (for the automated tests).</summary>
        internal int IconsDrawn => _funds.IconsDrawn;
#endif

        internal string SelectedBody => _selected;

        internal ApplicationLauncherButton Button => _toolbar != null ? _toolbar.Button : null;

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
            _toolbar = new ToolbarButton(OnButtonOn, OnButtonOff);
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
                _inputLock.Release();
                _toolbar.Remove();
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
            if (wanted && _toolbar.Button == null)
            {
                if (_active) _toolbar.Add();
                if (_open) _toolbar.SetOn();
            }
            else if (!wanted && _toolbar.Button != null)
            {
                _toolbar.Remove();
            }
        }

        /// <summary>The building's click: same window as the button; an open window comes to the front.</summary>
        internal void Open()
        {
            if (!_active) return;
            if (!_open)
            {
                _toolbar.SetOn();
                OnButtonOn();
            }
            _bringToFront = true;
        }

        private void OnLauncherUnreadifying(GameScenes scene) => _toolbar.Remove();

        private void OnSceneLoadRequested(GameScenes scene)
        {
            _open = false;
            _inputLock.Release();
            LevelUpgrade.Abandon();
        }

        /// <summary>The language changed while the game runs: every text is built again at the next update.</summary>
        private void OnLanguageChanged()
        {
            _dirty = true;
            _band.MarkStale();
            _tabStale = true;
            _nextPanel = 0f;
        }

        private void OnButtonOn()
        {
            _open = true;
            _dirty = true;
            _band.MarkStale();
            _selectedSector = 0;
            if (_selected == null) SelectHomePlanet();
        }

        private void OnButtonOff()
        {
            _open = false;
            _inputLock.Release();
        }

        internal void Close()
        {
            _open = false;
            _inputLock.Release();
            _toolbar.SetOff();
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
            if (_open) _band.FollowTime();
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
                if (_open) _band.Refresh(scenario, sky, listed, now, _discoveryOff);
                else if (_band.Stale) _band.Clear(); // a closed window keeps nothing that may be out of date

                foreach (var entry in catalog)
                {
                    // Magnitude now, seen from the KSC: only for listed bodies (Core returned them), never for hidden ones.
                    var magnitudeText = ObservatoryText.MagnitudeShort(sky.Magnitude(entry.BodyName, now));

                    // Body data is read only for entries Core returned.
                    var display = DisplayName(bodies, entry.BodyName);
                    var parentDisplay = entry.ParentName != null ? DisplayName(bodies, entry.ParentName) : null;
                    var companions = !_discoveryOff && _band.Companions.Contains(entry.BodyName);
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
            _band.MarkStale();
            _details.ForgetApproaches();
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

            _inputLock.Follow(over);
        }
    }
}
