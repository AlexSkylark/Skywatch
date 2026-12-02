using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.UI;
using KSP.UI.Screens;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Patches;
using Skywatch.PerSave;

namespace Skywatch.Archive
{
    /// <summary>
    /// Applies Core's <see cref="ArchiveVisibility"/> to the R&amp;D science archive: removes the rows of bodies the player
    /// does not know, and the subjects about them from the screen's own copy of the list. R&amp;D data, subjects and the
    /// system prefab are never changed. Anything that cannot be judged stays as stock shows it.
    /// </summary>
    internal static class ArchiveFilter
    {
        private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

        private static AccessTools.FieldRef<RDPlanetListItemContainer, List<RDPlanetListItemContainer>> _children;

        // The rows removed in the last pass, for the one log line of a build.
        private static RDArchivesController _rowsController;
        private static int _rowsHidden;

#if DEBUG
        /// <summary>DevWindow and test driver only: makes both archive patches throw.</summary>
        public static bool ForceFailure { get; set; }
#endif

        private static SkywatchScenario Scenario
        {
            get
            {
                var scenario = SkywatchScenario.Instance;
                return scenario != null && scenario.LedgerReady ? scenario : null;
            }
        }

        /// <summary>After the game (or a mod that rebuilds the list) has made the body rows.</summary>
        public static void FilterRows(RDArchivesController controller)
        {
            ThrowIfForced();
            var scenario = Scenario;
            if (scenario == null || controller == null || controller.planetList == null) return;

            var containers = new List<RDPlanetListItemContainer>();
            var items = new List<UIListItem>();
            foreach (var item in controller.planetList.GetUiListItems())
            {
                var container = item != null ? item.GetComponent<RDPlanetListItemContainer>() : null;
                if (container == null) continue;
                containers.Add(container);
                items.Add(item);
            }

            var rows = new List<ArchiveRow>();
            foreach (var container in containers)
                rows.Add(new ArchiveRow(RowBodyName(container.name), containers.IndexOf(container.parent)));
            var view = ArchiveVisibility.Evaluate(rows, null, scenario.Ledger, scenario.Hierarchy, scenario.Mode,
                OptionsReader.Current());
            WarnNotInHierarchy(view);

            var hidden = 0;
            // Backwards: moons before their planet.
            for (var i = containers.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (!view.RowListed[i])
                    {
                        Remove(controller, containers[i], items[i]);
                        hidden++;
                    }
                    else if (!view.RowRealIcon[i])
                    {
                        NeutralIcon.Apply(containers[i]);
                    }
                }
                catch (Exception e)
                {
                    PatchRegistry.ReportError("ArchiveFilter row", e);
                }
            }
            _rowsController = controller;
            _rowsHidden = hidden;
        }

        /// <summary>The subjects the screen may use: a new list, the subjects themselves untouched.</summary>
        public static List<ScienceSubject> FilterSubjects(RDArchivesController controller, List<ScienceSubject> subjects)
        {
            ThrowIfForced();
            var scenario = Scenario;
            if (scenario == null || subjects == null) return subjects;

            var bodies = new List<string>(subjects.Count);
            foreach (var subject in subjects) bodies.Add(BodyOf(subject));
            var view = ArchiveVisibility.Evaluate(null, bodies, scenario.Ledger, scenario.Hierarchy, scenario.Mode,
                OptionsReader.Current());
            WarnNotInHierarchy(view);
            foreach (var index in view.UnmappedSubjects)
            {
                var id = subjects[index] != null ? subjects[index].id : null;
                var experiment = id != null ? id.Split('@')[0] : "?";
                if (Warned.Add("experiment " + experiment))
                    Log.Warn($"Archive: no body found for a result of '{experiment}'; showing it.");
            }

            var shown = new List<ScienceSubject>(subjects.Count);
            for (var i = 0; i < subjects.Count; i++)
            {
                if (view.SubjectShown[i]) shown.Add(subjects[i]);
            }

            var hiddenRows = _rowsController == controller ? _rowsHidden : 0;
            var hiddenSubjects = subjects.Count - shown.Count;
            if (hiddenRows > 0 || hiddenSubjects > 0)
                Log.Info($"Archive: hid {hiddenRows} bodies and {hiddenSubjects} results.");
            return shown;
        }

