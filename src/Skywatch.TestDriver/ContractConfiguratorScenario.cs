using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Contracts;
using Skywatch.ContractFiltering;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Real Contract Configurator contracts against the filter, in an install that has it and some contract packs. The
    /// mod is not referenced: its generator is reached by reflection and the results are offered as the game does.
    /// </summary>
    internal static partial class Scenarios
    {
        private const string Configured = "ConfiguredContract";

        private static List<Contract> Visible() => ContractFilterController.Held(System_)
            .Where(c => c.ContractState == Contract.State.Offered).ToList();

        private static List<Contract> OwnOffers() => ContractConfiguratorOffers.Held()
            .Where(c => c.ContractState == Contract.State.Offered).ToList();

        private static void ListOwn(TestContext test)
        {
            foreach (var contract in OwnOffers())
                test.Note($"| {(PassesRule(contract) ? "known " : "HIDDEN")} {contract.Title}");
        }

        public static IEnumerator ContractConfigurator(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("contract configurator: its own offers stay on known bodies");
            yield return KspGame.NewGame("autotest-cc-career", Game.Modes.CAREER);
            test.Check(ContractSystem.ContractTypes.Any(t => t.Name == Configured), "Contract Configurator is installed");
            Funding.Instance.AddFunds(2000000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(600, TransactionReasons.Cheating);
            ResearchAndDevelopment.Instance.CheatTechnology();
            ProgressTracking.Instance.CheatProgression();
            var reputation = Reputation_;
            var finished = System_.ContractsFinished.Count;
            KspGame.Save();
            yield return KspGame.Load("autotest-cc-career");
            yield return new WaitForSecondsRealtime(60f);
            var hidden = FlightGlobals.Bodies.Select(b => b.bodyName)
                .Where(n => DiscoveryVisibility.VisibleState(Mod.Ledger, Mod.Hierarchy, n) < DiscoveryState.Characterized)
                .ToList();
            ListOwn(test);
            test.Note($"| {OwnOffers().Count} offers of Contract Configurator, {Filter.Removed} removed in this scene");
            test.Check(OwnOffers().Count > 0, "it offers contracts of its own");
            test.Check(Filter.Removed > 0, "offers about hidden bodies are removed: " + Filter.Removed);
            var leaking = Visible().Where(c => hidden.Any(h => Mentions(c, h))).Select(c => c.Title).ToArray();
            test.Check(leaking.Length == 0, "no offer names a hidden body " + string.Join(" / ", leaking));
            test.Check(Near(Reputation_, reputation) && System_.ContractsFinished.Count == finished,
                "no reputation change, nothing in the finished contracts");
            yield return MissionControlShot(test, "mission-control-configurator");

            test.Begin("contract configurator: every body known, then one hidden again");
            foreach (var name in Mod.Ledger.BodyNames.ToList()) Mod.Ledger.ForceSet(name, DiscoveryState.Characterized);
            var removed = Filter.Removed;
            Contract about = null;
            var until = Time.realtimeSinceStartup + 240f;
            while (about == null && Time.realtimeSinceStartup < until)
            {
                about = OwnOffers().FirstOrDefault(c => hidden.Any(h => Mentions(c, h)));
                yield return new WaitForSecondsRealtime(1f);
            }
            ListOwn(test);
            test.Check(Filter.Removed == removed, "with every body known none is removed");
            if (!test.Check(about != null, "an offer about a body a new game hides")) yield break;
            var body = hidden.First(h => Mentions(about, h));
            var title = about.Title;
            Mod.Ledger.ForceSet(body, DiscoveryState.Unknown);
            yield return new WaitForSecondsRealtime(3f);
            test.Check(!ContractConfiguratorOffers.Held().Contains(about), $"'{title}' removed when {body} is hidden");
            test.Check(!Visible().Any(c => Mentions(c, body)), "no offer names " + body);
            yield return new WaitForSecondsRealtime(90f);
            test.Check(!Visible().Any(c => Mentions(c, body)), "90 seconds later, still none");
            test.Note($"| removed in all: {Filter.Removed}");
            RunSelfTests();
        }
    }
}
