#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>Every body the game reports has an entry in the discovery ledger (planet packs included).</summary>
    internal sealed class LedgerCoversAllBodiesTest : ISelfTest
    {
        public string Id => "ledger-covers-all-bodies";

        public bool CanRun(GameScenes scene) =>
            HighLogic.CurrentGame != null && SkywatchScenario.Instance != null && FlightGlobals.Bodies != null;

        public SelfTestResult Run()
        {
            var names = new List<string>();
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null) names.Add(body.bodyName);
            }

            var missing = LedgerCoverage.MissingBodies(SkywatchScenario.Instance.Ledger, names);
            return SelfTestResult.FailIfAny(Id, "not in ledger", missing);
        }
    }
}
#endif
