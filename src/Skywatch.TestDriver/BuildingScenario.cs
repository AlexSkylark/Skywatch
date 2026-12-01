using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KSP.UI.Screens;
using Skywatch.Building;
using Skywatch.Core.Levels;
using Skywatch.Observatory;
using Skywatch.Patches;
using TMPro;
using Upgradeables;
using UnityEngine;
using UnityEngine.UI;

namespace Skywatch.TestDriver
{
    /// <summary>The KSC Observatory building and buying levels (docs/specs/v0.1-ksc-building.md).</summary>
    internal static partial class Scenarios
    {
        private const string BuildingCareer = "autotest-building-career";

        public static IEnumerator Building(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return BuildingPlaced(test);
            yield return BuildingOverlap(test);
            yield return BuildingClicks(test);
            yield return BuyFromMenu(test);
            yield return BuyFromWindow(test);
            yield return NotEnough(test);
            yield return ActivityDuringPurchase(test);
            yield return BuildingPersistence(test);
            yield return BuildingScienceMode(test);
            yield return BuildingSandbox(test);
            yield return BuildingFallback(test);
            yield return BuildingInFlight(test);
            yield return BuildingOldSaves(test);
        }

        private static BuildingController Controller => BuildingController.Instance;

        private static IEnumerator AwaitBuilding()
        {
            yield return Until(() => BuildingStatus.Availability != BuildingAvailability.Pending, 30f);
            yield return Pause(1f);
        }

        private static IEnumerator SetLevel(int level)
        {
            Observatory.Level = level;
            yield return Pause(1f);
        }

        private static void CheckBuilding(TestContext test, int level)
        {
            var controller = Controller;
            if (!test.Check(controller != null && controller.Model != null, "the building has a model")) return;
            test.Check(controller.ModelLevel == level, $"model of level {controller.ModelLevel}, expected {level}");
        }

        private static IEnumerator BuildingPlaced(TestContext test)
        {
            test.Begin("new career: the building stands at the KSC");
            yield return KspGame.NewGame(BuildingCareer, Game.Modes.CAREER);
            yield return AwaitBuilding();
            test.Check(BuildingStatus.Availability == BuildingAvailability.Available, "the building is available");
            CheckBuilding(test, 1);
            if (Controller == null || Controller.Model == null) yield break;
            test.Note("| model source: " + Controller.ModelSource);
            test.Check(Controller.ModelSource == "R&D dome", "the placeholder is the R&D dome");
            test.Check(ObservatoryWindow.Instance.Button == null, "no toolbar button in the Space Center");
            test.Check(PatchRegistry.Targets.All(PatchRegistry.IsInstalled), "every patch is installed");
            test.Check(PSystemSetup.Instance.SpaceCenterFacilities.All(f => f.name != ObservatoryBuilding.FacilityName),
                "no temporary facility entry left");
            LogModel(test);
            RunSelfTests();
#if DEBUG
            Controller.LogPlacement();
#endif
            yield return ViewBuilding(test, "level-1", 90f, 45f);
        }

        private static void LogModel(TestContext test)
        {
            var root = Controller.Root.transform;
            Bounds bounds;
            if (ObservatoryModels.TryBounds(Controller.Model, root, out bounds))
                test.Note($"| model size {bounds.size.x:0.0} x {bounds.size.y:0.0} x {bounds.size.z:0.0} m, base {bounds.min.y:0.00}");
            var colliders = Controller.Model.GetComponentsInChildren<Collider>();
            test.Note("| colliders: " + string.Join(", ", colliders.Select(c => c.name + " (layer " + c.gameObject.layer + ", " + c.GetType().Name + ")").ToArray()));
            test.Check(colliders.Length > 0, "the model can be clicked and collided with");
            test.Check(Controller.Model.GetComponentsInChildren<DestructibleBuilding>(true).Length == 0, "nothing destructible");
            var body = FlightGlobals.GetHomeBody();
            var position = root.position;
            var above = body.GetAltitude(position) -
                        body.TerrainAltitude(body.GetLatitude(position), body.GetLongitude(position), true);
            test.Check(Math.Abs(above) < 0.5, $"on the ground: {above:0.00} m above the terrain");
        }

