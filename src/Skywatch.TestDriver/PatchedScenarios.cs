using System;
using System.Collections;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
#if DEBUG
using Skywatch.Dev.SelfTests;
#endif
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Scenarios that need a temporary ModuleManager patch (tools/autotest.d, installed only for that run).
    /// </summary>
    internal static partial class Scenarios
    {
        /// <summary>filterContracts = false.</summary>
        public static IEnumerator NoFilter(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("filter off: offers about hidden bodies are left alone");
            yield return KspGame.NewGame("autotest-nofilter-career", Game.Modes.CAREER);
            test.Check(!SettingsLoader.Current.FilterContracts, "the patch turned the filter off");
            Funding.Instance.AddFunds(500000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(300, TransactionReasons.Cheating);
            yield return Pause(3f);
            ProgressTracking.Instance.CheatEarlyProgression();
            var tree = ProgressTracking.Instance.GetBodyTree(Moon);
            tree.flyBy.CheatComplete();
            tree.orbit.CheatComplete();
            var contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Resolved); // a ledger change, which would sweep the offers
            yield return Pause(2f);
            test.Check(Mod.Ledger.Get(Moon) == DiscoveryState.Unknown, Moon + " is hidden");
            test.Check(System_.Contracts.Contains(contract), "the offer about it stays");
            test.Check(Filter.Removed == 0 && Filter.Rejected == 0, "nothing removed or refused");
            RunSelfTests();

            test.Begin("filter off: no contracts line in the Study report");
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Surveyed);
            yield return null;
            ActivityController.Instance.StartOnBody(Moon, BodyAction.Study);
            yield return FinishNow(test, 1);
            test.Check(!Text(Observatory.Log[0]).Contains("Mission Control can now plan"), "no contracts line");
        }

        /// <summary>A planet pack that renames two moons of a planet and draws one body as invisible.</summary>
        public static IEnumerator Renamed(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("renamed bodies are found by the name the player reads");
            yield return KspGame.NewGame("autotest-renamed-career", Game.Modes.CAREER);
            yield return Pause(3f);
            test.Note("| bodies: " + string.Join(", ", FlightGlobals.Bodies.Select(b => b.bodyName + "=" + b.displayName).ToArray()));
            var pebble = FlightGlobals.Bodies.FirstOrDefault(b => b.displayName.StartsWith("Pebble", StringComparison.Ordinal));
            // cbNameLater renames the bodyName; the displayed name stays.
            var slate = FlightGlobals.Bodies.FirstOrDefault(b => b.bodyName == "Slatestone");
            if (!test.Check(pebble != null && slate != null, "the patch renamed two bodies")) yield break;
            test.Note($"| bodyName {pebble.bodyName} is shown as {pebble.displayName}; bodyName {slate.bodyName} as {slate.displayName}");
            test.Check(Mod.Ledger.Get(pebble.bodyName) == DiscoveryState.Unknown &&
                       Mod.Ledger.Get(slate.bodyName) == DiscoveryState.Unknown, "both hidden, under their bodyName");
            CheckCandidate(test, false, "Plant a sign on Pebble");
            CheckCandidate(test, false, "Plant a sign on Slatestone"); // its bodyName
            CheckCandidate(test, false, "Plant a sign on Thatmo"); // its displayed name
            CheckCandidate(test, true, "Collect a pebble from Kerbin");
            Mod.Ledger.ForceSet(pebble.referenceBody.bodyName, DiscoveryState.Characterized);
            Mod.Ledger.ForceSet(pebble.bodyName, DiscoveryState.Characterized);
            CheckCandidate(test, true, "Plant a sign on Pebble");

            test.Begin("the science archive reads renamed bodies");
            // The archive builds its rows from the name the body had before the pack renamed it.
            Mod.Ledger.ForceSet(slate.referenceBody.bodyName, DiscoveryState.Characterized);
            AddResult("crewReport", slate.bodyName, ExperimentSituations.InSpaceLow);
            var result = "crewReport@" + slate.name + "InSpaceLow"; // ids use the new name
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            test.Check(Row(slate.bodyName) == null && Rows_().All(r => r.name != "Thatmo") && !ResultIds().Contains(result),
                "hidden: no row under either name, no result " + result);
            test.Check(RowNames().All(Mod.Hierarchy.Contains), "every row is a known body: " + string.Join(", ", RowNames().ToArray()));
            yield return CloseArchive();
            Mod.Ledger.ForceSet(slate.bodyName, DiscoveryState.Resolved);
            yield return OpenArchive(test);
            if (Controller_ == null) yield break;
            var row = Row(slate.bodyName);
            test.Check(row != null && ResultIds().Contains(result), "resolved: row and result listed");
            test.Check(Row(pebble.bodyName) != null && Row(pebble.bodyName).displayName.StartsWith("Pebble", StringComparison.Ordinal),
                "the row reads Pebble");
            if (row != null) test.Note("| row of " + slate.bodyName + " reads " + row.displayName);
            yield return test.Screenshot("renamed-archive");
            yield return CloseArchive();

            test.Begin("a body the pack draws as invisible stays so");
            var invisible = FlightGlobals.Bodies.First(b => b.bodyName == "Plock");
            foreach (var name in Mod.Ledger.BodyNames.ToList()) Mod.Ledger.ForceSet(name, DiscoveryState.Characterized);
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            yield return Pause(3f);
            test.Check(!invisible.scaledBody.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled),
                "all Characterized: the pack's invisible body is still not drawn");
            RunSelfTests();
            yield return test.Screenshot("renamed-tracking-station");
        }
    }
}
