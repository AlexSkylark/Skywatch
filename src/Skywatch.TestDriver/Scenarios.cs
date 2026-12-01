using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;
#if DEBUG
using Skywatch.Dev.SelfTests;
#endif
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// The scenarios. They act through the same methods the mod's buttons call and check the resulting game state.
    /// Written for the stock system (they are tests, so stock names are fine here).
    /// </summary>
    internal static partial class Scenarios
    {
        private static SkywatchScenario Mod => SkywatchScenario.Instance;
        private static ObservatoryState Observatory => SkywatchScenario.Instance.Observatory;
        private static double Now => Planetarium.GetUniversalTime();
        private static double Funds => Funding.Instance != null ? Funding.Instance.Funds : 0;
        private static double Science => ResearchAndDevelopment.Instance != null ? ResearchAndDevelopment.Instance.Science : 0;
        private static double Reputation_ => Reputation.Instance != null ? Reputation.Instance.reputation : 0;

        /// <summary>Main menu, a copy of an existing save, one screenshot.</summary>
        public static IEnumerator Smoke(TestContext test)
        {
            test.Begin("load a save");
            yield return new WaitForSecondsRealtime(3f);
            yield return KspGame.Load("autotest-smoke");
            test.Check(Mod != null, "the Skywatch scenario is loaded");
            yield return test.Screenshot("space-center");
        }

        /// <summary>Slice 1 of v0.1: the survey of the surroundings.</summary>
        public static IEnumerator Survey(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return Career(test);
            yield return OtherScenes(test);
            yield return ScienceMode(test);
            yield return Sandbox(test);
            yield return OldSave(test);
        }

        /// <summary>A planet pack: discovery stays within the home system. Run in the planet pack install.</summary>
        public static IEnumerator Planets(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("planet pack: new career");
            yield return KspGame.NewGame("autotest-planets-career", Game.Modes.CAREER);
            test.Check(FlightGlobals.Bodies.Count > 17, "the pack adds bodies: " + FlightGlobals.Bodies.Count);
            yield return AwaitBuilding();
            test.Check(Skywatch.Building.BuildingStatus.Availability == Skywatch.Building.BuildingAvailability.Available,
                "the Observatory stands at the pack's KSC");
            CheckBuilding(test, 1);
            if (Controller != null && Controller.Model != null)
            {
                LogModel(test);
                yield return ViewBuilding(test, "planets-building", 220f, 110f);
            }
            var candidates = Candidates();
            var shown = FlightGlobals.Bodies.Select(b => b.bodyName)
                .Where(name => Mod.Ledger.Get(name) != DiscoveryState.Unknown).OrderBy(name => name).ToList();
            test.Check(shown.SequenceEqual(new[] { "Kerbin", "Mun", "Sun" }),
                "only the star, the home world and its most prominent moon are known: " + string.Join(", ", shown.ToArray()));
            test.Check(candidates.SequenceEqual(new[] { "Minmus" }), "candidates are the home system only: " + string.Join(", ", candidates.ToArray()));
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, candidates)));
            var hidden = HiddenBodies();
            Funding.Instance.AddFunds(5000, TransactionReasons.Cheating);
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            var report = Observatory.Log[0];
            test.Check(report.Lines.Count == 1 && report.Lines[0].BodyName == "Minmus", "only the home moon is confirmed");
            CheckText(test, report, "surroundings of Kerbin", "Minmus, very bright: ");
            hidden.Remove("Minmus");
            test.Check(HiddenBodies().SequenceEqual(hidden), $"the other {hidden.Count} hidden bodies stay hidden");
            yield return PlanetsObserve(test);
            yield return PlanetsSky(test);
            yield return OpenWindow(test, true, false);
            yield return test.Screenshot("planets-window");
            CloseWindow();
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            RunSelfTests();
            yield return test.Screenshot("planets-tracking-station");
            yield return PlanetsArchive(test);
            yield return PlanetsContracts(test);
#if DEBUG
            yield return CatalogOrderAndRoles(test);
