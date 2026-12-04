#if DEBUG
using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.UI.Screens;
using Skywatch.Archive;
using Skywatch.Core.Catalog;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using UnityEngine;
using Skywatch.PerSave;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// The open science archive, as built: every body row is a body the player knows, every such body has a row, and every
    /// result it holds belongs to a listed body (or to none). Reads the screen, so it catches a patch that is installed but
    /// does not run. The filters and counts of the screen are made from the same results. Skipped when the archive is not
    /// open, the mode has no discovery, or the patches are forced to fail.
    /// </summary>
    internal sealed class ArchiveListsVisibleBodiesTest : ISelfTest
    {
        private static AccessTools.FieldRef<RDArchivesController, List<RDArchivesController.ReportData>> _results;

        public string Id => "archive-lists-visible-bodies";

        public bool CanRun(GameScenes scene) =>
            scene == GameScenes.SPACECENTER && SkywatchScenario.Instance != null &&
            DiscoveryDefaults.HidesBodies(SkywatchScenario.Instance.Mode, OptionsReader.Current());

        /// <summary>The open archive once it has built its rows; null otherwise.</summary>
        public static RDArchivesController Built()
        {
            var controller = UnityEngine.Object.FindObjectOfType<RDArchivesController>();
            if (controller == null || controller.planetList == null) return null;
            return controller.planetList.GetUiListItems().Count > 0 ? controller : null;
        }

        public SelfTestResult Run()
        {
            var controller = Built();
            if (controller == null || ArchiveFilter.ForceFailure) return null;
            var scenario = SkywatchScenario.Instance;
            var offenders = new List<string>();

            var rows = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in controller.planetList.GetUiListItems())
            {
                var row = item != null ? item.GetComponent<RDPlanetListItemContainer>() : null;
                if (row == null) continue;
                var name = ArchiveFilter.RowBodyName(row.name);
                rows.Add(name);
                if (!Listed(scenario, name)) offenders.Add("row of a hidden body: " + name);
            }

            // A planet pack mod can leave bodies out of the archive on its own: presence is only checked without it.
            if (!HasPlanetPackMod())
            {
                var pending = new Stack<PSystemBody>();
                pending.Push(PSystemManager.Instance.systemPrefab.rootBody);
                while (pending.Count > 0)
                {
                    var prefab = pending.Pop();
                    foreach (var child in prefab.children) pending.Push(child);
                    var name = ArchiveFilter.RowBodyName(prefab.celestialBody.bodyName);
                    if (scenario.Seen.RealHierarchy.Contains(name) && Listed(scenario, name) && !rows.Contains(name))
                        offenders.Add("no row for " + name);
                }
            }

            if (_results == null)
                _results = AccessTools.FieldRefAccess<RDArchivesController, List<RDArchivesController.ReportData>>("reportListData");
            foreach (var result in _results(controller))
            {
                var subject = ResearchAndDevelopment.GetSubjectByID(result.id);
                var body = subject != null ? ArchiveFilter.BodyOf(subject) : null;
                if (body != null && !Listed(scenario, body)) offenders.Add("result of a hidden body: " + result.id);
            }

            return SelfTestResult.FailIfAny(Id, "the archive shows", offenders);
        }

        private static bool Listed(SkywatchScenario scenario, string body) =>
            ArchiveVisibility.Judge(body, scenario.Ledger, scenario.Seen, scenario.Mode, OptionsReader.Current()).Listed;

        private static bool HasPlanetPackMod()
        {
            foreach (var loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded != null && loaded.assembly != null && loaded.assembly.GetName().Name == "Kopernicus") return true;
            }
            return false;
        }
    }
}
#endif
