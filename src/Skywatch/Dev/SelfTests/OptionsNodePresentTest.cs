#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// The options exist in every game scene of Career and Science and hold valid values: the game created the node
    /// (defaults when the save had none) and both factors are on their 25% steps. Skipped in other modes, which ignore
    /// the options.
    /// </summary>
    internal sealed class OptionsNodePresentTest : ISelfTest
    {
        public string Id => "options-node-present";

        public bool CanRun(GameScenes scene) =>
            HighLogic.CurrentGame != null && SkywatchScenario.Instance != null &&
            (SkywatchScenario.Instance.Mode == GameModeKind.Career || SkywatchScenario.Instance.Mode == GameModeKind.Science);

        public SelfTestResult Run()
        {
            var node = HighLogic.CurrentGame.Parameters.CustomParams<SkywatchParams>();
            if (node == null) return SelfTestResult.Fail(Id, "the game has no Skywatch options node");
            var problems = new List<string>();
            if (!GameOptions.IsValidFactor(node.rewards)) problems.Add("rewards " + node.rewards);
            if (!GameOptions.IsValidFactor(node.prices)) problems.Add("prices " + node.prices);
            return SelfTestResult.FailIfAny(Id, "invalid values", problems);
        }
    }
}
#endif
