using System;
using System.Collections;
using System.Collections.Generic;
using KSP.UI.TooltipTypes;
using Skywatch.Core.Levels;
using Skywatch.Config;
using UnityEngine;
using Skywatch.PerSave;

namespace Skywatch.Building
{
    /// <summary>
    /// Puts the Observatory at the KSC, in the Space Center and in Flight: anchored to the game's own KSC object, on
    /// the ground, with the model of the current level. Clickable in the Space Center only. Any failure leaves the
    /// game as without the building, and the toolbar button takes its place.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.FlightAndKSC, false)]
    internal sealed class BuildingController : MonoBehaviour
    {
        private const string RootName = "SkywatchObservatory";
        private const int SettleFrames = 5;
        private const int TimeoutFrames = 600;

        public static BuildingController Instance { get; private set; }

#if DEBUG
        /// <summary>DevWindow: the next Space Center scene behaves as if the building could not be created.</summary>
        internal static bool FailNextSpaceCenter;
#endif

        private GameObject _root;
        private GameObject _model;
        private GameObject _ground;

        /// <summary>What wears the KSC's grass: the model's lawn and the bank around it.</summary>
        private readonly List<MeshRenderer> _grass = new List<MeshRenderer>();

        private const float GrassInterval = 1f;
        private float _nextGrass;
        private ObservatoryBuilding _building;
        private bool _spaceCenter;
        private bool _subscribed;
        /// <summary>
        /// The building's spot, in metres along the ground from the KSC on its own axes, and its turn in degrees around the
        /// vertical. Fixed: the model is drawn for this spot, its long side against the Tracking Station's west side and
        /// their north corners together, the tip on the road to the north.
        /// </summary>
        private const double OffsetX = -220.5, OffsetY = -292, Rotation = 0;

        /// <summary>Metres from the terrain's highest point under the plate to its base: level with the Tracking Station's asphalt.</summary>
        private const double PlateRise = 2.0;

        // The spot in use: the constants above, moved only by the DevWindow placement tool in Debug.
        private double _offsetX;
        private double _offsetY;
        private double _rotation;

        /// <summary>The level whose model is shown; 0 while there is none.</summary>
        public int ModelLevel { get; private set; }

        public string ModelSource { get; private set; }

        public GameObject Root => _root;

        public GameObject Model => _model;

        public ObservatoryBuilding Building => _building;

        private void Awake()
        {
            if (Bootstrap.Disabled)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _spaceCenter = HighLogic.LoadedScene == GameScenes.SPACECENTER;
            GameEvents.onGameSceneLoadRequested.Add(OnSceneLoadRequested);
            _subscribed = true;
        }

        private IEnumerator Start()
        {
            // Wait for the loaded game and the KSC.
            var frames = 0;
            while (!GameReady())
            {
                if (++frames > TimeoutFrames)
                {
                    Fail("the game or the KSC did not become ready");
                    yield break;
                }
                yield return null;
            }
            // Stock facilities replace their models during the first frames.
            for (var i = 0; i < SettleFrames; i++) yield return null;

            if (!Create()) yield break;

            if (!_spaceCenter)
            {
                Log.Info($"Observatory building: placed at level {ModelLevel} ({ModelSource})");
                yield break;
            }

            frames = 0;
            while (_building != null && !_building.Ready)
            {
                if (++frames > TimeoutFrames) break;
                yield return null;
            }
            if (_building == null || !_building.Ready) Fail("the game did not set the building up");
        }

        private static bool GameReady() =>
            SkywatchScenario.Instance != null && SkywatchScenario.Instance.LedgerReady &&
            PSystemSetup.Instance != null && PSystemSetup.Instance.SCTransform != null &&
            FlightGlobals.fetch != null && FlightGlobals.GetHomeBody() != null;

        private bool Create()
        {
            try
            {
#if DEBUG
                if (_spaceCenter && FailNextSpaceCenter)
                {
                    FailNextSpaceCenter = false;
                    Fail("failure forced for testing");
                    return false;
                }
#endif
                _offsetX = OffsetX;
                _offsetY = OffsetY;
                _rotation = Rotation;

                _root = new GameObject(RootName);
                _root.transform.SetParent(PSystemSetup.Instance.SCTransform, false);
                if (!ShowLevel(CurrentLevel())) throw new InvalidOperationException("no model could be built");
                _ground = ObservatoryGround.Create(PSystemSetup.Instance.SCTransform);
                Position();
                CollectGrass();

                if (_spaceCenter) AddClickHandler();
                return true;
            }
            catch (Exception e)
            {
                Log.Exception(e, "BuildingController.Create");
                Fail(e.Message);
                return false;
            }
        }

