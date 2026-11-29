using System.Collections;
using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Leaves a save ready for the manual checks of the contract filter: the home moon studied (its report in the
    /// Observatory log) and a few offers about it in Mission Control.
    /// </summary>
    internal static partial class Scenarios
    {
        private const string ManualFolder = "autotest-manual-contracts";

        public static IEnumerator ContractsManualSave(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("prepare the save " + ManualFolder);
            yield return KspGame.NewGame(ManualFolder, Game.Modes.CAREER);
            Funding.Instance.AddFunds(500000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(300, TransactionReasons.Cheating);
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Surveyed);
            yield return null;
            ActivityController.Instance.StartOnBody(Moon, BodyAction.Study);
            yield return FinishNow(test, 1);
            test.Check(Mod.Ledger.Get(Moon) == DiscoveryState.Characterized, Moon + " studied");

            ProgressTracking.Instance.CheatEarlyProgression();
            var tree = ProgressTracking.Instance.GetBodyTree(Moon);
            tree.flyBy.CheatComplete();
            tree.orbit.CheatComplete();
            ClearOffers();
            var types = new HashSet<string>();
            for (var i = 0; i < 3; i++)
            {
                var contract = OfferAboutMoon(test, types);
                if (contract != null) types.Add(contract.GetType().Name);
            }
            // A few offers about other places, to select after the removal.
            var seed = 4242;
            System_.GenerateContracts(ref seed, Contracts.Contract.ContractPrestige.Trivial, 4);
            GameEvents.Contract.onContractsListChanged.Fire();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return MissionControlShot(test, "manual-save-mission-control");
            KspGame.Save();

            test.Begin("the offers are still there after loading the save");
            yield return KspGame.Load(ManualFolder);
            yield return new WaitForSecondsRealtime(30f);
            yield return MissionControlShot(test, "manual-save-reloaded");
            var about = 0;
            foreach (var offer in Offers())
            {
                var mentions = Mentions(offer, Moon);
                if (mentions) about++;
                test.Note($"offer {offer.GetType().Name}{(mentions ? " [" + Moon + "]" : "")}: {offer.Title}");
            }
            test.Check(about >= 2 && Offers().Count > about, $"{about} offers about {Moon}, {Offers().Count} in all");
        }
    }
}
