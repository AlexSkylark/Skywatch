using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using KSP.UI;
using KSP.UI.Screens;
using Skywatch.Archive;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>The R&amp;D science archive (docs/specs/v0.1-archive-visibility.md, "Automated").</summary>
    internal static partial class Scenarios
    {
        private const string ArchiveCareer = "autotest-archive-career";

        public static IEnumerator Archive(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return ArchiveNewGame(test);
            yield return ArchiveOldResults(test);
            yield return ArchiveStages(test);
            yield return ArchiveCap(test);
            yield return ArchiveLowering(test);
            yield return ArchiveReload(test);
#if DEBUG
            yield return ArchiveFailOpen(test);
#endif
            yield return ArchiveOtherModes(test);
        }

        private static IEnumerator ArchiveNewGame(TestContext test)
        {
            test.Begin("archive: new career");
            yield return KspGame.NewGame(ArchiveCareer, Game.Modes.CAREER);
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, Candidates())));
            test.Check(Patches.PatchRegistry.IsInstalled(Patches.ArchiveRowsPatch.Target()) &&
                       Patches.PatchRegistry.IsInstalled(Patches.ArchiveSubjectsPatch.Target()), "both patches installed");
            Funding.Instance.AddFunds(100000, TransactionReasons.Cheating);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            CheckRows(test, "Sun", "Kerbin", "Mun");
            CheckNoLeak(test, "nothing selected");
            yield return test.Screenshot("archive-new-game");
            yield return SelectRow(test, "Kerbin");
            CheckRows(test, "Sun", "Kerbin", "Mun");
            CheckNoLeak(test, "Kerbin selected");
            yield return test.Screenshot("archive-new-game-kerbin");
            yield return CloseArchive();
        }

        private static IEnumerator ArchiveOldResults(TestContext test)
        {
            test.Begin("archive: results from before about hidden bodies stay, unseen");
            AddResult("crewReport", "Mun", ExperimentSituations.InSpaceLow);
            AddResult("crewReport", "Minmus", ExperimentSituations.InSpaceLow);
            AddResult("surfaceSample", "Duna", ExperimentSituations.SrfLanded);
            AddResult("crewReport", "Ike", ExperimentSituations.InSpaceLow);
            AddRecovery("recovery@MinmusFlewBy", "Recovery of a vessel from a flyby of Minmus");
            var science = Science;
            var before = AllSubjects();
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            CheckRows(test, "Sun", "Kerbin", "Mun");
            var results = ResultIds();
            test.Check(results.Any(id => id.Contains("@Mun")), "the result about the Mun is listed");
            test.Check(!results.Any(id => id.Contains("@Minmus") || id.Contains("@Duna") || id.Contains("@Ike")),
                "no result about a hidden body: " + string.Join(", ", results.ToArray()));
            test.Check(Controller_.reportsFoundLabel.text.Contains(results.Count.ToString()),
                "the count is of the shown results: " + Controller_.reportsFoundLabel.text);
            CheckNoLeak(test, "old results");
            yield return test.Screenshot("archive-old-results-hidden");
            yield return CloseArchive();
            test.Check(Near(Science, science), "science points unchanged");
            test.Check(AllSubjects().SequenceEqual(before), $"the {before.Count} subjects and their science unchanged");
        }

        private static IEnumerator ArchiveStages(TestContext test)
        {
            test.Begin("archive: a surveyed moon appears with its campaign and old results");
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            if (!test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Resolved, "Minmus is Resolved")) yield break;
            yield return CheckMinmus(test, 0.1, neutral: true, "resolved");

            test.Begin("archive: observed, the body's picture appears");
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            yield return FinishNow(test, 1);
            yield return CheckMinmus(test, 0.4, neutral: false, "surveyed");

            test.Begin("archive: studied");
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return FinishNow(test, 1);
            yield return CheckMinmus(test, 1.0, neutral: false, "characterized");
        }

        private static IEnumerator CheckMinmus(TestContext test, double campaign, bool neutral, string shot)
        {
            CheckCampaign(test, "Minmus", campaign);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            CheckRows(test, "Sun", "Kerbin", "Mun", "Minmus");
            var row = Row("Minmus");
            if (!test.Check(row != null, "Minmus has a row")) yield break;
            test.Check(IsNeutral(row) == neutral, "Minmus icon is " + (neutral ? "neutral" : "the game's"));
            test.Check(!IsNeutral(Row("Kerbin")) && !IsNeutral(Row("Mun")), "Kerbin and the Mun keep their pictures");
            // Moons are shown once their planet is selected.
            yield return SelectRow(test, "Kerbin");
            yield return SelectRow(test, "Minmus");
            test.Check(Row("Minmus").gameObject.activeInHierarchy, "its row stays on screen");
            var results = ResultIds();
            test.Check(results.Contains(CampaignSubjects.ExperimentId + "@MinmusInSpaceHigh"), "its campaign is listed");
            test.Check(results.Contains("crewReport@MinmusInSpaceLow") && results.Contains("recovery@MinmusFlewBy"),
                "its old results are listed: " + string.Join(", ", results.ToArray()));
            yield return test.Screenshot("archive-minmus-" + shot);
            yield return CloseArchive();
        }

        private static IEnumerator ArchiveCap(TestContext test)
        {
            test.Begin("archive: a moon never shows above its planet");
            Mod.Ledger.ForceSet("Ike", DiscoveryState.Characterized);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            test.Check(Row("Ike") == null && Row("Duna") == null, "Duna and Ike absent");
            test.Check(!ResultIds().Any(id => id.Contains("@Ike")), "no result about Ike");
            CheckNoLeak(test, "Ike characterized under an unknown Duna");
            yield return CloseArchive();

            Mod.Ledger.ForceSet("Duna", DiscoveryState.Resolved);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            CheckRows(test, "Sun", "Kerbin", "Mun", "Minmus", "Duna", "Ike");
            yield return SelectRow(test, "Duna");
            var results = ResultIds();
            // A selected body shows its own results only, as stock does.
            test.Check(results.Contains("surfaceSample@DunaSrfLanded"),
                "the old result of Duna is listed: " + string.Join(", ", results.ToArray()));
            test.Check(IsNeutral(Row("Duna")) && IsNeutral(Row("Ike")), "both with the neutral icon");
            yield return test.Screenshot("archive-duna-resolved");
            yield return SelectRow(test, "Ike");
            test.Check(Row("Ike").gameObject.activeInHierarchy, "Ike's row stays on screen");
            yield return test.Screenshot("archive-ike-resolved");
            test.Check(ResultIds().Contains("crewReport@IkeInSpaceLow"),
                "the old result of Ike is listed: " + string.Join(", ", ResultIds().ToArray()));
#if DEBUG
            ArchiveFilter.LogArchive();
#endif
            yield return CloseArchive();
        }

        private static IEnumerator ArchiveLowering(TestContext test)
        {
            test.Begin("archive: lowering a body hides its campaign, raising it brings the same one back");
            var campaign = CampaignSubjects.ExperimentId + "@MinmusInSpaceHigh";
            var before = AllSubjects();
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Unknown);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            test.Check(Row("Minmus") == null && !ResultIds().Contains(campaign), "Minmus and its campaign absent");
            yield return CloseArchive();
            test.Check(AllSubjects().SequenceEqual(before), "the subjects are untouched");

            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Resolved);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            test.Check(Row("Minmus") != null && ResultIds().Contains(campaign), "both are back");
            yield return CloseArchive();
            test.Check(AllSubjects().SequenceEqual(before), "unchanged");
        }

        private static IEnumerator ArchiveReload(TestContext test)
        {
            test.Begin("archive: the same after quicksave, quickload and reload");
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            var rows = RowNames();
            var results = ResultIds().OrderBy(id => id, StringComparer.Ordinal).ToList();
            yield return CloseArchive();
            KspGame.Save("quicksave");
            foreach (var file in new[] { "quicksave", "persistent" })
            {
                yield return KspGame.Load(ArchiveCareer, file);
                yield return OpenArchive(test);
                if (Controller_ == null) yield break;
                test.Check(RowNames().SequenceEqual(rows), file + ": same rows");
                test.Check(ResultIds().OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(results), file + ": same results");
                yield return CloseArchive();
            }
        }

