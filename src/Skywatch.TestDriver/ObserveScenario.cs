using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Survey;
#if DEBUG
using Skywatch.Dev;
#endif
using Skywatch.Observatory;
using Skywatch.Visibility;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>Slice 2 of v0.1: observe and study (docs/specs/v0.1-observe-study.md, "Automated").</summary>
    internal static partial class Scenarios
    {
        private const string ObserveCareer = "autotest-observe-career";

        public static IEnumerator Observe(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return ObserveLoop(test);
            yield return StudyLoop(test);
            yield return GatingAndPrediction(test);
            yield return StoppedActivity(test);
            yield return ObserveInOtherScenes(test);
            yield return ObserveScience(test);
            yield return ObserveSandbox(test);
            yield return RunningSurveySave(test);
            yield return StudyOldSurveyedBody(test);
        }

        private static double Day => KSPUtil.dateTimeFormatter.Day;

        private static CelestialBody Body(string name) => FlightGlobals.Bodies.First(b => b.bodyName == name);

        private static Activity Running => Observatory.Activities.FirstOrDefault();

        private static ActionCheck CheckOf(string body, BodyAction action) =>
            ActivityController.Check(Mod, new Sky(Mod), body, action);

        /// <summary>A new Career game with Minmus found by the first survey.</summary>
        private static IEnumerator NewGameWithHomeMoon(TestContext test, string folder, Game.Modes mode)
        {
            yield return KspGame.NewGame(folder, mode);
            var candidates = Candidates();
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, candidates)));
            if (Funding.Instance != null) Funding.Instance.AddFunds(100000, TransactionReasons.Cheating);
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Resolved, "Minmus is Resolved after the survey");
        }

        private static IEnumerator ObserveLoop(TestContext test)
        {
            test.Begin("observe: start, cost, duration, cancel");
            yield return NewGameWithHomeMoon(test, ObserveCareer, Game.Modes.CAREER);
            CheckCampaign(test, "Minmus", 0.1);
            var funds = Funds;
            var logged = Observatory.Log.Count;
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            var activity = Running;
            if (!test.Check(activity != null && activity.Kind == ActivityKinds.Observe, "observation started")) yield break;
            test.Check(Near(funds - Funds, 1000), "1000 funds charged");
            test.Check(Math.Abs(activity.EndUT - activity.StartUT - 6 * Day) < 1,
                $"6 days at level 1: {(activity.EndUT - activity.StartUT) / Day:0.00}");
            var alarm = activity.AlarmId;
            test.Check(alarm != 0 && AlarmClockScenario.AlarmExists(alarm), "alarm created");
            ActivityController.Instance.Cancel(activity);
            yield return new WaitForSecondsRealtime(1f);
            test.Check(Running == null && Observatory.Log.Count == logged, "cancelled: nothing running, no log entry");
            test.Check(Near(funds - Funds, 1000), "no refund");
            test.Check(!AlarmClockScenario.AlarmExists(alarm), "alarm removed");

            test.Begin("busy while observing");
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            test.Check(ActivityController.WhyNotSurvey(Mod) == ObservatoryText.Busy, "survey: the Observatory is busy");
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Surveyed);
            test.Check(CheckOf("Duna", BodyAction.Study).Block == ActionBlock.Busy, "study: the Observatory is busy");
            yield return OpenWindow(test, false, false);
            ObservatoryWindow.Instance.Select("Duna");
            yield return new WaitForSecondsRealtime(1.5f);
            var window = ObservatoryWindow.Instance;
            test.Check(window.ActionReason == ObservatoryText.Busy, "window: " + window.ActionReason);
            test.Check(window.SurveyReason == ObservatoryText.Busy, "survey button reason: " + window.SurveyReason);
            test.Check(window.ActivityText != null && window.ActivityText.StartsWith("Observing Minmus", StringComparison.Ordinal),
                "panel: " + window.ActivityText);
            yield return test.Screenshot("observe-running");
            CloseWindow();
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Unknown);

            test.Begin("observe: warp to the end");
            KspGame.Save("quicksave");
            var fundsWhileObserving = Funds;
            var science = Science;
            var reputation = Reputation_;
            yield return WarpToEnd(test);
            var report = Observatory.Log[0];
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Surveyed, "Minmus is Surveyed");
            test.Check(report.Science > 0 && Near(Science - science, report.Science), "science added as reported: " + report.Science);
            test.Check(Near(Reputation_, reputation), "reputation unchanged");
            CheckCampaign(test, "Minmus", 0.4);
            CheckText(test, report, "days of observation of Minmus", "Classification: R2", "Prominent terrain:",
                "Atmosphere: not detected", " science.");
            test.Check(ReportText.ClosingsOfKind(ActivityKinds.Observe).Any(c => ReportText.Lines(report).Contains(c)),
                "an observe closing");

            yield return OpenWindow(test, false, false);
            window = ObservatoryWindow.Instance;
            window.Select("Minmus");
            window.ShowSections(false, true);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(window.DetailLines.Any(l => l.StartsWith("Classification: R2", StringComparison.Ordinal)),
                "details show the profile: " + string.Join(" | ", window.DetailLines.ToArray()));
            test.Check(window.ActionLabel == "Study Minmus", "study offered: " + window.ActionLabel + " " + window.ActionDetail);
            CheckWindowOnScreen(test);
            yield return test.Screenshot("surveyed-details-legend");
            window.ShowSections(true, false);
            CloseWindow();

            test.Begin("observe: quickload gives the same report");
            var text = Text(report);
            yield return KspGame.Load(ObserveCareer, "quicksave");
            test.Check(Running != null && Mod.Ledger.Get("Minmus") == DiscoveryState.Resolved, "quickload: observing again");
            yield return WarpToEnd(test);
            test.Check(Text(Observatory.Log[0]) == text, "same report text after quickload");
            test.Check(Near(Funds, fundsWhileObserving), "funds charged once");
            CheckCampaign(test, "Minmus", 0.4);
        }

        private static IEnumerator StudyLoop(TestContext test)
        {
            test.Begin("study: cancel");
            var funds = Funds;
            var logged = Observatory.Log.Count;
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            var cancelled = Running;
            if (!test.Check(cancelled != null && cancelled.Kind == ActivityKinds.Study, "study started")) yield break;
            var alarm = cancelled.AlarmId;
            test.Check(alarm != 0 && AlarmClockScenario.AlarmExists(alarm), "alarm created");
            ActivityController.Instance.Cancel(cancelled);
            yield return new WaitForSecondsRealtime(1f);
            test.Check(Running == null && Observatory.Log.Count == logged, "cancelled: nothing running, no log entry");
            test.Check(Near(funds - Funds, 2000), "no refund");
            test.Check(!AlarmClockScenario.AlarmExists(alarm), "alarm removed");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Surveyed, "Minmus stays Surveyed");
            CheckCampaign(test, "Minmus", 0.4);

            test.Begin("study: cost, duration, quickload");
            funds = Funds;
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            var activity = Running;
            if (!test.Check(activity != null && activity.Kind == ActivityKinds.Study, "study started")) yield break;
            test.Check(Near(funds - Funds, 2000), "2000 funds charged");
            var duration = activity.EndUT - activity.StartUT;
            var expected = ActivityController.DurationSeconds(new Sky(Mod), "Minmus", BodyAction.Study, activity.Margin);
            test.Check(Math.Abs(duration - expected) < 1 && duration >= 10 * Day, $"study lasts {duration / Day:0.00} days");
            yield return new WaitForSecondsRealtime(1f);
            KspGame.Save("quicksave");
            var science = Science;
            yield return WarpToEnd(test);
            yield return new WaitForSecondsRealtime(1f);
            var report = Observatory.Log[0];
            var text = Text(report);
            CheckText(test, report, "Study of Minmus", "Minmus can now be targeted", " science.");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Characterized, "Minmus is Characterized");
            test.Check(TargetGuard.Allows(Body("Minmus")), "Minmus can be targeted");
            test.Check(Near(Science - science, report.Science), "science added as reported: " + report.Science);
            CheckCampaign(test, "Minmus", 1);

            var fundsAfter = Funds;
            yield return KspGame.Load(ObserveCareer, "quicksave");
            test.Check(Running != null && Mod.Ledger.Get("Minmus") == DiscoveryState.Surveyed, "quickload: studying again");
            CheckCampaign(test, "Minmus", 0.4);
            yield return WarpToEnd(test);
            test.Check(Text(Observatory.Log[0]) == text, "same report text after quickload");
            test.Check(Near(Funds, fundsAfter), "funds charged once");

            test.Begin("tracking station after the study");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            RunSelfTests();
            CheckCampaign(test, "Minmus", 1);
            yield return test.Screenshot("studied-tracking-station");
            yield return OpenWindow(test, true, true);
            yield return test.Screenshot("studied-window-log");
            CloseWindow();
            yield return KspGame.GoTo(GameScenes.SPACECENTER);

            test.Begin("study again pays nothing");
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Surveyed);
            var subjectScience = Subject("Minmus").science;
            science = Science;
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return FinishNow(test, 1);
            report = Observatory.Log[0];
            test.Check(report.Science == 0 && Near(Science, science), "no science");
            test.Check(!ReportText.Lines(report).Any(l => l.EndsWith(" science.", StringComparison.Ordinal)), "no science line");
            test.Check(Near(Subject("Minmus").science, subjectScience), "subject unchanged");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Characterized, "Minmus is Characterized again");

            test.Begin("a second survey of the same body pays no science");
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Unknown);
            var next = Observatory.NextActivityNumber;
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, next, new[] { "Minmus" })));
            science = Science;
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            report = Observatory.Log[0];
            test.Check(report.Lines.Count == 1 && report.Science == 0 && Near(Science, science), "resolved again, no science");
            test.Check(!ReportText.Lines(report).Any(l => l.Contains(" science")), "no science in the report");
            CheckCampaign(test, "Minmus", 1);
            // The campaign is full, so the body goes back to Characterized before the next self-tests.
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Characterized);
        }

        private static ScienceSubject Subject(string body) =>
            ResearchAndDevelopment.GetSubjectByID(CampaignSubjects.Id(Body(body)));

        /// <summary>The body's observing campaign exists, is titled and is filled to this part of its cap.</summary>
        private static void CheckCampaign(TestContext test, string body, double filled)
        {
            var subject = Subject(body);
            if (!test.Check(subject != null, "campaign exists for " + body)) return;
            test.Note($"| {subject.id} \"{subject.title}\" science={subject.science} cap={subject.scienceCap}");
            test.Check(Math.Abs(subject.science / subject.scienceCap - filled) < 0.001,
                $"{body} campaign at {filled * 100:0}%: {subject.science / subject.scienceCap * 100:0.0}%");
            test.Check(subject.title == "Observing campaign of " + body, "subject title: " + subject.title);
        }

        private static IEnumerator GatingAndPrediction(TestContext test)
        {
            test.Begin("gating, too faint and closest approach at level 3");
            Observatory.Level = 3;
            foreach (var name in new[] { "Duna", "Ike", "Eeloo", "Dres", "Jool" })
                Mod.Ledger.ForceSet(name, DiscoveryState.Resolved);
            yield return OpenWindow(test, false, false);
            var window = ObservatoryWindow.Instance;
            window.Select("Ike");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(window.ActionReason == "Observe Duna first.", "Ike: " + window.ActionReason);
            // The highest level reaches every stock body, so the too-faint reason is checked one level below.
            Observatory.Level = 2;
            window.MarkDirty();
            window.Select("Eeloo");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(window.ActionReason != null && window.ActionReason.StartsWith("Too faint now: magnitude", StringComparison.Ordinal) &&
                       window.ActionReason.EndsWith("Beyond this instrument's reach, even at its brightest.", StringComparison.Ordinal),
                "Eeloo: " + window.ActionReason);
            yield return test.Screenshot("too-faint");
            Observatory.Level = 3;
            window.MarkDirty();
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Surveyed);
            Mod.Ledger.ForceSet("Ike", DiscoveryState.Surveyed);
            window.Select("Ike");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(window.ActionLabel == null && window.ActionReason == "Study Duna first.", "Ike: " + window.ActionReason);
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Resolved);
            Mod.Ledger.ForceSet("Ike", DiscoveryState.Resolved);
            window.Select("Duna");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Note("| Duna details: " + string.Join(" | ", window.DetailLines.ToArray()) + " / " + window.ActionLabel +
                      " " + window.ActionDetail + " " + window.ActionReason);
            yield return test.Screenshot("resolved-details");
            window.Select(null);
            yield return new WaitForSecondsRealtime(1f);
            foreach (var row in window.Rows) test.Note($"| {row.Label}: {row.MagnitudeText} [{row.StateText}]");
            yield return test.Screenshot("catalog-approach");
            CloseWindow();

            foreach (var name in new[] { "Duna", "Dres", "Jool" }) CheckPrediction(test, name);
            foreach (var name in new[] { "Moho", "Eve", "Eeloo" }) NotePrediction(test, name);
