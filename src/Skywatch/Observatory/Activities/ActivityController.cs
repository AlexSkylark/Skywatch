using System;
using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using UnityEngine;
using Skywatch.PerSave;
using Skywatch.Config;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;
using Skywatch.Observatory.Window;

namespace Skywatch.Observatory.Activities
{
    /// <summary>
    /// Runs Observatory activities: surveys of the surroundings and of sky sectors, observations and studies. Added by
    /// SkywatchScenario.OnAwake in every scene, so Start() runs after OnLoad and an activity completes wherever the
    /// player is.
    ///
    /// Start: charges funds (Career) and creates a stock alarm that stops warp at the end. Completion: a cheap time
    /// comparison every frame; when due, Core decides, then the activity is removed and its results applied in the same
    /// step (exactly once). A survey takes every distance at its END time from orbits
    /// (CelestialBody.getTruePositionAtUT, one pass). A failed evaluation is retried once in a later scene, then
    /// dropped. An observation or study whose target leaves its source stage by other means is stopped at once.
    /// </summary>
    internal sealed partial class ActivityController : MonoBehaviour
    {
        public static ActivityController Instance { get; private set; }

        private static readonly HashSet<string> LoggedPeriodFallback = new HashSet<string>(StringComparer.Ordinal);
        private static bool _loggedUnavailable;

        private readonly HashSet<long> _failedThisScene = new HashSet<long>();
        private DiscoveryLedger _ledger;

        /// <summary>Profiles of this scene (biome sampling is cached here).</summary>
        public BodyProfiles Profiles { get; } = new BodyProfiles();

        private void Awake() => Instance = this;

        private void Start()
        {
            try
            {
                var scenario = SkywatchScenario.Instance;
                if (scenario == null) return;
                _ledger = scenario.Ledger;
                _ledger.StateChanged += OnStateChanged;
                // The vessel rule runs while loading, before the activities are read.
                StopMovedTargets(scenario);
                CampaignSubjects.RestoreTitles();
                SettleCancelled(scenario);
                CampaignSubjects.RefreshCaps(SettingsLoader.Current, OptionsReader.Current());
            }
            catch (Exception e)
            {
                Log.Exception(e, "ActivityController.Start");
            }
        }

        /// <summary>
        /// Activities the save's options cancelled while loading: their alarms are removed and what they cost is given
        /// back. Done here because the funds and the alarm clock exist only after the scenarios have loaded.
        /// </summary>
        private static void SettleCancelled(SkywatchScenario scenario)
        {
            var cancelled = scenario.CancelledByOptions;
            if (cancelled == null || cancelled.Count == 0) return;
            scenario.CancelledByOptions = null;
            foreach (var entry in cancelled)
            {
                DeleteAlarm(entry.Activity);
                if (entry.Refund > 0 && Funding.Instance != null)
                    Funding.Instance.AddFunds(entry.Refund, TransactionReasons.Progression);
                Log.Debug($"{Label(entry.Activity)} {entry.Activity.Number} cancelled by the save's options, " +
                          $"{entry.Refund} funds refunded.");
            }
        }

        private void OnDestroy()
        {
            if (_ledger != null) _ledger.StateChanged -= OnStateChanged;
            if (Instance == this) Instance = null;
        }

        private void OnStateChanged(string bodyName, DiscoveryState oldState, DiscoveryState newState)
        {
            try
            {
                var scenario = SkywatchScenario.Instance;
                if (scenario != null) StopMovedTargets(scenario);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ActivityController.OnStateChanged");
            }
        }

        private void Update()
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || scenario.Observatory == null) return;
            ScienceAwards.ReleaseHeld(scenario);
            var activities = scenario.Observatory.Activities;
            if (activities.Count == 0) return;

