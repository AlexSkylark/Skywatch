using System.Collections;
using System.IO;
using System.Linq;
using Skywatch.Building;
using Skywatch.Observatory;
using Skywatch.Patches;
using Skywatch.Visibility;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// With an assembly named ResearchBodies installed (a stub, tools/rbstub), Skywatch does nothing and leaves its
    /// saved data alone. The script prepares the save autotest-rbconflict from a save that has Skywatch data.
    /// </summary>
    internal static partial class Scenarios
    {
        public static IEnumerator ResearchBodiesConflict(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("main menu: the message");
            test.Check(Bootstrap.Disabled, "Skywatch is disabled");
            var dialogs = Object.FindObjectsOfType<PopupDialog>()
                .Count(d => d.dialogToDisplay != null && d.dialogToDisplay.name == "SkywatchDisabled");
            test.Check(dialogs == 1, "the dialog is shown once: " + dialogs);
            yield return test.Screenshot("main-menu");
            test.Check(!PatchRegistry.Targets.Any(PatchRegistry.IsInstalled), "no Skywatch patch is installed");

            test.Begin("a game with Skywatch data loads and saves with it unchanged");
            var path = Path.Combine(KSPUtil.ApplicationRootPath, "saves/autotest-rbconflict/persistent.sfs");
            var before = SkywatchData(path);
            if (!test.Check(before != null, "the save has Skywatch data")) yield break;
            yield return KspGame.Load("autotest-rbconflict");
            yield return Pause(5f);
            test.Check(Mod == null, "no Skywatch scenario runs");
            test.Check(VisibilityController.Instance == null && ObservatoryWindow.Instance == null &&
                       BuildingController.Instance == null, "no visibility, window or building");
            test.Check(Object.FindObjectsOfType<SpaceCenterBuilding>().All(b => b.facilityName != "SkywatchObservatory"),
                "no Observatory at the KSC");
            yield return test.Screenshot("space-center");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            // Bodies this save has as Unknown, which Skywatch would hide.
            foreach (var name in new[] { "Duna", "Eve" })
            {
                test.Check(before.Contains(name + " = Unknown") &&
                           Body(name).scaledBody.GetComponentsInChildren<Renderer>().Any(r => r.enabled),
                    name + " is Unknown in the save and drawn");
            }
            yield return test.Screenshot("tracking-station");
            KspGame.Save();
            var after = SkywatchData(path);
            test.Check(after != null && after == before, "the Skywatch data is as it was");
            test.Note("| " + before.Replace("\r", "").Replace("\n", " ").Substring(0, System.Math.Min(160, before.Length / 2)));
        }

        /// <summary>The saved Skywatch scenario without its list of scenes, as text.</summary>
        private static string SkywatchData(string path)
        {
            var game = ConfigNode.Load(path)?.GetNode("GAME");
            var node = game?.GetNodes("SCENARIO").FirstOrDefault(n => n.GetValue("name") == "SkywatchScenario");
            if (node == null) return null;
            node.RemoveValue("scene");
            return node.ToString();
        }
    }
}