        private void AddClickHandler()
        {
            Tooltip_TitleAndText tooltip = null;
            foreach (var other in FindObjectsOfType<SpaceCenterBuilding>())
            {
                if (other.tooltipPrefab == null) continue;
                tooltip = other.tooltipPrefab;
                break;
            }

            FacilityEntry.Add(_root.transform);
            // Inactive until prepared, so nothing runs with fields missing.
            var holder = new GameObject("SkywatchObservatoryBuilding");
            holder.SetActive(false);
            _building = holder.AddComponent<ObservatoryBuilding>();
            _building.Prepare(tooltip);
            _building.SetUp = OnBuildingSetUp;
            holder.SetActive(true);
            BuildingPickerEntry.Add();
        }

        private void OnBuildingSetUp()
        {
            FacilityEntry.Remove();
            BuildingStatus.Availability = BuildingAvailability.Available;
            Log.Info($"Observatory building: placed at level {ModelLevel} ({ModelSource})");
        }

        private void Fail(string reason)
        {
            if (_spaceCenter) BuildingStatus.Availability = BuildingAvailability.Unavailable;
            Log.Warn($"Observatory building: not available: {reason}" +
                     (_spaceCenter ? ", using the toolbar button" : ""));
            Remove();
        }

        private static int CurrentLevel()
        {
            var scenario = SkywatchScenario.Instance;
            return LevelPurchase.DisplayLevel(scenario.Mode, scenario.Observatory.Level, SettingsLoader.Current,
                OptionsReader.Current());
        }

        /// <summary>On the ground, offset from the KSC along its own axes.</summary>
        private void Position()
        {
            var ksc = PSystemSetup.Instance.SCTransform;
            var body = FlightGlobals.GetHomeBody();
            Axes(ksc, body, out var up, out var east, out var north);

            var spot = ksc.position + east * (float)_offsetX + north * (float)_offsetY;
            var latitude = body.GetLatitude(spot);
            var longitude = body.GetLongitude(spot);
            var altitude = body.TerrainAltitude(latitude, longitude, true);
            // The model's plate is flat: measure from the highest point under it, so no part sinks into the terrain.
            var turn = Quaternion.AngleAxis((float)_rotation, up);
            var side = turn * east;
            var ahead = turn * north;
            for (var i = -4; i <= 4; i++)
            for (var j = -6; j <= 6; j++)
            {
                var point = spot + side * (ObservatoryModels.HalfWidth * i / 4f) + ahead * (ObservatoryModels.HalfLength * j / 6f);
                altitude = Math.Max(altitude, body.TerrainAltitude(body.GetLatitude(point), body.GetLongitude(point), true));
            }
            altitude += PlateRise;
            _root.transform.position = body.GetWorldSurfacePosition(latitude, longitude, altitude);
            up = ((Vector3)(body.GetWorldSurfacePosition(latitude, longitude, altitude + 100) -
                            body.GetWorldSurfacePosition(latitude, longitude, altitude))).normalized;
            var forward = Vector3.ProjectOnPlane(north, up).normalized;
            _root.transform.rotation = Quaternion.AngleAxis((float)_rotation, up) * Quaternion.LookRotation(forward, up);
            if (_ground != null) _ground.transform.SetPositionAndRotation(_root.transform.position, _root.transform.rotation);
        }

        /// <summary>The KSC's ground axes: X and Y of the offsets.</summary>
        private static void Axes(Transform ksc, CelestialBody body, out Vector3 up, out Vector3 x, out Vector3 y)
        {
            up = (ksc.position - body.transform.position).normalized;
            // Whichever of the object's own axes lies flattest on the ground.
            var reference = Mathf.Abs(Vector3.Dot(ksc.forward, up)) < 0.9f ? ksc.forward : ksc.right;
            y = Vector3.ProjectOnPlane(reference, up).normalized;
            x = Vector3.Cross(up, y);
        }

