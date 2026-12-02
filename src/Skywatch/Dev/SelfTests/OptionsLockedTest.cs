#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Outside the main menu the options chosen when the game is created (discovery, the home star's planets) are not
    /// interactible in the difficulty dialog; the others are, unless discovery is off. Reads the node as the dialog does.
    /// </summary>
    internal sealed class OptionsLockedTest : ISelfTest
    {
        public string Id => "options-locked";

        public bool CanRun(GameScenes scene) =>
            scene != GameScenes.MAINMENU && HighLogic.CurrentGame != null && SkywatchScenario.Instance != null &&
            (SkywatchScenario.Instance.Mode == GameModeKind.Career || SkywatchScenario.Instance.Mode == GameModeKind.Science);

        public SelfTestResult Run()
        {
            var parameters = HighLogic.CurrentGame.Parameters;
            var node = parameters.CustomParams<SkywatchParams>();
            if (node == null) return SelfTestResult.Fail(Id, "the game has no Skywatch options node");

            var problems = new List<string>();
            var type = typeof(SkywatchParams);
            foreach (var name in new[] { nameof(SkywatchParams.discovery), nameof(SkywatchParams.homeStarPlanets) })
            {
                if (node.Interactible(type.GetField(name), parameters)) problems.Add(name + " can be changed");
            }
            if (node.discovery)
            {
                foreach (var name in new[] { nameof(SkywatchParams.filterContracts) })
                {
                    if (!node.Interactible(type.GetField(name), parameters)) problems.Add(name + " is locked");
                }
                foreach (var name in new[] { nameof(SkywatchParams.rewards), nameof(SkywatchParams.prices) })
                {
                    if (!node.Interactible(type.GetProperty(name), parameters)) problems.Add(name + " is locked");
                }
            }
            return SelfTestResult.FailIfAny(Id, "wrong lock", problems);
        }
    }
}
#endif