#endif
        }

        private static IEnumerator PlanetsArchive(TestContext test)
        {
            test.Begin("planet pack: the science archive follows discovery");
            yield return KspGame.NewGame("autotest-planets-archive", Game.Modes.CAREER);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            var rows = RowNames();
            test.Note("| rows: " + string.Join(", ", rows.ToArray()));
            test.Check(rows.Contains("Kerbin") && !rows.Contains("Minmus"), "the home world listed, its hidden moon absent");
            test.Check(rows.All(name => Mod.Ledger.Get(name) != DiscoveryState.Unknown), "no row of an unknown body");
            CheckNoLeak(test, "planet pack, new career");
            yield return test.Screenshot("planets-archive-new-game");
            yield return CloseArchive();

            foreach (var name in Mod.Ledger.BodyNames.ToList()) Mod.Ledger.ForceSet(name, DiscoveryState.Resolved);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            rows = RowNames();
            test.Note($"| {rows.Count} rows of {FlightGlobals.Bodies.Count} bodies: " + string.Join(", ", rows.ToArray()));
            test.Check(rows.Count > 17 && rows.Contains("Minmus"), "resolved, the pack's bodies are listed");
            CheckNesting(test);
            yield return test.Screenshot("planets-archive-resolved");
            yield return CloseArchive();

            foreach (var name in Mod.Ledger.BodyNames.ToList()) Mod.Ledger.ForceSet(name, DiscoveryState.Surveyed);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            test.Check(!Rows_().Any(IsNeutral), "surveyed, every row has the body's own picture");
            yield return test.Screenshot("planets-archive-surveyed");
            // The pack's moons are shown once their planet is selected.
            var parent = Rows_().Where(row => row.hierarchy_level == 1)
                .OrderByDescending(row => Rows_().Count(child => child.parent == row)).First();
            yield return SelectRow(test, Skywatch.Archive.ArchiveFilter.RowBodyName(parent.name));
            yield return test.Screenshot("planets-archive-moons");
            yield return CloseArchive();
        }

        private static IEnumerator PlanetsContracts(TestContext test)
        {
            test.Begin("planet pack: contracts stay on known bodies");
            yield return KspGame.NewGame("autotest-planets-contracts", Game.Modes.CAREER);
            Funding.Instance.AddFunds(500000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(300, TransactionReasons.Cheating);
            yield return new WaitForSecondsRealtime(3f);
            ProgressTracking.Instance.CheatProgression();
            yield return new WaitForSecondsRealtime(1f);
            var rejected = Filter.Rejected;
            CheckCandidates(test, "planet pack, everything reached in progress tracking");
            test.Check(Filter.Rejected > rejected, "candidates about hidden pack bodies were refused");
            test.Check(Offers().All(PassesRule), $"the {Offers().Count} offers pass the rule");
            RunSelfTests();
        }

        private static List<string> HiddenBodies() => FlightGlobals.Bodies.Select(b => b.bodyName)
            .Where(name => Mod.Ledger.Get(name) == DiscoveryState.Unknown).ToList();

        private static IEnumerator Career(TestContext test)
        {
            test.Begin("career: new game");
            yield return KspGame.NewGame("autotest-survey-career", Game.Modes.CAREER);
            // Activity 1 is cancelled, 2 must fail its roll (empty report), 3 must succeed.
            var candidates = Candidates();
            test.Check(candidates.SequenceEqual(new[] { "Minmus" }), "the only candidate is the hidden home moon: " + string.Join(", ", candidates.ToArray()));
            yield return KspGame.SetGameSeed(FindSeed(s => !Passes(s, 2, candidates) && Passes(s, 3, candidates)));

            test.Check(Observatory.Level == 1 && Observatory.Activities.Count == 0 && Observatory.Log.Count == 0, "level 1, nothing running, empty log");
            test.Check(ActivityController.SurveyCost(Mod) == 1000, "survey costs 1000 funds");
            Funding.Instance.AddFunds(50000, TransactionReasons.Cheating);
            yield return OpenWindow(test, false, false);
            yield return test.Screenshot("career-window");

            test.Begin("career: cancel");
            var funds = Funds;
            ActivityController.Instance.StartSurvey();
            var activity = Observatory.Activities.FirstOrDefault();
            if (!test.Check(activity != null, "survey started")) yield break;
            test.Check(Near(funds - Funds, 1000), "1000 funds charged");
            test.Check(activity.AlarmId != 0 && AlarmClockScenario.AlarmExists(activity.AlarmId), "alarm created");
            yield return new WaitForSecondsRealtime(2f);
            yield return test.Screenshot("career-running");
            var alarm = activity.AlarmId;
            ActivityController.Instance.Cancel(activity);
            yield return new WaitForSecondsRealtime(1f);
            test.Check(Observatory.Activities.Count == 0 && Observatory.Log.Count == 0, "cancelled: nothing running, no report");
            test.Check(Near(funds - Funds, 1000), "no refund");
            test.Check(!AlarmClockScenario.AlarmExists(alarm), "alarm removed");
            yield return test.Screenshot("career-cancelled");

            test.Begin("career: failed roll");
            var science = Science;
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            var report = Observatory.Log[0];
            test.Check(report.Lines.Count == 0 && report.FaintSignals, "empty report with faint signals");
            test.Check(Near(Science, science), "no science");
            CheckText(test, report, "Nothing new brighter than magnitude 1", "Faint traces near the limit");
            test.Check(ReportText.ClosingsOf(ReportOutcome.NothingNew).Any(c => ReportText.Lines(report).Contains(c)), "nothing-new closing");

            test.Begin("career: discovery by warping, quickload gives the same report");
            ActivityController.Instance.StartSurvey();
            yield return new WaitForSecondsRealtime(1f);
            KspGame.Save("quicksave");
            science = Science;
            var reputation = Reputation_;
            yield return WarpToEnd(test);
            report = Observatory.Log[0];
            test.Check(report.Lines.Count == 1 && report.Lines[0].BodyName == "Minmus", "Minmus confirmed");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Resolved, "Minmus is Resolved");
            test.Check(report.Science > 0 && Near(Science - science, report.Science), "science added as reported: " + report.Science);
            test.Check(report.Reputation > 0 && Reputation_ > reputation, "reputation added: " + report.Reputation);
            CheckText(test, report, "4 days apart", "Minmus, very bright: ", "Kerbin", " reputation.");
            CheckCampaign(test, "Minmus", 0.1);
            test.Check(ReportText.ClosingsOf(ReportOutcome.FirstDiscovery).Any(c => ReportText.Lines(report).Contains(c)), "first-discovery closing");
            yield return OpenWindow(test, true, false);
            yield return test.Screenshot("career-report");

            var text = Text(report);
            var fundsAfter = Funds;
            yield return KspGame.Load("autotest-survey-career", "quicksave");
            test.Check(Observatory.Activities.Count == 1 && Mod.Ledger.Get("Minmus") == DiscoveryState.Unknown, "quickload: running again, Minmus hidden");
            yield return WarpToEnd(test);
            test.Check(Text(Observatory.Log[0]) == text, "same report text after quickload");
            test.Check(Near(Funds, fundsAfter), "funds charged once");
            CheckCampaign(test, "Minmus", 0.1);

            test.Begin("career: reload keeps the log, second survey finds nothing");
            KspGame.Save();
            yield return KspGame.Load("autotest-survey-career");
            test.Check(Text(Observatory.Log[0]) == text, "same report text after reload");
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            test.Check(Observatory.Log[0].Lines.Count == 0, "second survey confirms nothing");

            test.Begin("career: window sections and larger UI scale");
            yield return OpenWindow(test, true, true);
            CheckWindowOnScreen(test);
            yield return test.Screenshot("window-all-sections");
            var scale = GameSettings.UI_SCALE;
            GameSettings.UI_SCALE = 1.4f;
            yield return new WaitForSecondsRealtime(1f);
            yield return test.Screenshot("window-ui-scale-140");
            CheckWindowOnScreen(test);
            GameSettings.UI_SCALE = scale;
            CloseWindow();
        }

        private static IEnumerator OtherScenes(TestContext test)
        {
            foreach (var scene in new[] { GameScenes.TRACKSTATION, GameScenes.EDITOR })
            {
                test.Begin("completion in " + scene);
                ActivityController.Instance.StartSurvey();
                var reports = Observatory.Log.Count;
                yield return KspGame.GoTo(scene);
                test.Check(Observatory.Activities.Count == 1, "still running after the scene change");
                yield return FinishNow(test, 0);
                yield return new WaitForSecondsRealtime(3f);
                test.Check(Observatory.Activities.Count == 0, "completed");
                test.Check(Observatory.Log.Count == Math.Min(reports + 1, ObservatoryState.LogCapacity), "exactly one new report");
                if (scene == GameScenes.TRACKSTATION)
                {
                    RunSelfTests();
                    yield return test.Screenshot("tracking-station");
                    yield return OpenWindow(test, true, false);
                    yield return test.Screenshot("tracking-station-window");
                    CloseWindow();
                }
                yield return KspGame.GoTo(GameScenes.SPACECENTER);
            }
            RunSelfTests();
        }

        private static IEnumerator ScienceMode(TestContext test)
        {
            test.Begin("science mode");
            yield return KspGame.NewGame("autotest-survey-science", Game.Modes.SCIENCE_SANDBOX);
            var candidates = Candidates();
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, candidates)));
            test.Check(ActivityController.SurveyCost(Mod) == 0, "survey is free");
            yield return OpenWindow(test, false, false);
            yield return test.Screenshot("science-window");
            var science = Science;
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            var report = Observatory.Log[0];
            test.Check(report.Lines.Count == 1 && Science > science && report.Reputation == 0, "discovery pays science only");
            CheckCampaign(test, "Minmus", 0.1);
            CheckText(test, report, " science.");
            CloseWindow();
        }

        private static IEnumerator Sandbox(TestContext test)
        {
            test.Begin("sandbox");
            yield return KspGame.NewGame("autotest-survey-sandbox", Game.Modes.SANDBOX);
            test.Check(ActivityController.WhyNotSurvey(Mod) == ObservatoryText.DiscoveryOff, "no survey: discovery is off");
            yield return OpenWindow(test, false, false);
            yield return test.Screenshot("sandbox-window");
            CloseWindow();
        }

        private static IEnumerator OldSave(TestContext test)
        {
            test.Begin("a v0.01 save (no Observatory data)");
            yield return KspGame.NewGame("autotest-survey-old", Game.Modes.CAREER);
            yield return KspGame.RewriteSkywatchData(scenario =>
            {
                scenario.RemoveNode("OBSERVATORY");
                scenario.GetNode("BODIES").SetValue("Duna", "Surveyed", true);
            });
            test.Check(Observatory.Level == 1 && Observatory.Activities.Count == 0 && Observatory.Log.Count == 0, "level 1, nothing running, empty log");
            test.Check(Mod.Ledger.Get("Duna") == DiscoveryState.Surveyed, "the saved body state is kept");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Unknown, "Minmus still hidden");
        }

        // ---------------- Helpers ----------------

        private static void RunSelfTests()
        {
#if DEBUG
            SelfTestRunner.Instance.RunAll();
#endif
        }

        private static IList<string> Candidates()
        {
            var system = new HomeSystem(Mod.Hierarchy, SkywatchScenario.DescribeBodies());
            return system.Surroundings(ActivityController.HomePlanet(Mod))
                .Where(name => Mod.Ledger.Get(name) == DiscoveryState.Unknown).ToList();
        }

        /// <summary>Whether every candidate would pass a 95% roll in the given activity.</summary>
        private static bool Passes(ulong gameSeed, long activity, IList<string> candidates) =>
            candidates.All(name => StableHash.Roll(StableHash.ActivitySeed(gameSeed, activity), name) < 0.95);

        private static ulong FindSeed(Func<ulong, bool> wanted)
        {
            for (ulong seed = 1; seed < 100000; seed++)
            {
                if (wanted(seed)) return seed;
            }
            throw new InvalidOperationException("No game seed gives the wanted rolls.");
        }

        private static IEnumerator FinishNow(TestContext test, int expectedNewReports)
        {
            var activity = Observatory.Activities.FirstOrDefault();
            if (!test.Check(activity != null, "an activity is running")) yield break;
            ActivityController.Instance.FinishNow();
            yield return Until(() => Observatory.Activities.Count == 0, 15f);
            if (expectedNewReports > 0) test.Check(Observatory.Activities.Count == 0, "activity completed");
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>Warps past the end of the activity: its alarm must stop the warp there.</summary>
        private static IEnumerator WarpToEnd(TestContext test)
        {
            var activity = Observatory.Activities.FirstOrDefault();
            if (!test.Check(activity != null, "an activity is running")) yield break;
            var end = activity.EndUT;
            var day = KSPUtil.dateTimeFormatter.Day;
            TimeWarp.fetch.WarpTo(end + 3 * day);
            yield return Until(() => Observatory.Activities.Count == 0, 90f);
            test.Check(Observatory.Activities.Count == 0, "completed by warping");
            yield return test.Screenshot("warp-completed");
            yield return new WaitForSecondsRealtime(5f);
            test.Check(TimeWarp.CurrentRate <= 1.01f, "warp stopped, rate " + TimeWarp.CurrentRate);
            test.Check(Now - end < 0.5 * day, $"stopped near the end: {(Now - end) / day:0.00} days after");
            TimeWarp.SetRate(0, true, false);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
        }

        private static IEnumerator OpenWindow(TestContext test, bool log, bool how)
        {
            var window = ObservatoryWindow.Instance;
            if (!test.Check(window != null, "Observatory window present")) yield break;
            window.ShowSections(log, how);
            if (!window.IsOpen) window.Open();
            yield return new WaitForSecondsRealtime(1.5f);
        }

        private static void CheckWindowOnScreen(TestContext test)
        {
            var rect = ObservatoryWindow.Instance.ScreenRect;
            test.Check(rect.xMin >= -1 && rect.yMin >= -1 && rect.xMax <= Screen.width + 1 && rect.yMax <= Screen.height + 1,
                $"window inside the screen at UI scale {GameSettings.UI_SCALE}: {rect.yMin:0}..{rect.yMax:0} of {Screen.height}");
            test.Check(rect.yMin >= ObservatoryWindow.TopBar * GameSettings.UI_SCALE - 1,
                "window under the top bar: " + rect.yMin.ToString("0"));
        }

        private static void CloseWindow()
        {
            var window = ObservatoryWindow.Instance;
            if (window != null && window.IsOpen) window.Close();
        }

        private static string Text(ActivityReport report) =>
            ReportText.Header(report) + "\n" + string.Join("\n", ReportText.Lines(report).ToArray());

        private static void CheckText(TestContext test, ActivityReport report, params string[] expected)
        {
            var text = Text(report);
            foreach (var line in text.Split('\n')) test.Note("| " + line);
            foreach (var part in expected) test.Check(text.Contains(part), "report contains \"" + part + "\"");
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) < 0.05;
    }
}
