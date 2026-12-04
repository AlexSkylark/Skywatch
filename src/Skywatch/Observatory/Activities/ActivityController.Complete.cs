using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using Skywatch.PerSave;
using Skywatch.Config;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Activities
{
    /// <summary>Completion: Core decides, then the activity is removed and its results applied (funds, science, reports, alarms).</summary>
    internal sealed partial class ActivityController
    {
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
