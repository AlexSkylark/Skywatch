using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Contracts;
using FinePrint;
using Skywatch.ContractFiltering;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>The contract filter (docs/specs/v0.1-contract-filter.md, "Automated").</summary>
    internal static partial class Scenarios
    {
        private const string ContractCareer = "autotest-contracts-career";
        private const string Moon = "Minmus";

        public static IEnumerator Contracts_(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return NewContractCareer(test);
            yield return ForcedOffer(test);
            yield return AcceptedIsKept(test);
            yield return SavedOffers(test);
            // Last: its report must stay true, so nothing hides the moon afterwards.
            yield return StudiedMoon(test);
            yield return NoContractModes(test);
        }

        private static ContractSystem System_ => ContractSystem.Instance;
        private static ContractFilterController Filter => ContractFilterController.Instance;

        private static List<Contract> Offers() =>
            System_.Contracts.Where(c => c.ContractState == Contract.State.Offered).ToList();

        private static bool Mentions(Contract contract, string body)
        {
            var facts = ContractReader.Read(contract, ContractStage.Offered);
            return facts.FieldBodies.Contains(body) || NameScan.Find(facts.Texts, new[] { body }, null).Count > 0;
        }

        private static bool PassesRule(Contract contract)
        {
            var decision = ContractFilterController.Judge(Mod, contract, ContractStage.Offered,
                ContractFilterController.Bodies());
            return decision != null && !decision.Remove;
        }

        /// <summary>What a removal must leave untouched.</summary>
        private sealed class Traces
        {
            private readonly double _funds = Funds, _science = Science, _reputation = Reputation_;
            private readonly int _finished = System_.ContractsFinished.Count;
            private readonly int _kerbals = HighLogic.CurrentGame.CrewRoster.Count;
            private readonly int _vessels = HighLogic.CurrentGame.flightState.protoVessels.Count;
            private readonly int _waypoints = Waypoints();

            private static int Waypoints() =>
                WaypointManager.Instance() != null ? WaypointManager.Instance().Waypoints.Count : 0;

            public void CheckUnchanged(TestContext test, string what)
            {
                test.Check(Near(Funds, _funds) && Near(Science, _science) && Near(Reputation_, _reputation),
                    what + ": funds, science and reputation unchanged");
                test.Check(System_.ContractsFinished.Count == _finished,
                    $"{what}: finished contracts unchanged ({_finished} -> {System_.ContractsFinished.Count})");
                var kerbals = HighLogic.CurrentGame.CrewRoster.Count;
                test.Check(kerbals == _kerbals, $"{what}: roster unchanged ({_kerbals} -> {kerbals})");
                test.Check(HighLogic.CurrentGame.flightState.protoVessels.Count == _vessels, what + ": no new vessel");
                test.Check(Waypoints() == _waypoints, $"{what}: waypoints unchanged ({_waypoints} -> {Waypoints()})");
            }
        }

        /// <summary>Takes a candidate that was never offered out of the game again.</summary>
        private static void Discard(Contract contract)
        {
            contract.Unregister();
            contract.GenerateFailed();
        }

        /// <summary>
        /// Asks every contract type for candidates, as the game's generator does, without offering any. Calls
        /// <paramref name="take"/> with each one that comes through; it is discarded unless taken.
        /// </summary>
        private static int Probe(int seeds, Func<Contract, bool> take)
        {
            var passed = 0;
            foreach (var type in ContractSystem.ContractTypes)
            {
                foreach (Contract.ContractPrestige prestige in Enum.GetValues(typeof(Contract.ContractPrestige)))
                {
                    for (var seed = 1; seed <= seeds; seed++)
                    {
                        var contract = Contract.Generate(type, prestige, seed * 7919, Contract.State.Generated);
                        if (contract == null) continue;
                        passed++;
                        if (take(contract)) return passed;
                        Discard(contract);
                    }
                }
            }
            return passed;
        }

        /// <summary>Withdraws every offer, so that the type limits do not stop the generator.</summary>
        private static void ClearOffers()
        {
            foreach (var contract in Offers())
            {
                contract.IgnoresWeight = true;
                contract.Withdraw();
                System_.Contracts.Remove(contract);
            }
            GameEvents.Contract.onContractsListChanged.Fire();
        }

        private static void CheckCandidates(TestContext test, string what, bool expectCandidates = true)
        {
            var traces = new Traces();
            var rejected = Filter.Rejected;
            var wrong = new List<string>();
            var passed = Probe(12, contract =>
            {
                if (Mentions(contract, Moon) || !PassesRule(contract)) wrong.Add(contract.GetType().Name);
                return false;
            });
            test.Note($"{what}: {passed} candidates came through, {Filter.Rejected - rejected} refused");
            if (expectCandidates) test.Check(passed > 0, what + ": contracts are still generated");
            test.Check(wrong.Count == 0, what + ": none about a hidden body " + string.Join(",", wrong.Distinct().ToArray()));
            traces.CheckUnchanged(test, what);
        }

        private static IEnumerator NewContractCareer(TestContext test)
        {
            test.Begin("new career: offers stay on known bodies");
            yield return KspGame.NewGame(ContractCareer, Game.Modes.CAREER);
            if (!test.Check(System_ != null && Filter != null, "contract system and filter present")) yield break;
            Funding.Instance.AddFunds(500000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(300, TransactionReasons.Cheating);
            yield return new WaitForSecondsRealtime(3f);
            test.Check(Offers().All(PassesRule), $"the {Offers().Count} first offers pass the rule");
            CheckCandidates(test, "brand-new game", expectCandidates: false);
            test.Check(Filter.Rejected == 0, "brand-new game: stock offers nothing about the hidden moon yet");

            test.Begin("after orbit and the first moon: the home moon is next in stock");
            ProgressTracking.Instance.CheatEarlyProgression();
            var mun = ProgressTracking.Instance.GetBodyTree("Mun");
            mun.flyBy.CheatComplete();
            mun.orbit.CheatComplete();
            var rejected = Filter.Rejected;
            ClearOffers();
            var exploration = new List<string>();
            Probe(40, contract =>
            {
                if (contract.GetType().Name == "ExplorationContract") exploration.Add(contract.Title);
                return false;
            });
            test.Note($"exploration candidates ({Filter.Rejected - rejected} candidates refused): " +
                      string.Join(" / ", exploration.Distinct().ToArray()));
            test.Check(exploration.Count > 0, "an exploration contract can still be generated");
            CheckCandidates(test, "moon reached");

            test.Begin("progress on the hidden moon: every kind of contract may pick it");
            var moon = ProgressTracking.Instance.GetBodyTree(Moon);
            moon.flyBy.CheatComplete();
            moon.orbit.CheatComplete();
            moon.landing.CheatComplete();
            CheckCandidates(test, "moon in progress tracking");
            test.Check(Filter.Rejected > rejected, $"candidates about {Moon} were refused: {Filter.Rejected}");

            test.Begin("the game's own generator");
            ClearOffers();
            var seed = 12345;
            for (var round = 0; round < 3; round++)
            {
                foreach (Contract.ContractPrestige prestige in Enum.GetValues(typeof(Contract.ContractPrestige)))
                    System_.GenerateContracts(ref seed, prestige, 3);
                yield return null;
            }
            GameEvents.Contract.onContractsListChanged.Fire();
            yield return new WaitForSecondsRealtime(2f);
            // Opening Mission Control also runs the mandatory (exploration) generation.
            yield return MissionControlShot(test, "mission-control-hidden-moon");
            foreach (var offer in Offers()) test.Note($"offer {offer.GetType().Name}: {offer.Title}");
            test.Check(Offers().Count > 0 && Offers().All(PassesRule), "every offer passes the rule");
            test.Check(!Offers().Any(c => Mentions(c, Moon)), "none mentions " + Moon);
            test.Check(Mod.Ledger.Get(Moon) == DiscoveryState.Unknown, Moon + " is still Unknown");
        }

        private static IEnumerator MissionControlShot(TestContext test, string name)
        {
            GameEvents.onGUIMissionControlSpawn.Fire();
            yield return new WaitForSecondsRealtime(3f);
            yield return test.Screenshot(name);
            GameEvents.onGUIMissionControlDespawn.Fire();
            yield return new WaitForSecondsRealtime(1.5f);
        }

        /// <summary>
        /// Offers one contract about the moon, as the game adds its own. The moon must be Characterized, or the
        /// candidate would be refused.
        /// </summary>
        private static Contract OfferAboutMoon(TestContext test, ICollection<string> otherThan = null)
        {
            Contract found = null;
            Probe(40, contract =>
            {
                if (!ContractReader.Read(contract, ContractStage.Offered).FieldBodies.Contains(Moon) ||
                    contract.GetType().Name == "ExplorationContract" ||
                    (otherThan != null && otherThan.Contains(contract.GetType().Name))) return false;
                found = contract;
                return true;
            });
            if (!test.Check(found != null, "a contract about " + Moon + " was generated")) return null;
            found.Offer();
            System_.Contracts.Add(found);
            GameEvents.Contract.onContractsListChanged.Fire();
            test.Note($"offered {found.GetType().Name}: {found.Title}");
            return found;
        }

        private static IEnumerator ForcedOffer(TestContext test)
        {
            test.Begin("an existing offer about a body that gets hidden, Mission Control open");
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Characterized);
            yield return null;
            GameEvents.onGUIMissionControlSpawn.Fire();
            yield return new WaitForSecondsRealtime(3f);
            var traces = new Traces();
            var contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            yield return new WaitForSecondsRealtime(1f);
            test.Check(System_.Contracts.Contains(contract), "kept while the moon is Characterized");
            yield return test.Screenshot("mission-control-with-moon-offer");
            var id = contract.ContractGuid.ToString("N");
            var removed = Filter.Removed;

            Mod.Ledger.ForceSet(Moon, DiscoveryState.Unknown);
            yield return new WaitForSecondsRealtime(1.5f);

            test.Check(!System_.Contracts.Contains(contract) && Filter.Removed > removed, "removed after the ledger change");
            test.Check(contract.ContractState == Contract.State.Withdrawn, "withdrawn: " + contract.ContractState);
            test.Check(!Offers().Any(c => Mentions(c, Moon)), "no offer mentions " + Moon);
            traces.CheckUnchanged(test, "removal");
            yield return test.Screenshot("mission-control-after-removal");
            GameEvents.onGUIMissionControlDespawn.Fire();
            yield return new WaitForSecondsRealtime(1.5f);
            KspGame.Save();
            var save = File.ReadAllText(Path.Combine(KSPUtil.ApplicationRootPath, "saves/" + ContractCareer + "/persistent.sfs"));
            test.Check(!save.Contains(id) && !save.Contains(contract.ContractGuid.ToString()), "nothing of it in the save");
        }

        private static IEnumerator AcceptedIsKept(TestContext test)
        {
            test.Begin("an accepted contract is never touched");
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Characterized);
            yield return null;
            var contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            test.Check(contract.Accept(), "accepted");
            var second = OfferAboutMoon(test);
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Unknown);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(System_.Contracts.Contains(contract) && contract.ContractState == Contract.State.Active,
                "the accepted contract stays active");
            test.Check(second == null || !System_.Contracts.Contains(second), "the other offer is removed");
            RunSelfTests();
        }

        private static IEnumerator StudiedMoon(TestContext test)
        {
            test.Begin("study: the report says missions can be planned");
            const string folder = "autotest-contracts-study";
            yield return KspGame.NewGame(folder, Game.Modes.CAREER);
            Funding.Instance.AddFunds(500000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(300, TransactionReasons.Cheating);
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Surveyed);
            yield return null;
            ActivityController.Instance.StartOnBody(Moon, BodyAction.Study);
            yield return FinishNow(test, 1);
            var report = Observatory.Log[0];
            var line = "Mission Control can now plan missions to " + Moon + ".";
            CheckText(test, report, line);
            test.Check(ReportText.Lines(report).IndexOf(line) == 2, "the line comes before the closing");
            var text = Text(report);
            KspGame.Save("quicksave");
            yield return KspGame.Load(folder, "quicksave");
            yield return new WaitForSecondsRealtime(2f);
            test.Check(Text(Observatory.Log[0]) == text, "same report text after quickload");
            test.Check(Filter.Removed == 0 && Offers().All(PassesRule), "quickload: nothing removed, offers pass");

            test.Begin("offers about the studied moon are kept");
            ProgressTracking.Instance.CheatEarlyProgression();
            var moon = ProgressTracking.Instance.GetBodyTree(Moon);
            moon.flyBy.CheatComplete();
            moon.orbit.CheatComplete();
            var contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(System_.Contracts.Contains(contract), "kept");
            yield return MissionControlShot(test, "mission-control-studied-moon");
#if DEBUG
            test.Begin("developer window actions");
            ClearOffers();
            var generated = Dev.DevWindow.GenerateContracts(1);
            test.Check(generated > 0 && Offers().All(PassesRule), "generate contracts: new offers " + generated);
            Dev.DevWindow.LogContracts(Mod);
#endif
            RunSelfTests();
        }

        private static IEnumerator SavedOffers(TestContext test)
        {
            test.Begin("a save with an offer about a hidden body (Space Center)");
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Characterized);
            yield return null;
            var contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            var id = contract.ContractGuid;
            var accepted = System_.Contracts.Count(c => c.ContractState == Contract.State.Active);
            yield return KspGame.RewriteSkywatchData(scenario => scenario.GetNode("BODIES").SetValue(Moon, "Unknown", true));
            yield return new WaitForSecondsRealtime(2f);
            test.Check(Mod.Ledger.Get(Moon) == DiscoveryState.Unknown, Moon + " is hidden");
            test.Check(Filter.Removed >= 1 && System_.Contracts.All(c => c.ContractGuid != id), "the loaded offer is removed");
            test.Check(System_.Contracts.Count(c => c.ContractState == Contract.State.Active) == accepted && accepted > 0,
                "accepted contracts kept: " + accepted);
            RunSelfTests();

            test.Begin("the same in the Tracking Station");
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Characterized);
            yield return null;
            contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            id = contract.ContractGuid;
            // Hidden and saved in the same frame: the save still holds the offer.
            Mod.Ledger.ForceSet(Moon, DiscoveryState.Unknown);
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            yield return new WaitForSecondsRealtime(2f);
            test.Check(Filter.Removed >= 1, "removed in the Tracking Station: " + Filter.Removed);
            test.Check(System_.Contracts.All(c => c.ContractGuid != id), "the offer is gone");
            RunSelfTests();
            CheckCandidates(test, "Tracking Station");
            yield return test.Screenshot("contracts-tracking-station");
            yield return KspGame.GoTo(GameScenes.SPACECENTER);
        }

        private static IEnumerator NoContractModes(TestContext test)
        {
            foreach (var mode in new[] { Game.Modes.SCIENCE_SANDBOX, Game.Modes.SANDBOX })
            {
                test.Begin(mode + ": nothing to filter");
                yield return KspGame.NewGame("autotest-contracts-" + mode.ToString().ToLowerInvariant(), mode);
                yield return new WaitForSecondsRealtime(3f);
                test.Check(System_ == null, "no contract system");
                test.Check(Filter != null && Filter.Removed == 0 && Filter.Rejected == 0, "the filter did nothing");
                RunSelfTests();
            }
        }
    }
}