        /// <summary>Takes the Space Center camera over for one screenshot of the building.</summary>
        private static IEnumerator ViewBuilding(TestContext test, string name, float distance, float height)
        {
            var camera = Camera.main;
            if (Controller == null || Controller.Root == null || camera == null) yield break;
            var behaviours = camera.GetComponentsInParent<MonoBehaviour>().Where(b => b.enabled &&
                (b.GetType().Name.StartsWith("SpaceCenterCamera", StringComparison.Ordinal) ||
                 b is FlightCamera)).ToList();
            foreach (var behaviour in behaviours) behaviour.enabled = false;
            var root = Controller.Root.transform;
            camera.transform.position = root.position + root.forward * -distance + root.up * height;
            camera.transform.rotation = Quaternion.LookRotation(root.position + root.up * 8f - camera.transform.position, root.up);
            yield return Pause(1f);
            yield return test.Screenshot(name);
            foreach (var behaviour in behaviours) behaviour.enabled = true;
        }

        private static IEnumerator BuildingOverlap(TestContext test)
        {
            test.Begin("no stock building overlaps it, at any of their levels or of its own");
            var stock = UnityEngine.Object.FindObjectsOfType<UpgradeableFacility>();
            test.Note($"| {stock.Length} upgradeable stock facilities");
            for (var stockLevel = 0; stockLevel < 3; stockLevel++)
            {
                foreach (var facility in stock)
                    facility.SetLevel(Math.Min(stockLevel, facility.MaxLevel));
                yield return Pause(4f);
                for (var level = 1; level <= 3; level++)
                {
                    yield return SetLevel(level);
                    var hits = Overlaps();
                    test.Check(hits.Count == 0, $"stock level {stockLevel + 1}, Observatory level {level}: " +
                                                (hits.Count == 0 ? "clear" : string.Join(", ", hits.Take(8).ToArray())));
                }
                yield return ViewBuilding(test, "stock-level-" + (stockLevel + 1), 220f, 110f);
            }
            for (var level = 1; level <= 3; level++)
            {
                yield return SetLevel(level);
                yield return ViewBuilding(test, "observatory-level-" + level, 70f, 30f);
            }
            yield return SetLevel(1);
        }

        /// <summary>Meshes of stock buildings that intersect the model's box, ignoring flat ground pieces.</summary>
        private static List<string> Overlaps()
        {
            var found = new List<string>();
            if (Controller == null || Controller.Model == null) return found;
            var root = Controller.Root.transform;
            Bounds own;
            if (!ObservatoryModels.TryBounds(Controller.Model, root, out own)) return found;
            foreach (var building in UnityEngine.Object.FindObjectsOfType<SpaceCenterBuilding>())
            {
                if (building is ObservatoryBuilding) continue;
                var facility = PSystemSetup.Instance.GetSpaceCenterFacility(building.facilityName);
                if (facility == null || facility.facilityTransform == null) continue;
                foreach (var filter in facility.facilityTransform.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    Bounds other;
                    if (renderer == null || !renderer.enabled || !MeshBounds(filter, root, out other)) continue;
                    if (other.max.y < 1.5f) continue; // roads, aprons and grass
                    // A mesh of the whole facility can surround the spot without touching it: look at its triangles.
                    if (own.Intersects(other) && AnyVertexInside(filter, root, own))
                        found.Add(building.facilityName + "/" + filter.name);
                }
            }
            return found.Distinct().ToList();
        }