            var now = Planetarium.GetUniversalTime();
            for (var i = 0; i < activities.Count; i++)
            {
                var activity = activities[i];
                if (!activity.IsDue(now) || _failedThisScene.Contains(activity.Number)) continue;
                if (ActivityKinds.TryGetAction(activity.Kind, out var action)) CompleteOnBody(scenario, activity, action);
                else CompleteSurvey(scenario, activity);
                return; // at most one per frame
            }
        }


        /// <summary>The planet heading the surroundings the KSC observes; null if the system has none.</summary>
        public static string HomePlanet(SkywatchScenario scenario)
        {
            if (scenario == null || FlightGlobals.fetch == null) return null;
            var home = FlightGlobals.GetHomeBody();
            if (home == null) return null;
            var system = new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen);
            return system.PlanetOf(home.bodyName);
        }

        /// <summary>The home planet's orbit radius around its star; 0 if missing (surveys unavailable).</summary>
        public static double HomeOrbitRadius(SkywatchScenario scenario)
        {
            if (scenario == null || FlightGlobals.fetch == null) return 0;
            return new Sky(scenario).HomeOrbitRadius;
        }

        public static double SurveyCost(SkywatchScenario scenario)
        {
            if (scenario == null) return 0;
            return SurveyStartRules.Cost(scenario.Mode, scenario.Observatory.Level, SettingsLoader.Current,
                OptionsReader.FundsPenalty(), OptionsReader.Current());
        }

        public static double SurveyDurationSeconds(SkywatchScenario scenario)
        {
            return SurveyStartRules.DurationSeconds(new[] { KscObservatory.Current().AsInstrument() },
                SettingsLoader.Current.SurveyBaseDays, KSPUtil.dateTimeFormatter.Day);
        }

        private static void WarnUnavailable()
        {
            if (_loggedUnavailable) return;
            _loggedUnavailable = true;
            Log.Warn("Observatory unavailable: the home planet has no orbit radius around a star.");
        }

        /// <summary>Why a survey of the surroundings cannot start now (one sentence), or null if it can.</summary>
        public static string WhyNotSurvey(SkywatchScenario scenario) => WhyNot(scenario, false);

        /// <summary>Why a survey of any sector cannot start now (one sentence), or null if it can.</summary>
        public static string WhyNotSector(SkywatchScenario scenario) => WhyNot(scenario, true);

        private static string WhyNot(SkywatchScenario scenario, bool sector)
        {
            if (scenario == null) return ObservatoryText.NoGame;
            var block = SurveyStartRules.Check(new SurveyRequest
            {
                Mode = scenario.Mode,
                Options = OptionsReader.Current(),
                ObservatoryAvailable = HomeOrbitRadius(scenario) > 0,
                IsSector = sector,
                HasSectors = KscObservatory.Current().Capability.Supports(ObservationTypes.SectorSurvey),
                Busy = scenario.Observatory.ActivityOf(KscObservatory.Id) != null,
                Cost = SurveyCost(scenario),
                Funds = Funding.Instance != null ? Funding.Instance.Funds : 0,
            });
            switch (block)
            {
                case SurveyBlock.DiscoveryOff: return ObservatoryText.DiscoveryOff;
                case SurveyBlock.Unavailable:
                    WarnUnavailable();
                    return ObservatoryText.Unavailable;
                case SurveyBlock.NoSectors:
                    var level = SurveyStartRules.FirstSectorLevel(SettingsLoader.Current);
                    return level > 0 ? ObservatoryText.SectorsOpenAt(level) : ObservatoryText.Unavailable;
                case SurveyBlock.Busy: return ObservatoryText.Busy;
                case SurveyBlock.NotEnoughFunds: return ObservatoryText.NotEnoughFunds;
                default: return null;
            }
        }

        /// <summary>Whether an observation or study of a known body can start now.</summary>
        public static ActionCheck Check(SkywatchScenario scenario, Sky sky, string bodyName, BodyAction action)
        {
            var parent = sky.ParentOf(bodyName);
            var request = new ActionRequest
            {
                Action = action,
                BodyName = bodyName,
                Mode = scenario.Mode,
                Options = OptionsReader.Current(),
                FundsPenalty = OptionsReader.FundsPenalty(),
                ObservatoryAvailable = sky.HomeOrbitRadius > 0,
                IsHomeWorld = sky.Home != null && sky.Home.bodyName == bodyName,
                IsStar = sky.IsStar(bodyName),
                ParentIsStar = parent != null && sky.IsStar(parent),
                Busy = scenario.Observatory.ActivityOf(KscObservatory.Id) != null ||
                       scenario.Observatory.ActivityTargeting(bodyName) != null,
                Magnitude = sky.Magnitude(bodyName, Planetarium.GetUniversalTime()),
                Reach = KscObservatory.Current().Capability.Reach,
                Funds = Funding.Instance != null ? Funding.Instance.Funds : 0,
            };
            var check = ActivityRules.Check(scenario.Ledger, scenario.Hierarchy, request, SettingsLoader.Current);
            if (check.Block == ActionBlock.Unavailable) WarnUnavailable();
            return check;
        }

        public static double Cost(SkywatchScenario scenario, BodyAction action) =>
            ActivityRules.Cost(action, scenario.Mode, SettingsLoader.Current, OptionsReader.FundsPenalty(),
                OptionsReader.Current());

        /// <summary>How long the action would take, started now with this margin.</summary>
        public static double DurationSeconds(Sky sky, string bodyName, BodyAction action, double? margin)
        {
            var speed = KscObservatory.Current().Capability.Speed;
            var settings = SettingsLoader.Current;
            double days;
            if (action == BodyAction.Observe)
            {
                days = ActivityRules.ObserveDays(margin, speed, settings);
            }
            else
            {
                days = ActivityRules.StudyDays(Sky.Period(sky.Body(bodyName)), Sky.Period(sky.HomePlanet), margin, speed,
                    settings, out var fallback);
                if (fallback && LoggedPeriodFallback.Add(bodyName))
                    Log.Warn($"{bodyName} has no usable orbital period; its study counts it as one home year.");
            }
            return days * KSPUtil.dateTimeFormatter.Day;
        }


        /// <summary>Starts a survey of the home surroundings; does nothing if the rules do not allow it.</summary>
        public void StartSurvey()
        {
            var scenario = SkywatchScenario.Instance;
            try
            {
                if (WhyNotSurvey(scenario) != null) return;
                var planet = HomePlanet(scenario);
                StartSurvey(scenario, ActivityKinds.SurveySurroundings, planet, "surroundings of " + planet);
            }
            catch (Exception e)
            {
                Log.Exception(e, "StartSurvey");
            }
        }

        /// <summary>Starts a survey of one sky sector (1 to 8); does nothing if the rules do not allow it.</summary>
        public void StartSectorSurvey(int sector)
        {
            var scenario = SkywatchScenario.Instance;
            try
            {
                if (!SectorGrid.IsValid(sector) || WhyNotSector(scenario) != null) return;
                StartSurvey(scenario, ActivityKinds.SurveySector, SectorKeys.Region(sector), "sector " + sector);
            }
            catch (Exception e)
            {
                Log.Exception(e, "StartSectorSurvey");
            }
        }

        private static void StartSurvey(SkywatchScenario scenario, string kind, string region, string what)
        {
            var cost = SurveyCost(scenario);
            var activity = scenario.Observatory.Start(kind, region, new[] { KscObservatory.Current().AsInstrument() },
                Planetarium.GetUniversalTime(), SettingsLoader.Current.SurveyBaseDays, KSPUtil.dateTimeFormatter.Day);
            if (activity == null) return;
            Charge(cost);
            activity.Cost = cost;
            activity.AlarmId = CreateAlarm(activity);
            RefreshWindow();
            Log.Info($"Survey {activity.Number} started: {what}, ends {KSPUtil.PrintDate(activity.EndUT, true)}" +
                     (cost > 0 ? $", {cost} funds." : "."));
        }

        /// <summary>Starts an observation or study of a body; does nothing if the rules do not allow it.</summary>
        public void StartOnBody(string bodyName, BodyAction action)
        {
            var scenario = SkywatchScenario.Instance;
            try
            {
                if (scenario == null) return;
                var sky = new Sky(scenario);
                var check = Check(scenario, sky, bodyName, action);
                if (!check.Allowed) return;

                var cost = Cost(scenario, action);
                var now = Planetarium.GetUniversalTime();
                var activity = scenario.Observatory.StartOnBody(ActivityRules.Kind(action), bodyName,
                    new[] { KscObservatory.Current().AsInstrument() }, now,
                    DurationSeconds(sky, bodyName, action, check.Margin), sky.Magnitude(bodyName, now), check.Margin);
                if (activity == null) return;
                Charge(cost);
                activity.Cost = cost;
                activity.AlarmId = CreateAlarm(activity);
                RefreshWindow();
                Log.Info($"{Label(activity)} {activity.Number} started: {bodyName}, ends {KSPUtil.PrintDate(activity.EndUT, true)}" +
                         (cost > 0 ? $", {cost} funds." : "."));
            }
            catch (Exception e)
            {
                Log.Exception(e, "Start " + action);
            }
        }

        public void Cancel(Activity activity)
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || activity == null) return;
            if (!scenario.Observatory.Remove(activity)) return;
            DeleteAlarm(activity);
            Log.Info($"{Label(activity)} {activity.Number} cancelled.");
            ScreenMessages.PostScreenMessage(ReportText.CancelledMessage(activity.Kind), 5f, ScreenMessageStyle.UPPER_CENTER);
            RefreshWindow();
        }

        private static void Charge(double cost)
        {
            if (cost > 0) Funding.Instance.AddFunds(-cost, TransactionReasons.Progression);
        }

        private static string Label(Activity activity) =>
            activity.Kind == ActivityKinds.Observe ? "Observe" : activity.Kind == ActivityKinds.Study ? "Study" : "Survey";

        private static void RefreshWindow()
        {
            if (ObservatoryWindow.Instance != null) ObservatoryWindow.Instance.MarkDirty();
        }

        /// <summary>DevWindow: moves every activity so it ends now, keeping its duration (it completes on the next frame).</summary>
        internal void FinishNow()
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null) return;
            var now = Planetarium.GetUniversalTime();
            var activities = scenario.Observatory.Activities;
            for (var i = 0; i < activities.Count; i++)
                activities[i] = activities[i].WithTimes(now - (activities[i].EndUT - activities[i].StartUT), now);
            _failedThisScene.Clear();
        }
    }
}
