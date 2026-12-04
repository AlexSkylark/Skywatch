using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using Skywatch.Core.Observation;
using Skywatch.Core.Options;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using Skywatch.Visibility;
using UnityEngine;
using Skywatch.PerSave;

namespace Skywatch.Observatory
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
    internal sealed class ActivityController : MonoBehaviour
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

        // ---------------- Queries for the window ----------------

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
            var instrument = KscObservatory.Current().AsInstrument();
            return SettingsLoader.Current.SurveyBaseDays * KSPUtil.dateTimeFormatter.Day / instrument.Capability.Speed;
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

        // ---------------- Actions ----------------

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

        // ---------------- Stop ----------------

        private void StopMovedTargets(SkywatchScenario scenario)
        {
            if (scenario.Observatory == null) return;
            List<Activity> moved = null;
            foreach (var activity in scenario.Observatory.Activities)
            {
                if (!ActivityRules.IsStopped(activity, scenario.Ledger)) continue;
                if (moved == null) moved = new List<Activity>();
                moved.Add(activity);
            }
            if (moved == null) return;
            foreach (var activity in moved) Stop(scenario, activity);
        }

        private static void Stop(SkywatchScenario scenario, Activity activity)
        {
            if (!scenario.Observatory.Remove(activity)) return;
            DeleteAlarm(activity);
            var report = ActivityReport.Stopped(activity, Planetarium.GetUniversalTime());
            scenario.Observatory.AddReport(report);
            Log.Info($"{Label(activity)} {activity.Number} stopped: {activity.TargetBody} was charted by other means.");
            Announce(report);
            RefreshWindow();
        }

        // ---------------- Completion ----------------

        private void CompleteOnBody(SkywatchScenario scenario, Activity activity, BodyAction action)
        {
            if (ActivityRules.IsStopped(activity, scenario.Ledger))
            {
                Stop(scenario, activity);
                return;
            }

            Sky sky;
            BodyProfile profile = null;
            string parent;
            try
            {
                sky = new Sky(scenario);
                parent = sky.ParentOf(activity.TargetBody);
                if (action == BodyAction.Observe) profile = Profiles.Get(sky, activity.TargetBody);
            }
            catch (Exception e)
            {
                Failed(scenario, activity, e);
                return;
            }

            // Exactly once: remove first, then apply (nothing below can bring the activity back).
            if (!scenario.Observatory.Remove(activity)) return;
            DeleteAlarm(activity);
            var stage = ActivityRules.TargetStage(action);
            scenario.Ledger.TryAdvance(activity.TargetBody, stage);

            var companions = CompanionSign.NotRecorded;
            if (action == BodyAction.Observe)
            {
                try
                {
                    // Seen at the end of the observation, with the reach it started with.
                    companions = FaintCompanions.Evaluate(activity.TargetBody, SkyCompanions.Request(sky, scenario,
                        activity.EndUT, InstrumentGroup.BestReach(activity.Instruments)));
                }
                catch (Exception e)
                {
                    Log.Exception(e, $"{Label(activity)} {activity.Number} companions");
                }
            }

            double science = 0;
            try
            {
                science = PayScience(scenario, sky.Body(activity.TargetBody), stage);
            }
            catch (Exception e)
            {
                Log.Exception(e, $"{Label(activity)} {activity.Number} rewards");
            }

            var report = ActivityReport.ForBody(activity, sky.IsStar(activity.TargetBody), parent,
                parent != null && sky.IsStar(parent), science, profile,
                ContractFilterRule.ShowsStudyLine(scenario.Mode, OptionsReader.Current()), companions);
            scenario.Observatory.AddReport(report);
            Log.Info($"{Label(activity)} {activity.Number} complete: {activity.TargetBody} is {stage}, {science} science.");
            Announce(report);
            RefreshWindow();
        }

        private void Failed(SkywatchScenario scenario, Activity activity, Exception e)
        {
            activity.FailedAttempts++;
            _failedThisScene.Add(activity.Number);
            Log.Exception(e, $"{Label(activity)} {activity.Number} evaluation (attempt {activity.FailedAttempts})");
            if (activity.FailedAttempts >= 2 && scenario.Observatory.Remove(activity))
            {
                DeleteAlarm(activity);
                Log.Warn($"{Label(activity)} {activity.Number} dropped after two failed evaluations; no results applied.");
            }
        }

        private void CompleteSurvey(SkywatchScenario scenario, Activity activity)
        {
            SurveyOutcome outcome;
            try
            {
                IList<SurveyTarget> targets;
                ISurveyRegion region;
                if (activity.Kind == ActivityKinds.SurveySector)
                {
                    var sector = SectorKeys.ParseRegion(activity.Region);
                    if (!sector.HasValue) throw new InvalidOperationException("Invalid sector " + activity.Region);
                    targets = BuildSectorTargets(scenario, sector.Value, activity.Instruments, activity.EndUT, out region);
                }
                else
                {
                    targets = BuildTargets(scenario, activity.Region, activity.Instruments, activity.EndUT, out var regionBodies);
                    region = new TargetSetRegion(activity.Region, regionBodies);
                }
                outcome = SurveyRules.Evaluate(targets, region, activity.Instruments, activity.Seed, SettingsLoader.Current);
            }
            catch (Exception e)
            {
                Failed(scenario, activity, e);
                return;
            }

            // Exactly once: remove first, then apply (nothing below can bring the activity back).
            if (!scenario.Observatory.Remove(activity)) return;
            DeleteAlarm(activity);

            var lines = new List<ReportLine>();
            double science = 0, reputation = 0;
            var system = new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen);
            foreach (var confirmed in ReportRules.Order(outcome.Confirmed, scenario.Hierarchy))
            {
                if (!scenario.Ledger.TryAdvance(confirmed.Id, DiscoveryState.Resolved)) continue;
                var parent = scenario.Hierarchy.GetParent(confirmed.Id);
                lines.Add(new ReportLine(confirmed.Id, parent, confirmed.Magnitude, confirmed.Margin, system.IsStar(parent)));
                var paid = PayDiscovery(scenario, confirmed.Id);
                science += paid.Science;
                reputation += paid.Reputation;
                Log.Info($"Survey {activity.Number}: orbit determined for {confirmed.Id}.");
            }

            // Once every confirmation is applied, so two stars of a pair found together both read "known".
            lines = new List<ReportLine>(BinaryStars.WithSigns(lines, scenario.Ledger, scenario.Seen));

            var result = lines.Count == 0 ? ReportOutcome.NothingNew
                : scenario.Observatory.AnyDiscovery ? ReportOutcome.Discovery : ReportOutcome.FirstDiscovery;
            var ids = new List<string>();
            foreach (var i in activity.Instruments) ids.Add(i.Id);
            var report = new ActivityReport(activity.EndUT, activity.Kind, activity.Region, ids, lines,
                outcome.MoreDetected, outcome.FaintSignals, outcome.Reach, result, science, reputation,
                activity.EndUT - activity.StartUT, activity.Seed);
            scenario.Observatory.AddReport(report);
            Log.Info($"Survey {activity.Number} complete: {lines.Count} confirmed, {outcome.MoreDetected} more, faint={outcome.FaintSignals}.");
            Announce(report);
            RefreshWindow();
        }

        /// <summary>
        /// Survey targets of a region at time <paramref name="ut"/> (the activity's end, or now for the DevWindow odds).
        /// Reads data of hidden bodies only to hand it to Core.
        /// </summary>
        internal static IList<SurveyTarget> BuildTargets(SkywatchScenario scenario, string region,
            IList<SurveyInstrument> instruments, double ut, out IList<string> regionBodies)
        {
            scenario.EnsureAllBodiesKnown();
            var system = new HomeSystem(scenario.Hierarchy, scenario.Seen.Seen);
            regionBodies = system.Surroundings(region);
            return Targets(scenario, system, regionBodies, instruments, ut);
        }

        /// <summary>Survey targets of one sector, with each body's sector taken at time <paramref name="ut"/>.</summary>
        internal static IList<SurveyTarget> BuildSectorTargets(SkywatchScenario scenario, int sector,
            IList<SurveyInstrument> instruments, double ut, out ISurveyRegion region)
        {
            scenario.EnsureAllBodiesKnown();
            var sky = new Sky(scenario);
            var map = SkyPositions.At(sky, scenario, ut).Map;
            if (map == null) throw new InvalidOperationException("The system has no usable ecliptic.");
            region = new SectorRegion(sector, map);
            return Targets(scenario, sky.System, map.BodiesIn(sector), instruments, ut);
        }

        private static IList<SurveyTarget> Targets(SkywatchScenario scenario, HomeSystem system, IList<string> regionBodies,
            IList<SurveyInstrument> instruments, double ut)
        {
            var snapshots = Snapshots(scenario.Seen, regionBodies, instruments, ut);
            var vessels = new HashSet<string>(VesselBodies.Current());
            var home = FlightGlobals.GetHomeBody();
            return BodyTargets.Build(scenario.Ledger, scenario.Hierarchy, system, regionBodies,
                home != null ? home.bodyName : null, vessels, snapshots, instruments,
                HomeOrbitRadius(scenario), SettingsLoader.Current);
        }

        /// <summary>Distances at time <paramref name="ut"/>, from orbits, all in one pass (one frame of reference).</summary>
        private static Dictionary<string, BodySnapshot> Snapshots(SeenSystem seen, IList<string> regionBodies,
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
                // The light source on the real hierarchy: a star, or the point of a pair of stars (physics ignores the seen system).
                var star = seen.LightSourceOf(name);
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

        // ---------------- Rewards ----------------

        private static double ScienceMultiplier()
        {
            var career = Career();
            return career != null ? career.ScienceGainMultiplier : 1;
        }

        private static GameParameters.CareerParams Career() =>
            HighLogic.CurrentGame != null && HighLogic.CurrentGame.Parameters != null
                ? HighLogic.CurrentGame.Parameters.Career : null;

        private static double? ScienceValue(CelestialBody body) =>
            body != null && body.scienceValues != null ? body.scienceValues.InSpaceHighDataValue : (double?)null;

        /// <summary>
        /// Pays a stage's science into the body's observing campaign; returns what was added to the science pool.
        /// </summary>
        private static double PayScience(SkywatchScenario scenario, CelestialBody body, DiscoveryState stage)
        {
            var settings = SettingsLoader.Current;
            var raw = ScienceValue(body);
            var options = OptionsReader.Current();
            return CampaignSubjects.Pay(body, Rewards.CampaignShare(stage, raw, scenario.Mode, settings, options),
                Rewards.CampaignCap(raw, settings, options), ScienceMultiplier());
        }

        /// <summary>The survey's rewards for one body: the Resolved science and the announcement's reputation.</summary>
        private static Reward PayDiscovery(SkywatchScenario scenario, string bodyName)
        {
            CelestialBody body = null;
            foreach (var b in FlightGlobals.Bodies)
            {
                if (b != null && b.bodyName == bodyName) body = b;
            }
            var career = Career();
            var reward = Rewards.ForStage(DiscoveryState.Resolved, ScienceValue(body), scenario.Mode,
                ScienceMultiplier(), career != null ? career.RepGainMultiplier : 1, SettingsLoader.Current,
                OptionsReader.Current());

            var science = PayScience(scenario, body, DiscoveryState.Resolved);
            double reputation = 0;
            if (reward.Reputation > 0 && Reputation.Instance != null)
                reputation = Reputation.Instance.AddReputation((float)reward.Reputation, TransactionReasons.Progression);
            return new Reward(science, Math.Round(reputation, 1));
        }

        // ---------------- Announcements and alarms ----------------

        private static void Announce(ActivityReport report)
        {
            try
            {
                var text = ReportText.Short(report);
                ScreenMessages.PostScreenMessage(text, 10f, ScreenMessageStyle.UPPER_CENTER);
                if (report.Outcome == ReportOutcome.Stopped) return;
                if (MessageSystem.Instance != null && HighLogic.LoadedScene != GameScenes.MAINMENU)
                {
                    MessageSystem.Instance.AddMessage(new MessageSystem.Message(ReportText.CompleteTitle(report.Kind),
                        text + " " + ReportText.FullReportHint,
                        MessageSystemButton.MessageButtonColor.BLUE, MessageSystemButton.ButtonIcons.MESSAGE));
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "Activity announcement");
            }
        }

        private static uint CreateAlarm(Activity activity)
        {
            try
            {
                if (AlarmClockScenario.Instance == null) return 0;
                var alarm = new AlarmTypeRaw
                {
                    title = ReportText.AlarmTitle(activity.Kind),
                    description = ReportText.AlarmDescription(activity),
                    ut = activity.EndUT,
                    actions = new AlarmActions(AlarmActions.WarpEnum.KillWarp, AlarmActions.MessageEnum.No, false, true),
                };
                return AlarmClockScenario.AddAlarm(alarm) ? alarm.Id : 0;
            }
            catch (Exception e)
            {
                Log.Exception(e, "Activity alarm");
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
                Log.Exception(e, "Activity alarm removal");
            }
        }
    }
}
