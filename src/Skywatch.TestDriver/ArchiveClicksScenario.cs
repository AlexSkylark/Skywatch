using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using KSP.UI;
using KSP.UI.Screens;
using Skywatch.Archive;
using Skywatch.Core.Discovery;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// The science archive used with the mouse: every body row, sort button and filter entry is clicked, and after each
    /// click nothing on the screen names a hidden body. Each click has a control that shows it arrived.
    /// </summary>
    internal static partial class Scenarios
    {
        private static bool _clickFailed;

        public static IEnumerator ArchiveClicks(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("the game window can be clicked");
            yield return RealMouse.Focus();
            if (!test.Check(RealMouse.Problem == null, "no click is sent: " + (RealMouse.Problem ?? "ready"))) yield break;

            test.Begin("archive clicks: new career, every row, sort and filter");
            _clickFailed = false;
            yield return KspGame.NewGame("autotest-archive-clicks", Game.Modes.CAREER);
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, Candidates())));
            AddResult("crewReport", "Kerbin", ExperimentSituations.SrfLanded, "Shores");
            AddResult("surfaceSample", "Kerbin", ExperimentSituations.SrfSplashed, "Water");
            AddResult("crewReport", "Mun", ExperimentSituations.InSpaceLow, "");
            AddResult("surfaceSample", "Mun", ExperimentSituations.SrfLanded, "Midlands");
            AddResult("crewReport", "Minmus", ExperimentSituations.InSpaceLow, "");
            AddResult("surfaceSample", "Minmus", ExperimentSituations.SrfLanded, "Flats");
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            yield return ClickSorts(test);
            yield return ClickFilters(test, "nothing selected");
            foreach (var body in new[] { "Sun", "Kerbin", "Mun" })
            {
                yield return ClickRow(test, body);
                if (_clickFailed) yield break;
                CheckRows(test, "Sun", "Kerbin", "Mun");
                CheckNoLeak(test, body + " clicked");
                yield return ClickSorts(test);
                yield return ClickFilters(test, body);
                if (body == "Kerbin")
                {
                    CheckEvenRows(test, "Sun", "Kerbin", "Mun");
                    yield return test.Screenshot("archive-clicks-kerbin");
                }
            }

            test.Begin("archive clicks: a state changed with the R&D open shows at the next opening");
            var rows = RowNames();
            // What the DevWindow's buttons do.
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Resolved);
            yield return new WaitForSecondsRealtime(1f);
            test.Check(RowNames().SequenceEqual(rows), "the open screen keeps its rows");
            yield return ClickRow(test, "Kerbin");
            if (_clickFailed) yield break;
            yield return ClickSorts(test);
            yield return ClickFilters(test, "Kerbin, after the change");
            yield return CloseArchive();
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            CheckRows(test, "Sun", "Kerbin", "Mun", "Minmus");
            yield return ClickRow(test, "Kerbin");
            if (_clickFailed) yield break;
            CheckEvenRows(test, "Sun", "Kerbin", "Mun", "Minmus");
            yield return ClickRow(test, "Minmus");
            if (_clickFailed) yield break;
            // The control of every "no hidden name" above: the same reading finds the name once it is shown.
            test.Check(ScreenTexts().Any(text => text.Contains("Minmus")), "the screen's texts now name Minmus");
            yield return test.Screenshot("archive-clicks-minmus");
            yield return CloseArchive();
        }

        private static List<string> ScreenTexts() => Controller_.GetComponentsInChildren<TMPro.TextMeshProUGUI>()
            .Select(label => label.text)
            .Concat(new[] { Controller_.instructorText.text, Controller_.reportsFoundLabel.text })
            .Where(text => text != null).ToList();

        private static IEnumerator ClickRow(TestContext test, string body)
        {
            var row = Row(body);
            if (!test.Check(row != null && row.gameObject.activeInHierarchy, body + " has a row on screen"))
            {
                _clickFailed = true;
                yield break;
            }
            yield return ClickOn(test, (RectTransform)row.background.transform, body + "'s row");
            if (!_clickFailed) _clickFailed = !test.Check(row.selected, "the click selects " + body);
        }

        private static IEnumerator ClickSorts(TestContext test)
        {
            var sorter = Controller_.reportListSorter;
            var active = typeof(UIListSorter).GetField("activeSortingMode", BindingFlags.Instance | BindingFlags.NonPublic);
            for (var i = 0; i < sorter.sortingButtonStates.Length && !_clickFailed; i++)
            {
                // Twice: both directions.
                for (var time = 0; time < 2 && !_clickFailed; time++)
                {
                    yield return ClickOn(test, (RectTransform)sorter.sortingButtonStates[i].transform, "sort " + i);
                    if (_clickFailed) yield break;
                    test.Check(ReferenceEquals(active.GetValue(sorter), sorter.sortingButtonStates[i]), $"sort {i} is the active one");
                    CheckNoLeak(test, $"sort {i}");
                }
            }
        }

        private static IEnumerator ClickFilters(TestContext test, string what)
        {
            foreach (var list in Controller_.dropdownListContainer.lists)
            {
                var count = list.scrollList.GetUiListItems().Count;
                test.Note($"| {what}: {count} entries in {list.name}");
                for (var i = 0; i < count && !_clickFailed; i++)
                {
                    var before = ResultIds().Count;
                    if (i >= list.scrollList.GetUiListItems().Count) break;
                    yield return ClickEntry(test, list, i);
                    if (_clickFailed) yield break;
                    var key = list.sortingBy;
                    if (!test.Check(!string.IsNullOrEmpty(key), $"{list.name} entry {i} is selected")) continue;
                    test.Check(ResultIds().Count > 0 && ResultIds().Count <= before,
                        $"{list.name} '{key}': {ResultIds().Count} of {before} results");
                    CheckNoLeak(test, $"{what}, {list.name} '{key}'");
                    // The same entry again clears the filter.
                    var selected = list.scrollList.GetUiListItems().ToList()
                        .FindIndex(item => item.GetComponent<RDDropDownListItem>().radioButton.Value);
                    if (!test.Check(selected >= 0, $"{list.name} '{key}' stays marked")) continue;
                    yield return ClickEntry(test, list, selected);
                    if (_clickFailed) yield break;
                    test.Check(string.IsNullOrEmpty(list.sortingBy) && ResultIds().Count == before,
                        $"{list.name} '{key}' cleared: {ResultIds().Count} results");
                }
            }
        }

        private static IEnumerator ClickEntry(TestContext test, RDDropDownList list, int index)
        {
            var entry = list.scrollList.GetUiListItems()[index].GetComponent<RDDropDownListItem>();
            yield return ClickOn(test, (RectTransform)entry.radioButton.transform, $"{list.name} entry {index}");
        }

        /// <summary>A real click on the middle of an element, after scrolling its list until it is what is under there.</summary>
        private static IEnumerator ClickOn(TestContext test, RectTransform target, string what)
        {
            yield return null;
            var scrolls = target.GetComponentsInParent<ScrollRect>();
            var position = 1f;
            while (!OnTop(target) && scrolls.Length > 0 && position >= -0.001f)
            {
                foreach (var scroll in scrolls) scroll.verticalNormalizedPosition = Mathf.Clamp01(position);
                position -= 0.05f;
                yield return null;
            }
            if (!OnTop(target))
            {
                _clickFailed = true;
                test.Check(false, what + " cannot be reached on screen");
                yield break;
            }
            var point = ScreenPoint(target);
            yield return RealMouse.Click(new Vector2(point.x, Screen.height - point.y));
            if (RealMouse.Problem != null)
            {
                _clickFailed = true;
                test.Check(false, "click not made: " + RealMouse.Problem);
            }
        }

        /// <summary>The middle of an element, in Unity's screen pixels (from the bottom-left).</summary>
        private static Vector2 ScreenPoint(RectTransform target)
        {
            var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(camera, target.TransformPoint(target.rect.center));
        }

        private static bool OnTop(RectTransform target)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = ScreenPoint(target) }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target);
        }

        /// <summary>The shown rows are these, one under the other with the same spacing: no hole where a body was removed.</summary>
        private static void CheckEvenRows(TestContext test, params string[] expected)
        {
            var shown = Rows_().Where(row => row.gameObject.activeInHierarchy).Select(row =>
            {
                var corners = new Vector3[4];
                ((RectTransform)row.transform).GetWorldCorners(corners);
                return new { Name = row.name, Bottom = corners[0].y, Top = corners[1].y };
            }).OrderByDescending(row => row.Top).ToList();
            var gaps = shown.Skip(1).Select((row, i) => shown[i].Bottom - row.Top).ToList();
            test.Check(shown.Count == expected.Length && (gaps.Count == 0 || gaps.Max() - gaps.Min() < 1f),
                $"rows on screen {string.Join(", ", shown.Select(row => row.Name).ToArray())}; gaps " +
                string.Join(", ", gaps.Select(gap => gap.ToString("0.#")).ToArray()));
        }

        /// <summary>Each row hangs from the row of the body it orbits.</summary>
        private static void CheckNesting(TestContext test)
        {
            var wrong = new List<string>();
            foreach (var row in Rows_())
            {
                var name = ArchiveFilter.RowBodyName(row.name);
                var body = FlightGlobals.Bodies.FirstOrDefault(b => b.bodyName == name);
                if (body == null) continue;
                var orbits = body.referenceBody != null && body.referenceBody != body ? body.referenceBody.bodyName : null;
                var under = row.parent != null ? ArchiveFilter.RowBodyName(row.parent.name) : null;
                if (orbits != under) wrong.Add($"{name} under {under ?? "nothing"}, orbits {orbits ?? "nothing"}");
            }
            test.Check(wrong.Count == 0, $"{Rows_().Count} rows hang from the body they orbit {string.Join(" | ", wrong.ToArray())}");
        }

        private static void AddResult(string experiment, string bodyName, ExperimentSituations situation, string biome)
        {
            var body = FlightGlobals.Bodies.First(b => b.bodyName == bodyName);
            var subject = ResearchAndDevelopment.GetExperimentSubject(
                ResearchAndDevelopment.GetExperiment(experiment), situation, body, biome, biome);
            subject.science = 3f;
        }
    }
}
