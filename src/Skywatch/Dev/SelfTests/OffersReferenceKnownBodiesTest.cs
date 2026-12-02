#if DEBUG
using System.Collections.Generic;
using Contracts;
using Skywatch.ContractFiltering;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Filtering;
using Skywatch.Observatory;
using Skywatch.PerSave;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// No offer in Mission Control references a hidden body, by field or text (Core's rule). Accepted contracts are not
    /// checked. Skipped without a contract system, in modes without discovery or with the filter off.
    /// </summary>
    internal sealed class OffersReferenceKnownBodiesTest : ISelfTest
    {
        public string Id => "offers-reference-known-bodies";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && SkywatchScenario.Instance.LedgerReady;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var system = ContractSystem.Instance;
            if (system == null || !ContractFilterRule.IsActive(scenario.Mode, OptionsReader.Current()))
                return null;

            var bodies = ContractFilterController.Bodies();
            var offenders = new List<string>();
            foreach (var contract in ContractFilterController.Held(system))
            {
                if (contract == null || contract.ContractState != Contract.State.Offered) continue;
                var decision = ContractFilterController.Judge(scenario, contract, ContractStage.Offered, bodies);
                if (decision != null && decision.Remove)
                    offenders.Add($"{contract.GetType().Name} ({decision.Hidden.BodyName})");
            }
            return SelfTestResult.FailIfAny(Id, "offers about hidden bodies", offenders);
        }
    }
}
#endif
