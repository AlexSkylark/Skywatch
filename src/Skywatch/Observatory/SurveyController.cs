using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;
using Skywatch.Visibility;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// Runs Observatory activities (v0.1 slice 1: the survey of the surroundings). Added by SkywatchScenario.OnAwake in
    /// every scene, so Start() runs after OnLoad and a survey completes wherever the player is.
    ///
    /// Start: charges funds (Career) and creates a stock alarm that stops warp at the end. Completion: a cheap time
    /// comparison every frame; when due, every distance is taken at the activity's END time from orbits
    /// (CelestialBody.getTruePositionAtUT, one pass), Core decides, then the activity is removed and its results applied
    /// in the same step (exactly once). A failed evaluation is retried once in a later scene, then dropped.
    /// </summary>
    internal sealed class SurveyController : MonoBehaviour
    {
        public static SurveyController Instance { get; private set; }

        private readonly HashSet<long> _failedThisScene = new HashSet<long>();

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || scenario.Observatory == null) return;
            var activities = scenario.Observatory.Activities;
            if (activities.Count == 0) return;

            var now = Planetarium.GetUniversalTime();
            for (var i = 0; i < activities.Count; i++)
            {
                var activity = activities[i];
                if (!activity.IsDue(now) || _failedThisScene.Contains(activity.Number)) continue;
                Complete(scenario, activity);
                return; // at most one per frame
            }
        }

        // ---------------- Queries for the window ----------------

        /// <summary>The planet heading the surroundings the KSC observes; null if the system has none.</summary>
        public static string HomePlanet(SkywatchScenario scenario)
        {
            if (scenario == null || FlightGlobals.fetch == null) return null;
            var home = FlightGlobals.GetHomeBody();
            if (home == null) return null;
            var system = new HomeSystem(scenario.Hierarchy, SkywatchScenario.DescribeBodies());
            return system.PlanetOf(home.bodyName);
        }

        /// <summary>The home planet's orbit radius around its star; 0 if missing (surveys unavailable).</summary>
        public static double HomeOrbitRadius(SkywatchScenario scenario)
        {
            var planet = HomePlanet(scenario);
            if (planet == null) return 0;
            foreach (var d in SkywatchScenario.DescribeBodies())
            {
                if (d.Name == planet) return d.SemiMajorAxis > 0 && !double.IsInfinity(d.SemiMajorAxis) ? d.SemiMajorAxis : 0;
            }
            return 0;
        }

        public static double SurveyCost(SkywatchScenario scenario)
        {
            if (scenario == null || scenario.Mode != GameModeKind.Career) return 0;
            return SettingsLoader.Current.Level(scenario.Observatory.Level).SurveyCost;
        }

        public static double SurveyDurationSeconds(SkywatchScenario scenario)
        {
            var instrument = KscObservatory.Current().AsInstrument();
            return SettingsLoader.Current.SurveyBaseDays * KSPUtil.dateTimeFormatter.Day / instrument.Capability.Speed;
        }

        private static bool _loggedUnavailable;

        /// <summary>Why a survey cannot start now (one sentence), or null if it can.</summary>
        public static string WhyNotSurvey(SkywatchScenario scenario)
        {
            if (scenario == null) return ObservatoryText.NoGame;
            if (!DiscoveryDefaults.HidesBodies(scenario.Mode)) return ObservatoryText.DiscoveryOff;
            if (HomeOrbitRadius(scenario) <= 0)
            {
                if (!_loggedUnavailable)
                {
                    _loggedUnavailable = true;
                    Log.Warn("Observatory unavailable: the home planet has no orbit radius around a star.");
                }
                return ObservatoryText.Unavailable;
            }
            if (scenario.Observatory.ActivityOf(KscObservatory.Id) != null) return ObservatoryText.Busy;
            var cost = SurveyCost(scenario);
            if (cost > 0 && (Funding.Instance == null || Funding.Instance.Funds < cost)) return ObservatoryText.NotEnoughFunds;
            return null;
        }

        // ---------------- Actions ----------------

        public void StartSurvey()
        {
            var scenario = SkywatchScenario.Instance;
            try
            {
                if (WhyNotSurvey(scenario) != null) return;
                var cost = SurveyCost(scenario);
                var settings = SettingsLoader.Current;
                var now = Planetarium.GetUniversalTime();
                var activity = scenario.Observatory.Start(ActivityKinds.SurveySurroundings, HomePlanet(scenario),
                    new[] { KscObservatory.Current().AsInstrument() }, now, settings.SurveyBaseDays, KSPUtil.dateTimeFormatter.Day);
                if (activity == null) return;
                if (cost > 0) Funding.Instance.AddFunds(-cost, TransactionReasons.Progression);
                activity.AlarmId = CreateAlarm(activity);
                RefreshWindow();
                Log.Info($"Survey {activity.Number} started: surroundings of {activity.Region}, ends {KSPUtil.PrintDate(activity.EndUT, true)}" +
                         (cost > 0 ? $", {cost} funds." : "."));
            }
            catch (Exception e)
            {
                Log.Exception(e, "StartSurvey");
            }
        }

        public void Cancel(Activity activity)
        {
            var scenario = SkywatchScenario.Instance;
            if (scenario == null || activity == null) return;
            if (!scenario.Observatory.Remove(activity)) return;
            DeleteAlarm(activity);
            Log.Info($"Survey {activity.Number} cancelled.");
            ScreenMessages.PostScreenMessage(ReportText.CancelledMessage, 5f, ScreenMessageStyle.UPPER_CENTER);
            RefreshWindow();
        }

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
            var replaced = new List<Activity>();
            foreach (var a in scenario.Observatory.Activities)
            {
                var copy = new Activity(a.Number, a.Kind, a.Region, a.Instruments, now - (a.EndUT - a.StartUT), now, a.Seed)
                {
                    AlarmId = a.AlarmId,
                    FailedAttempts = a.FailedAttempts,
                };
                replaced.Add(copy);
            }
            scenario.Observatory.Activities.Clear();
            foreach (var a in replaced) scenario.Observatory.Activities.Add(a);
            _failedThisScene.Clear();
        }

        // ---------------- Completion ----------------

        private void Complete(SkywatchScenario scenario, Activity activity)
        {
            SurveyOutcome outcome;
            try
            {
                var targets = BuildTargets(scenario, activity.Region, activity.Instruments, activity.EndUT, out var regionBodies);
                outcome = SurveyRules.Evaluate(targets, new TargetSetRegion(activity.Region, regionBodies),
                    activity.Instruments, activity.Seed, SettingsLoader.Current);
            }
            catch (Exception e)
            {
                activity.FailedAttempts++;
                _failedThisScene.Add(activity.Number);
                Log.Exception(e, $"Survey {activity.Number} evaluation (attempt {activity.FailedAttempts})");
                if (activity.FailedAttempts >= 2 && scenario.Observatory.Remove(activity))
                {
                    DeleteAlarm(activity);
                    Log.Warn($"Survey {activity.Number} dropped after two failed evaluations; no results applied.");
                }
                return;
            }

            // Exactly once: remove first, then apply (nothing below can bring the activity back).
            if (!scenario.Observatory.Remove(activity)) return;
            DeleteAlarm(activity);

            var lines = new List<ReportLine>();
            double science = 0, reputation = 0;
            foreach (var confirmed in ParentFirst(scenario, outcome.Confirmed))
            {
                if (!scenario.Ledger.TryAdvance(confirmed.Id, DiscoveryState.Resolved)) continue;
                lines.Add(new ReportLine(confirmed.Id, scenario.Hierarchy.GetParent(confirmed.Id), confirmed.Magnitude));
                var paid = Pay(scenario, confirmed.Id);
                science += paid.Science;
                reputation += paid.Reputation;
                Log.Info($"Survey {activity.Number}: orbit determined for {confirmed.Id}.");
            }

            var result = lines.Count == 0 ? ReportOutcome.NothingNew
                : scenario.Observatory.AnyDiscovery ? ReportOutcome.Discovery : ReportOutcome.FirstDiscovery;
            var ids = new List<string>();
            foreach (var i in activity.Instruments) ids.Add(i.Id);
            var report = new SurveyReport(activity.EndUT, activity.Kind, activity.Region, ids, lines,
                outcome.MoreDetected, outcome.FaintSignals, outcome.Reach, result, science, reputation,
                activity.EndUT - activity.StartUT);
            scenario.Observatory.AddReport(report);
            Log.Info($"Survey {activity.Number} complete: {lines.Count} confirmed, {outcome.MoreDetected} more, faint={outcome.FaintSignals}.");
            Announce(report);
            RefreshWindow();
        }

        private static IEnumerable<ConfirmedTarget> ParentFirst(SkywatchScenario scenario, IList<ConfirmedTarget> confirmed)
        {
            var list = new List<ConfirmedTarget>(confirmed);
            list.Sort((a, b) => scenario.Hierarchy.GetAncestors(a.Id).Count.CompareTo(scenario.Hierarchy.GetAncestors(b.Id).Count));
            return list;
        }

        /// <summary>
        /// Survey targets of a region at time <paramref name="ut"/> (the activity's end, or now for the DevWindow odds).
        /// Reads data of hidden bodies only to hand it to Core.
        /// </summary>
        internal static IList<SurveyTarget> BuildTargets(SkywatchScenario scenario, string region,
            IList<SurveyInstrument> instruments, double ut, out IList<string> regionBodies)
        {
            scenario.EnsureAllBodiesKnown();
            var system = new HomeSystem(scenario.Hierarchy, SkywatchScenario.DescribeBodies());
            regionBodies = system.Surroundings(region);
            var snapshots = Snapshots(system, regionBodies, instruments, ut);
            var vessels = new HashSet<string>(VesselBodies.Current());
            var home = FlightGlobals.GetHomeBody();
            return BodyTargets.Build(scenario.Ledger, scenario.Hierarchy, system, regionBodies,
                home != null ? home.bodyName : null, vessels, snapshots, instruments,
                HomeOrbitRadius(scenario), SettingsLoader.Current);
        }

        /// <summary>Distances at time <paramref name="ut"/>, from orbits, all in one pass (one frame of reference).</summary>
        private static Dictionary<string, BodySnapshot> Snapshots(HomeSystem system, IList<string> regionBodies,
            IList<SurveyInstrument> instruments, double ut)
        {
            var bodies = new Dictionary<string, CelestialBody>(StringComparer.Ordinal);
            foreach (var b in FlightGlobals.Bodies)
            {
                if (b != null && !bodies.ContainsKey(b.bodyName)) bodies[b.bodyName] = b;
            }

            var positions = new Dictionary<string, Vector3d>(StringComparer.Ordinal);
            Vector3d PositionOf(string name)
            {
                if (!positions.TryGetValue(name, out var p))
                {
                    p = bodies[name].getTruePositionAtUT(ut);
                    positions[name] = p;
                }
                return p;
            }

            var observerOf = new Dictionary<string, string>(StringComparer.Ordinal);
            var home = FlightGlobals.GetHomeBody();
            foreach (var i in instruments)
                observerOf[i.Id] = i.Id == KscObservatory.Id && home != null ? home.bodyName : null;

            var result = new Dictionary<string, BodySnapshot>(StringComparer.Ordinal);
            foreach (var name in regionBodies)
            {
                if (!bodies.ContainsKey(name)) continue;
                var star = system.StarOf(name);
                if (star == null || !bodies.ContainsKey(star)) continue;
                var position = PositionOf(name);
                var distances = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var pair in observerOf)
                {
                    if (pair.Value == null || !bodies.ContainsKey(pair.Value)) continue;
                    distances[pair.Key] = (position - PositionOf(pair.Value)).magnitude;
                }
                result[name] = new BodySnapshot(name, (position - PositionOf(star)).magnitude, distances);
            }
            return result;
        }

        private static Reward Pay(SkywatchScenario scenario, string bodyName)
        {
            double? raw = null;
            foreach (var b in FlightGlobals.Bodies)
            {
                if (b != null && b.bodyName == bodyName && b.scienceValues != null) raw = b.scienceValues.InSpaceHighDataValue;
            }
            var career = HighLogic.CurrentGame != null && HighLogic.CurrentGame.Parameters != null
                ? HighLogic.CurrentGame.Parameters.Career : null;
            var reward = Rewards.ForStage(DiscoveryState.Resolved, raw, scenario.Mode,
                career != null ? career.ScienceGainMultiplier : 1, career != null ? career.RepGainMultiplier : 1,
                SettingsLoader.Current);

            double science = 0, reputation = 0;
            if (reward.Science > 0 && ResearchAndDevelopment.Instance != null)
            {
                ResearchAndDevelopment.Instance.AddScience((float)reward.Science, TransactionReasons.Progression);
                science = reward.Science;
            }
            if (reward.Reputation > 0 && Reputation.Instance != null)
                reputation = Reputation.Instance.AddReputation((float)reward.Reputation, TransactionReasons.Progression);
            return new Reward(science, Math.Round(reputation, 1));
        }

        private static void Announce(SurveyReport report)
        {
            try
            {
                var text = ReportText.Short(report);
                ScreenMessages.PostScreenMessage(text, 10f, ScreenMessageStyle.UPPER_CENTER);
                if (MessageSystem.Instance != null && HighLogic.LoadedScene != GameScenes.MAINMENU)
                {
                    MessageSystem.Instance.AddMessage(new MessageSystem.Message(ReportText.CompleteTitle,
                        text + " " + ReportText.FullReportHint,
                        MessageSystemButton.MessageButtonColor.BLUE, MessageSystemButton.ButtonIcons.MESSAGE));
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "Survey announcement");
            }
        }

        private static uint CreateAlarm(Activity activity)
        {
            try
            {
                if (AlarmClockScenario.Instance == null) return 0;
                var alarm = new AlarmTypeRaw
                {
                    title = "Skywatch: survey ends",
                    description = "Survey of the surroundings of " + ReportText.Name(activity.Region) + ".",
                    ut = activity.EndUT,
                    actions = new AlarmActions(AlarmActions.WarpEnum.KillWarp, AlarmActions.MessageEnum.No, false, true),
                };
                return AlarmClockScenario.AddAlarm(alarm) ? alarm.Id : 0;
            }
            catch (Exception e)
            {
                Log.Exception(e, "Survey alarm");
                return 0;
            }
        }

        private static void DeleteAlarm(Activity activity)
        {
            try
            {
                if (activity.AlarmId != 0 && AlarmClockScenario.Instance != null && AlarmClockScenario.AlarmExists(activity.AlarmId))
                    AlarmClockScenario.DeleteAlarm(activity.AlarmId);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Survey alarm removal");
            }
        }
    }
}