#if DEBUG
        private static IEnumerator ArchiveFailOpen(TestContext test)
        {
            test.Begin("archive: with the patches failing, the game's own archive");
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Unknown);
            ArchiveFilter.ForceFailure = true;
            yield return OpenArchive(test);
            ArchiveFilter.ForceFailure = false;
            if (Controller_ == null) yield break;
            var rows = RowNames();
            test.Check(rows.Count == FlightGlobals.Bodies.Count && rows.Contains("Minmus"),
                $"every body has a row: {rows.Count} of {FlightGlobals.Bodies.Count}");
            test.Check(ResultIds().Contains("crewReport@MinmusInSpaceLow"), "every result is listed");
            yield return test.Screenshot("archive-fail-open");
            yield return CloseArchive();
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Resolved);
        }
#endif

        private static IEnumerator ArchiveOtherModes(TestContext test)
        {
            test.Begin("archive: science mode");
            yield return KspGame.NewGame("autotest-archive-science", Game.Modes.SCIENCE_SANDBOX);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            CheckRows(test, "Sun", "Kerbin", "Mun");
            CheckNoLeak(test, "science mode");
            yield return CloseArchive();

            test.Begin("archive: sandbox has none");
            yield return KspGame.NewGame("autotest-archive-sandbox", Game.Modes.SANDBOX);
            test.Check(ResearchAndDevelopment.Instance == null, "no R&D data in Sandbox: the archive cannot be opened");
        }

        // ---------------- The screen ----------------

        private static RDArchivesController Controller_;

        /// <summary>Opens the R&amp;D building on its archive tab, as clicking them does.</summary>
        private static IEnumerator OpenArchive(TestContext test)
        {
            Controller_ = null;
            var building = UnityEngine.Object.FindObjectOfType<RnDBuilding>();
            if (!test.Check(building != null, "R&D building present")) yield break;
            building.EnterBuilding();
            // Realtime only: the game's time is stopped while the R&D is open.
            yield return new WaitForSecondsRealtime(3f);
            if (!test.Check(RDController.Instance != null, "R&D screen open")) yield break;
            // The screen has several state panels; the tabs are the one with an "archives" state.
            var panels = Resources.FindObjectsOfTypeAll<UIStatePanel>()
                .Where(p => p.gameObject.activeInHierarchy && p.panelList.Any(state => state.name == "archives")).ToList();
            if (panels.Count == 0)
                test.Note("| state panels: " + string.Join("; ", Resources.FindObjectsOfTypeAll<UIStatePanel>()
                    .Select(p => p.name + " [" + string.Join(", ", p.panelList.Select(state => state.name).ToArray()) + "]").ToArray()));
            foreach (var panel in panels) panel.SetState("archives");
            yield return new WaitForSecondsRealtime(2f);
            var controller = UnityEngine.Object.FindObjectOfType<RDArchivesController>();
            if (test.Check(controller != null && controller.planetList.GetUiListItems().Count > 0, "archive built"))
            {
                Controller_ = controller;
                yield break;
            }
            // Left open, the next step could not open it again.
            yield return test.Screenshot("archive-not-built");
            yield return CloseArchive();
        }

        private static IEnumerator CloseArchive()
        {
            GameEvents.onGUIRnDComplexDespawn.Fire();
            yield return new WaitForSecondsRealtime(3f);
        }

        private static List<RDPlanetListItemContainer> Rows_() => Controller_.planetList.GetUiListItems()
            .Select(item => item.GetComponent<RDPlanetListItemContainer>()).Where(row => row != null).ToList();

        private static List<string> RowNames() => Rows_().Select(row => ArchiveFilter.RowBodyName(row.name)).ToList();

        private static RDPlanetListItemContainer Row(string body) =>
            Rows_().FirstOrDefault(row => ArchiveFilter.RowBodyName(row.name) == body);

        private static bool IsNeutral(RDPlanetListItemContainer row) =>
            row != null && row.planetRawImage.texture != null && row.planetRawImage.texture.name == NeutralIcon.TextureName;

        private static IEnumerator SelectRow(TestContext test, string body)
        {
            var row = Row(body);
            if (!test.Check(row != null, body + " has a row to select")) yield break;
            row.background.Value = true;
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>The results the screen holds and passes through its filters now.</summary>
        private static List<string> ResultIds()
        {
            var field = typeof(RDArchivesController).GetField("reportListDataFiltered",
                BindingFlags.Instance | BindingFlags.NonPublic);
            return ((List<RDArchivesController.ReportData>)field.GetValue(Controller_)).Select(r => r.id).ToList();
        }

        private static void CheckRows(TestContext test, params string[] expected)
        {
            var rows = RowNames();
            test.Check(rows.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(expected.OrderBy(n => n, StringComparer.Ordinal)),
                $"rows are {string.Join(", ", expected)}: {string.Join(", ", rows.ToArray())}");
        }

        /// <summary>No row, result or filter entry names a hidden body.</summary>
        private static void CheckNoLeak(TestContext test, string what)
        {
            var texts = Rows_().Select(row => row.displayName).ToList();
            var field = typeof(RDArchivesController).GetField("reportListDataFiltered",
                BindingFlags.Instance | BindingFlags.NonPublic);
            texts.AddRange(((List<RDArchivesController.ReportData>)field.GetValue(Controller_)).Select(r => r.description));
            var entries = 0;
            foreach (var list in Controller_.dropdownListContainer.lists)
            {
                foreach (var item in list.scrollList.GetUiListItems())
                {
                    entries++;
                    texts.AddRange(item.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Select(label => label.text));
                }
            }

            texts.AddRange(ScreenTexts());

            var leaks = new List<string>();
            foreach (var body in FlightGlobals.Bodies)
            {
                if (DiscoveryVisibility.VisibleState(Mod.Ledger, Mod.Hierarchy, body.bodyName) != DiscoveryState.Unknown)
                    continue;
                var word = new Regex(@"\b" + Regex.Escape(body.bodyName) + @"\b");
                leaks.AddRange(texts.Where(text => text != null && word.IsMatch(text)));
            }
            test.Check(leaks.Count == 0,
                $"{what}: no hidden name in {texts.Count} texts ({entries} filter entries) {string.Join(" | ", leaks.ToArray())}");
        }

        // ---------------- The data ----------------

        private static void AddResult(string experiment, string bodyName, ExperimentSituations situation)
        {
            var body = FlightGlobals.Bodies.First(b => b.bodyName == bodyName);
            var subject = ResearchAndDevelopment.GetExperimentSubject(
                ResearchAndDevelopment.GetExperiment(experiment), situation, body, "", "");
            subject.science = 3f;
        }

        /// <summary>A vessel recovery subject, which the game's own reading of ids cannot tie to a body.</summary>
        private static void AddRecovery(string id, string title)
        {
            var field = typeof(ResearchAndDevelopment).GetField("scienceSubjects",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var subjects = (Dictionary<string, ScienceSubject>)field.GetValue(ResearchAndDevelopment.Instance);
            subjects[id] = new ScienceSubject(id, title, 1f, 6f, 7f) { science = 3f };
        }

        private static List<string> AllSubjects() => ResearchAndDevelopment.GetSubjects()
            .Select(s => s.id + " " + s.science.ToString("0.###")).OrderBy(s => s, StringComparer.Ordinal).ToList();
    }
}