        private static bool MeshBounds(MeshFilter filter, Transform space, out Bounds bounds)
        {
            bounds = new Bounds();
            var mesh = filter.sharedMesh;
            if (mesh == null) return false;
            var matrix = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (var corner = 0; corner < 8; corner++)
            {
                var point = matrix.MultiplyPoint3x4(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents,
                    new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                if (corner == 0) bounds = new Bounds(point, Vector3.zero);
                else bounds.Encapsulate(point);
            }
            return true;
        }

        private static bool AnyVertexInside(MeshFilter filter, Transform space, Bounds box)
        {
            var mesh = filter.sharedMesh;
            if (!mesh.isReadable) return true;
            var matrix = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            foreach (var vertex in mesh.vertices)
            {
                var point = matrix.MultiplyPoint3x4(vertex);
                if (point.y > 1.5f && box.Contains(point)) return true;
            }
            return false;
        }

        private static IEnumerator BuildingClicks(TestContext test)
        {
            test.Begin("a click opens the window");
            var building = Controller != null ? Controller.Building : null;
            if (!test.Check(building != null && building.Ready, "the building is ready")) yield break;
            building.OnLeftClick();
            yield return Pause(1.5f);
            test.Check(ObservatoryWindow.Instance.IsOpen, "the window is open");
            building.OnLeftClick();
            yield return Pause(0.5f);
            test.Check(ObservatoryWindow.Instance.IsOpen, "a second click leaves it open");
            yield return test.Screenshot("window-from-building");
            CloseWindow();
        }

        private static KSCFacilityContextMenu Menu => UnityEngine.Object.FindObjectOfType<KSCFacilityContextMenu>();

        private static IEnumerator OpenMenu(TestContext test, SpaceCenterBuilding building)
        {
            building.OnRightClick();
            yield return Pause(1.5f);
            test.Check(Menu != null, "the facility menu is open");
        }

        private static Button MenuUpgradeButton(KSCFacilityContextMenu menu) => (Button)typeof(KSCFacilityContextMenu)
            .GetField("UpgradeButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .GetValue(menu);

        private static string ButtonText(Button button)
        {
            var text = button.GetComponentInChildren<TextMeshProUGUI>(true);
            return text != null ? text.text.Replace("\n", " / ") : "";
        }

        private static IEnumerator CloseMenu()
        {
            if (Menu != null) Menu.Dismiss(KSCFacilityContextMenu.DismissAction.None);
            yield return Pause(0.5f);
        }

        /// <summary>The confirmation dialog's button with this text.</summary>
        private static bool PressDialog(string label)
        {
            foreach (var dialog in UnityEngine.Object.FindObjectsOfType<PopupDialog>())
            {
                foreach (var button in dialog.GetComponentsInChildren<Button>())
                {
                    if (ButtonText(button) != label) continue;
                    button.onClick.Invoke();
                    return true;
                }
            }
            return false;
        }

        private static IEnumerator BuyFromMenu(TestContext test)
        {
            test.Begin("buying from the stock menu");
            Funding.Instance.AddFunds(500000 - Funds, TransactionReasons.Cheating);
            var building = Controller.Building;
            yield return OpenMenu(test, building);
            var menu = Menu;
            if (menu == null) yield break;
            var upgrade = MenuUpgradeButton(menu);
            test.Note("| menu: " + menu.levelFieldText.text + " / " + menu.levelStatsText.text.Replace("\n", " / "));
            test.Note("| button: " + ButtonText(upgrade));
            test.Check(menu.levelStatsText.text.Contains("Reach: magnitude 1"), "current level's stats");
            test.Check(upgrade.interactable && ButtonText(upgrade).Contains("75,000 funds"), "upgrade offered at 75,000 funds");
            yield return test.Screenshot("menu");
            menu.PreviewNextLevel(true);
            yield return Pause(0.5f);
            test.Check(menu.levelStatsText.text.Contains("Reach: magnitude 4.5") &&
                       menu.levelStatsText.text.Contains("Observation speed: 150%"), "hover shows what level 2 changes");
            yield return test.Screenshot("menu-preview");
            menu.PreviewNextLevel(false);
            test.Check(menu.levelStatsText.text.Contains("Reach: magnitude 1"), "and the current stats again");

            var funds = Funds;
            menu.Dismiss(KSCFacilityContextMenu.DismissAction.Upgrade);
            yield return Pause(1f);
            test.Check(LevelUpgrade.Confirming, "a confirmation is asked");
            yield return test.Screenshot("confirm");
            test.Check(PressDialog("Cancel"), "Cancel pressed");
            yield return Pause(1f);
            test.Check(Observatory.Level == 1 && Near(Funds, funds) && !LevelUpgrade.Confirming, "cancel changes nothing");

            yield return OpenMenu(test, building);
            Menu.Dismiss(KSCFacilityContextMenu.DismissAction.Upgrade);
            yield return Pause(1f);
            test.Check(PressDialog("Upgrade"), "Upgrade pressed");
            yield return Pause(1.5f);
            test.Check(Near(funds - Funds, 75000), $"75,000 funds charged: {funds - Funds:0}");
            test.Check(Observatory.Level == 2, "level 2");
            test.Check(Near(KscObservatory.Current().Capability.Reach, 4.5), "reach 4.5");
            CheckBuilding(test, 2);
            test.Check(InputLockManager.GetControlLock("SkywatchUpgradeConfirm") == ControlTypes.None, "no lock left");
            RunSelfTests();
        }

        private static IEnumerator BuyFromWindow(TestContext test)
        {
            test.Begin("buying from the window in the Tracking Station");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            Funding.Instance.AddFunds(500000 - Funds, TransactionReasons.Cheating);
            yield return OpenWindow(test, false, false);
            var window = ObservatoryWindow.Instance;
            test.Check(window.UpgradeLabel == "Upgrade to level 3" && window.UpgradeReason == null,
                $"button: {window.UpgradeLabel} {window.UpgradeReason}");
            yield return test.Screenshot("window-upgrade");
            var funds = Funds;
            LevelUpgrade.Request();
            yield return Pause(1f);
            yield return test.Screenshot("window-confirm");
            test.Check(PressDialog("Upgrade"), "Upgrade pressed");
            yield return Pause(1.5f);
            test.Check(Near(funds - Funds, 300000) && Observatory.Level == 3, $"level 3 for {funds - Funds:0} funds");
            test.Check(window.UpgradeLabel == null && window.UpgradeReason == "The Observatory is at its highest level.",
                "the window says it is the highest level: " + window.UpgradeReason);
            test.Check(LevelUpgrade.Current().Block == PurchaseBlock.HighestLevel, "decision: highest level");
            yield return test.Screenshot("window-highest");
            RunSelfTests();
            CloseWindow();
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            yield return AwaitBuilding();
            CheckBuilding(test, 3);
            yield return OpenMenu(test, Controller.Building);
            var upgrade = MenuUpgradeButton(Menu);
            test.Check(!upgrade.interactable && ButtonText(upgrade) == "The Observatory is at its highest level.",
                "menu: " + ButtonText(upgrade));
            yield return test.Screenshot("menu-highest");
            yield return CloseMenu();
        }

        private static IEnumerator NotEnough(TestContext test)
        {
            test.Begin("not enough funds");
            yield return SetLevel(1);
            Funding.Instance.AddFunds(10 - Funds, TransactionReasons.Cheating);
            var decision = LevelUpgrade.Current();
            test.Check(decision.Block == PurchaseBlock.NotEnoughFunds, "decision: " + decision.Block);
            yield return OpenMenu(test, Controller.Building);
            var upgrade = MenuUpgradeButton(Menu);
            test.Check(!upgrade.interactable && ButtonText(upgrade).Contains("Not enough funds."), "menu: " + ButtonText(upgrade));
            yield return test.Screenshot("menu-not-enough");
            yield return CloseMenu();
            Controller.Building.OnLeftClick();
            yield return Pause(1.5f);
            test.Check(ObservatoryWindow.Instance.UpgradeReason == "Not enough funds.", "window: " + ObservatoryWindow.Instance.UpgradeReason);
            yield return test.Screenshot("window-not-enough");
            LevelUpgrade.Request();
            yield return Pause(0.5f);
            test.Check(!LevelUpgrade.Confirming && Observatory.Level == 1 && Near(Funds, 10), "no dialog, no charge");
            CloseWindow();
        }

        private static IEnumerator ActivityDuringPurchase(TestContext test)
        {
            test.Begin("a survey running during a purchase keeps its level");
            Funding.Instance.AddFunds(500000 - Funds, TransactionReasons.Cheating);
            ActivityController.Instance.StartSurvey();
            test.Check(Running != null, "survey started at level 1");
            LevelUpgrade.Request();
            yield return Pause(1f);
            test.Check(PressDialog("Upgrade"), "Upgrade pressed");
            yield return Pause(1f);
            test.Check(Observatory.Level == 2, "level 2");
            yield return FinishNow(test, 1);
            test.Check(Near(Observatory.Log[0].Reach, 1), "the report used reach " + Observatory.Log[0].Reach);
        }

        private static IEnumerator BuildingPersistence(TestContext test)
        {
            test.Begin("save, quickload and scene changes");
            KspGame.Save("quicksave");
            Observatory.Level = 3;
            yield return KspGame.Load(BuildingCareer, "quicksave");
            yield return AwaitBuilding();
            test.Check(Observatory.Level == 2, "level 2 loaded");
            CheckBuilding(test, 2);
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            RunSelfTests();
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            yield return AwaitBuilding();
            CheckBuilding(test, 2);
            RunSelfTests();
            KspGame.Save();
            var save = File.ReadAllText(Path.Combine(KSPUtil.ApplicationRootPath, "saves/" + BuildingCareer + "/persistent.sfs"));
            test.Check(!save.Contains(ObservatoryBuilding.FacilityName), "the game saves nothing about the building itself");
            test.Check(save.Contains("level = 2"), "Skywatch's level is saved");
        }

        private static IEnumerator BuildingScienceMode(TestContext test)
        {
            test.Begin("science mode: bought with science");
            yield return KspGame.NewGame("autotest-building-science", Game.Modes.SCIENCE_SANDBOX);
            yield return AwaitBuilding();
            CheckBuilding(test, 1);
            ResearchAndDevelopment.Instance.AddScience(150, TransactionReasons.Cheating);
            yield return OpenMenu(test, Controller.Building);
            var upgrade = MenuUpgradeButton(Menu);
            test.Check(upgrade.gameObject.activeSelf && upgrade.interactable && ButtonText(upgrade).Contains("100 science"),
                "menu: " + ButtonText(upgrade));
            yield return test.Screenshot("menu-science");
            var science = Science;
            Menu.Dismiss(KSCFacilityContextMenu.DismissAction.Upgrade);
            yield return Pause(1f);
            test.Check(PressDialog("Upgrade"), "Upgrade pressed");
            yield return Pause(1.5f);
            test.Check(Near(science - Science, 100) && Observatory.Level == 2, $"level 2 for {science - Science:0} science");
            CheckBuilding(test, 2);

            var other = UnityEngine.Object.FindObjectsOfType<SpaceCenterBuilding>()
                .First(b => b.facilityName == "TrackingStation");
            yield return OpenMenu(test, other);
            var stockUpgrade = MenuUpgradeButton(Menu);
            test.Check(!stockUpgrade.interactable, "another building's menu is stock: " + ButtonText(stockUpgrade));
            yield return CloseMenu();
        }

        private static IEnumerator BuildingSandbox(TestContext test)
        {
            test.Begin("sandbox: highest level, nothing to buy");
            yield return KspGame.NewGame("autotest-building-sandbox", Game.Modes.SANDBOX);
            yield return AwaitBuilding();
            CheckBuilding(test, 3);
            test.Check(LevelUpgrade.Current().Block == PurchaseBlock.DiscoveryOff, "decision: discovery off");
            yield return OpenMenu(test, Controller.Building);
            test.Check(!MenuUpgradeButton(Menu).gameObject.activeSelf, "no upgrade button in the menu");
            yield return test.Screenshot("menu-sandbox");
            yield return CloseMenu();
            Controller.Building.OnLeftClick();
            yield return Pause(1.5f);
            test.Check(ObservatoryWindow.Instance.IsOpen && ObservatoryWindow.Instance.UpgradeLabel == null,
                "the window opens without an upgrade button");
            yield return test.Screenshot("window-sandbox");
            CloseWindow();
            RunSelfTests();
        }

        private static IEnumerator BuildingFallback(TestContext test)
        {
            // The career game again: the steps from here to the flight expect it.
            yield return KspGame.Load(BuildingCareer);
#if DEBUG
            test.Begin("building failure: the toolbar button takes its place");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            BuildingController.FailNextSpaceCenter = true;
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            yield return AwaitBuilding();
            test.Check(BuildingStatus.Availability == BuildingAvailability.Unavailable, "reported unavailable");
            test.Check(Controller.Root == null, "no building");
            test.Check(ObservatoryWindow.Instance.Button != null, "the toolbar button is there");
            RunSelfTests();
            yield return OpenWindow(test, false, false);
            test.Check(ObservatoryWindow.Instance.IsOpen, "the window opens");
            yield return test.Screenshot("fallback");
            CloseWindow();
#endif
            test.Begin("toolbarButton = always: both");
            var setting = typeof(Core.Settings.SkywatchSettings).GetProperty("ToolbarButton");
            setting.SetValue(SettingsLoader.Current, ToolbarButtonMode.Always, null);
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
            yield return AwaitBuilding();
            test.Check(BuildingStatus.Availability == BuildingAvailability.Available &&
                       ObservatoryWindow.Instance.Button != null, "building and button present");
            RunSelfTests();
            setting.SetValue(SettingsLoader.Current, ToolbarButtonMode.Auto, null);
            yield return Pause(1f);
            test.Check(ObservatoryWindow.Instance.Button == null, "back to auto: no button");
        }

        private static IEnumerator BuildingInFlight(TestContext test)
        {
            test.Begin("flight: visible at its level, not clickable");
            yield return KspGame.Launch("Ships/VAB/Jumping Flea.craft");
            yield return Until(() => FlightGlobals.ready && FlightGlobals.ActiveVessel != null, 60f);
            yield return Pause(6f);
            CheckBuilding(test, 2);
            test.Check(Controller != null && Controller.Building == null, "no click handler");
            test.Check(Controller != null && Controller.Root != null && Controller.Root.activeInHierarchy, "shown");
            RunSelfTests();
            yield return test.Screenshot("flight-pad");
            yield return ViewBuilding(test, "flight-building", 120f, 40f);
        }

        private static IEnumerator BuildingOldSaves(TestContext test)
        {
            test.Begin("older saves and ResearchBodies' facility entry");
            yield return KspGame.NewGame("autotest-building-old", Game.Modes.CAREER);
            yield return KspGame.RewriteSkywatchData(scenario => scenario.GetNode("OBSERVATORY").SetValue("level", "2"));
            yield return AwaitBuilding();
            CheckBuilding(test, 2);
            yield return KspGame.RewriteScenario("ScenarioUpgradeableFacilities", node =>
                node.AddNode("SpaceCenter/Observatory").AddValue("lvl", "1"));
            yield return KspGame.RewriteSkywatchData(scenario => scenario.GetNode("OBSERVATORY").SetValue("level", "1"));
            yield return AwaitBuilding();
            test.Check(Observatory.Level == 1, "level 1");
            CheckBuilding(test, 1);
            RunSelfTests();
        }
    }
}