        /// <summary>
        /// The body name of a row. The archive builds its rows from the system prefab, which keeps the name a body had
        /// before a planet pack renamed it; the body's game object keeps that name too (CelestialBody.name does not).
        /// Returns the row's name if no body has it.
        /// </summary>
        public static string RowBodyName(string rowName)
        {
            if (FlightGlobals.Bodies == null) return rowName;
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && body.gameObject.name == rowName) return body.bodyName;
            }
            return BodyName(rowName);
        }

        /// <summary>The body name behind a body the game read from a subject id; the given name if there is none.</summary>
        private static string BodyName(string name)
        {
            if (FlightGlobals.Bodies == null) return name;
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && (body.bodyName == name || body.name == name)) return body.bodyName;
            }
            return name;
        }

        /// <summary>The body a subject is about, as the game reads it; null if it cannot be told.</summary>
        public static string BodyOf(ScienceSubject subject)
        {
            try
            {
                if (subject == null || subject.id == null || FlightGlobals.Bodies == null) return null;
                // Typed outs: the method has an overload that returns the situation as an enum.
                ScienceUtil.GetExperimentFieldsFromScienceID(subject.id, out string read, out string _, out string _);
                var stock = string.IsNullOrEmpty(read) ? null : BodyName(read);
                var matches = new List<KeyValuePair<string, string>>();
                if (stock == null)
                {
                    foreach (var body in FlightGlobals.Bodies)
                    {
                        if (body != null && subject.IsFromBody(body))
                            matches.Add(new KeyValuePair<string, string>(body.name, body.bodyName));
                    }
                }
                return ArchiveVisibility.SubjectBody(stock, matches);
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError("ArchiveFilter subject", e);
                return null;
            }
        }

        private static void Remove(RDArchivesController controller, RDPlanetListItemContainer container, UIListItem item)
        {
            if (_children == null)
                _children = AccessTools.FieldRefAccess<RDPlanetListItemContainer, List<RDPlanetListItemContainer>>("children");
            // The parent shows, hides and destroys its children: it must not keep a destroyed one.
            if (container.parent != null) _children(container.parent).Remove(container);
            controller.planetList.RemoveItem(item, true);
        }

        private static void WarnNotInHierarchy(ArchiveView view)
        {
            foreach (var name in view.NotInHierarchy)
            {
                if (Warned.Add("body " + name))
                    Log.Warn($"Archive: {name} is not a body Skywatch knows; left as the game shows it.");
            }
        }

        private static void ThrowIfForced()
        {
#if DEBUG
            if (ForceFailure) throw new InvalidOperationException("Archive failure forced for testing");
#endif
        }

#if DEBUG
        /// <summary>DevWindow only (names hidden bodies): every body the archive iterates, with what it shows of it.</summary>
        public static void LogArchive()
        {
            var scenario = Scenario;
            if (scenario == null || PSystemManager.Instance == null || PSystemManager.Instance.systemPrefab == null)
            {
                Log.Info("[DEV] Archive: no game or system to read.");
                return;
            }

            var shown = new Dictionary<string, int>(StringComparer.Ordinal);
            var total = new Dictionary<string, int>(StringComparer.Ordinal);
            var notShown = new List<string>();
            if (ResearchAndDevelopment.Instance != null)
            {
                foreach (var subject in ResearchAndDevelopment.GetSubjects())
                {
                    var body = BodyOf(subject);
                    if (body == null)
                    {
                        notShown.Add($"unmapped {subject.id}");
                        continue;
                    }
                    total.TryGetValue(body, out var count);
                    total[body] = count + 1;
                    if (ArchiveVisibility.Judge(body, scenario.Ledger, scenario.Hierarchy, scenario.Mode, OptionsReader.Current()).Listed)
                    {
                        shown.TryGetValue(body, out var visible);
                        shown[body] = visible + 1;
                    }
                    else notShown.Add($"hidden {subject.id}");
                }
            }

            var pending = new Stack<PSystemBody>();
            pending.Push(PSystemManager.Instance.systemPrefab.rootBody);
            while (pending.Count > 0)
            {
                var prefab = pending.Pop();
                for (var i = prefab.children.Count - 1; i >= 0; i--) pending.Push(prefab.children[i]);
                var name = RowBodyName(prefab.celestialBody.bodyName);
                var judged = ArchiveVisibility.Judge(name, scenario.Ledger, scenario.Hierarchy, scenario.Mode, OptionsReader.Current());
                shown.TryGetValue(name, out var visibleCount);
                total.TryGetValue(name, out var allCount);
                Log.Info($"[DEV] Archive: {name} visible={DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, name)} " +
                         $"listed={(judged.Listed ? "y" : "n")} icon={(judged.RealIcon ? "real" : "neutral")} " +
                         $"subjects={visibleCount}/{allCount}");
            }
            foreach (var line in notShown) Log.Info("[DEV] Archive: " + line);
        }
#endif
    }
}