        /// <summary>Replaces the model; false if none could be built.</summary>
        private bool ShowLevel(int level)
        {
            if (_building != null && _building.Ready) _building.HighLightBuilding(false);
            if (_model != null)
            {
                _model.transform.SetParent(null);
                _model.SetActive(false);
                Destroy(_model);
            }
            _model = ObservatoryModels.Create(level, _root.transform, out var source);
            ModelSource = source;
            ModelLevel = _model != null ? level : 0;
            if (_model == null) return false;
            CollectGrass();
            if (_building != null && _building.Ready)
            {
                _building.SetupRenderers();
                _building.SetupColliders();
            }
            return true;
        }

        private void CollectGrass()
        {
            _grass.Clear();
            ObservatoryModels.CollectLawn(_model, _grass);
            if (_ground != null) _grass.Add(_ground.GetComponent<MeshRenderer>());
            ObservatoryGrass.Apply(_grass);
        }

        /// <summary>Keeps to the KSC's grass if a mod (or an upgrade next door) puts another material on it.</summary>
        private void RefreshGrass()
        {
            if (Time.unscaledTime < _nextGrass || !_root.activeInHierarchy) return;
            _nextGrass = Time.unscaledTime + GrassInterval;
            ObservatoryGrass.Apply(_grass);
        }

        private void Update()
        {
            if (_root == null || ModelLevel == 0) return;
            RefreshGrass();
            if (SkywatchScenario.Instance == null || SkywatchScenario.Instance.Observatory == null) return;
            var level = CurrentLevel();
            if (level == ModelLevel) return;
            try
            {
                if (ShowLevel(level))
                    Log.Info($"Observatory building: now at level {level} ({ModelSource})");
                else
                    Fail("no model could be built");
            }
            catch (Exception e)
            {
                Log.Exception(e, "BuildingController.Update");
                Fail(e.Message);
            }
        }

        private void OnSceneLoadRequested(GameScenes scene)
        {
            Remove();
            BuildingStatus.Availability = BuildingAvailability.Pending;
        }

        /// <summary>The KSC outlives scenes, so what hangs from it must be taken away.</summary>
        private void Remove()
        {
            FacilityEntry.Remove();
            if (_building != null) Destroy(_building.gameObject);
            if (_root != null) Destroy(_root);
            _grass.Clear();
            ObservatoryGround.Destroy(_ground);
            _ground = null;
            _building = null;
            _root = null;
            _model = null;
            ModelLevel = 0;
        }

        private void OnDestroy()
        {
            if (_subscribed) GameEvents.onGameSceneLoadRequested.Remove(OnSceneLoadRequested);
            if (Instance != this) return;
            Remove();
            Instance = null;
        }

#if DEBUG
        /// <summary>DevWindow placement tool: moves and turns the building without saving anything.</summary>
        internal void Nudge(double x, double y, double degrees)
        {
            if (_root == null) return;
            _offsetX += x;
            _offsetY += y;
            _rotation = (_rotation + degrees) % 360;
            Position();
            LogPlacement();
        }

        /// <summary>The values of the constants for the current spot, and what is around it.</summary>
        internal void LogPlacement()
        {
            if (_root == null)
            {
                Log.Warn("[DEV] No Observatory building here.");
                return;
            }
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            Log.Info(string.Format(invariant, "[DEV] OffsetX = {0:0.#}, OffsetY = {1:0.#}, Rotation = {2:0.#}",
                _offsetX, _offsetY, _rotation));
            var ksc = PSystemSetup.Instance.SCTransform;
            Axes(ksc, FlightGlobals.GetHomeBody(), out var up, out var x, out var y);
            foreach (var other in FindObjectsOfType<SpaceCenterBuilding>())
            {
                if (other == _building) continue;
                var facility = PSystemSetup.Instance.GetSpaceCenterFacility(other.facilityName);
                if (facility == null || facility.facilityTransform == null) continue;
                var delta = facility.facilityTransform.position - ksc.position;
                Log.Info(string.Format(invariant, "[DEV] {0}: X {1:0}  Y {2:0}", other.facilityName,
                    Vector3.Dot(delta, x), Vector3.Dot(delta, y)));
            }
            var origin = _root.transform.position + up * 200f;
            var height = float.NaN;
            foreach (var hit in Physics.RaycastAll(origin, -up, 400f, 1 << 15))
            {
                if (hit.collider.transform.IsChildOf(_root.transform)) continue;
                var above = Vector3.Dot(hit.point - _root.transform.position, up);
                if (float.IsNaN(height) || above > height) height = above;
            }
            Log.Info(string.Format(invariant, "[DEV] Highest scenery under the spot: {0:0.00} m above the base.", height));
        }
#endif
    }
}