#if DEBUG
            DevWindow.LogObserveStudy(Mod);
#endif
        }

        /// <summary>Error of the predicted time against the sampled minimum distance, as a part of the synodic period.</summary>
        private static double? PredictionError(string name, out double delayDays)
        {
            delayDays = 0;
            var sky = new Sky(Mod);
            var now = Now;
            var outlook = sky.Outlook(name, now);
            if (!outlook.HasValue) return null;
            var home = sky.Home;
            var target = Body(name);
            var synodic = 1 / Math.Abs(1 / home.orbit.period - 1 / target.orbit.period);
            var predicted = now + outlook.Value.Delay;
            delayDays = outlook.Value.Delay / Day;
            const int samples = 4000;
            double best = double.MaxValue, bestUT = predicted;
            for (var i = 0; i <= samples; i++)
            {
                var ut = predicted + synodic * ((double)i / samples - 0.5);
                var distance = (target.getTruePositionAtUT(ut) - home.getTruePositionAtUT(ut)).magnitude;
                if (distance >= best) continue;
                best = distance;
                bestUT = ut;
            }
            return Math.Abs(bestUT - predicted) / synodic;
        }

        private static void CheckPrediction(TestContext test, string name)
        {
            var error = PredictionError(name, out var days);
            test.Check(error.HasValue && error.Value <= 0.05,
                $"{name}: closest approach in {days:0} days, {error * 100:0.0}% of a synodic period from the real minimum");
        }

        private static void NotePrediction(TestContext test, string name)
        {
            var error = PredictionError(name, out var days);
            test.Note($"| {name}: predicted in {days:0} days, error {error * 100:0.0}% of a synodic period");
        }

        private static IEnumerator StoppedActivity(TestContext test)
        {
            test.Begin("stopped when the target moves on");
            var funds = Funds;
            var science = Science;
            ActivityController.Instance.StartOnBody("Duna", BodyAction.Observe);
            var activity = Running;
            if (!test.Check(activity != null, "observing Duna")) yield break;
            var alarm = activity.AlarmId;
            Mod.Ledger.TryAdvance("Duna", DiscoveryState.Characterized);
            yield return new WaitForSecondsRealtime(1f);
            var report = Observatory.Log[0];
            test.Check(Running == null && report.Outcome == ReportOutcome.Stopped, "stopped, the instrument is free");
            CheckText(test, report, "the observation of Duna was stopped");
            test.Check(Near(Science, science), "no reward");
            test.Check(Near(funds - Funds, 1000), "no refund");
            test.Check(!AlarmClockScenario.AlarmExists(alarm), "alarm removed");
        }

        private static IEnumerator ObserveInOtherScenes(TestContext test)
        {
            foreach (var step in new[]
                     {
                         new KeyValuePair<GameScenes, BodyAction>(GameScenes.TRACKSTATION, BodyAction.Observe),
                         new KeyValuePair<GameScenes, BodyAction>(GameScenes.EDITOR, BodyAction.Study),
                     })
            {
                test.Begin($"{step.Value} completes in {step.Key}");
                ActivityController.Instance.StartOnBody("Jool", step.Value);
                var reports = Observatory.Log.Count;
                yield return KspGame.GoTo(step.Key);
                test.Check(Running != null, "still running after the scene change");
                yield return FinishNow(test, 0);
                yield return new WaitForSecondsRealtime(3f);
                test.Check(Running == null, "completed");
                test.Check(Observatory.Log.Count == Math.Min(reports + 1, ObservatoryState.LogCapacity), "exactly one new report");
                test.Check(Mod.Ledger.Get("Jool") == ActivityRules.TargetStage(step.Value), "Jool is " + Mod.Ledger.Get("Jool"));
                if (step.Key == GameScenes.TRACKSTATION) RunSelfTests();
                yield return KspGame.GoTo(GameScenes.SPACECENTER);
            }
            RunSelfTests();
        }

        private static IEnumerator ObserveScience(TestContext test)
        {
            test.Begin("science mode: free, pays science");
            yield return NewGameWithHomeMoon(test, "autotest-observe-science", Game.Modes.SCIENCE_SANDBOX);
            CheckCampaign(test, "Minmus", 0.1);
            foreach (var action in new[] { BodyAction.Observe, BodyAction.Study })
            {
                test.Check(ActivityController.Cost(Mod, action) == 0, action + " is free");
                var science = Science;
                ActivityController.Instance.StartOnBody("Minmus", action);
                yield return FinishNow(test, 1);
                test.Check(Science > science && Near(Science - science, Observatory.Log[0].Science),
                    action + " pays " + Observatory.Log[0].Science);
                CheckCampaign(test, "Minmus", action == BodyAction.Observe ? 0.4 : 1);
            }
            RunSelfTests();
        }

        private static IEnumerator ObserveSandbox(TestContext test)
        {
            test.Begin("sandbox: no actions");
            yield return KspGame.NewGame("autotest-observe-sandbox", Game.Modes.SANDBOX);
            yield return OpenWindow(test, false, false);
            var window = ObservatoryWindow.Instance;
            window.Select("Minmus");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(window.ActionLabel == null && window.ActionReason == null, "no action button or reason");
            yield return test.Screenshot("sandbox-details");
            CloseWindow();
        }

        private static IEnumerator RunningSurveySave(TestContext test)
        {
            test.Begin("a save with a survey running loads and completes");
            yield return KspGame.NewGame("autotest-observe-old", Game.Modes.CAREER);
            Funding.Instance.AddFunds(5000, TransactionReasons.Cheating);
            ActivityController.Instance.StartSurvey();
            KspGame.Save();
            yield return KspGame.Load("autotest-observe-old");
            test.Check(Running != null && Running.Kind == ActivityKinds.SurveySurroundings && Running.TargetBody == null,
                "the survey is running");
            yield return FinishNow(test, 1);
            test.Check(Observatory.Log.Count == 1, "one report");
        }

        private static IEnumerator StudyOldSurveyedBody(TestContext test)
        {
            test.Begin("a v0.01 save with a Surveyed body: it can be studied");
            yield return KspGame.NewGame("autotest-observe-surveyed", Game.Modes.CAREER);
            yield return KspGame.RewriteSkywatchData(scenario =>
            {
                scenario.RemoveNode("OBSERVATORY");
                scenario.GetNode("BODIES").SetValue("Minmus", "Surveyed", true);
            });
            Funding.Instance.AddFunds(5000, TransactionReasons.Cheating);
            test.Check(Observatory.Log.Count == 0 && Mod.Ledger.Get("Minmus") == DiscoveryState.Surveyed, "loaded as saved");
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return FinishNow(test, 1);
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Characterized, "Minmus is Characterized");
            test.Check(Observatory.Log.Count == 1 && Observatory.Log[0].Science > 0, "report with science");
            CheckCampaign(test, "Minmus", 0.6); // no backfill of the stages reached before
            RunSelfTests();
        }

        /// <summary>Observe and study of the home moon, and a closest approach, in a planet pack.</summary>
        private static IEnumerator PlanetsObserve(TestContext test)
        {
            test.Begin("planet pack: observe and study the home moon");
            foreach (var body in FlightGlobals.Bodies)
                test.Note($"| {body.bodyName}: solid={body.hasSolidSurface} surface={body.pqsController != null} biomes={body.BiomeMap != null}");
            var home = FlightGlobals.GetHomeBody();
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            yield return FinishNow(test, 1);
            var digit = BodyProfile.Digit(Body("Minmus").Radius, home.Radius);
            CheckText(test, Observatory.Log[0], "Classification: R" + digit, home.displayName.LocalizeRemoveGender() + "'s radius");
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return FinishNow(test, 1);
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Characterized, "Minmus studied");
            CheckCampaign(test, "Minmus", 1);

            var stock = new[] { "Moho", "Eve", "Duna", "Dres", "Jool", "Eeloo" };
            var planet = FlightGlobals.Bodies
                .Where(b => b.referenceBody == FlightGlobals.Bodies[0] && b != FlightGlobals.Bodies[0] &&
                            Mod.Ledger.Get(b.bodyName) == DiscoveryState.Unknown)
                .OrderBy(b => stock.Contains(b.bodyName) ? 1 : 0).FirstOrDefault();
            if (!test.Check(planet != null, "a pack planet to resolve")) yield break;
            Mod.Ledger.ForceSet(planet.bodyName, DiscoveryState.Resolved);
            yield return OpenWindow(test, false, false);
            var window = ObservatoryWindow.Instance;
            window.Select(planet.bodyName);
            yield return new WaitForSecondsRealtime(1.5f);
            var row = window.Rows.FirstOrDefault(r => r.BodyName == planet.bodyName);
            test.Check(row != null && window.DetailLines.Any(l => l.Contains(" best ") || l.Contains("near its brightest")),
                $"{planet.bodyName}: {row?.MagnitudeText} | " + string.Join(" | ", window.DetailLines.ToArray()));
            yield return test.Screenshot("planets-approach");
            window.Select("Minmus");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return test.Screenshot("planets-profile");
            CloseWindow();
            RunSelfTests();
        }
    }
}
