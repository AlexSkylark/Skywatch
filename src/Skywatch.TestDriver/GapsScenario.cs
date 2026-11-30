using System;
using System.Collections;
using System.Linq;
using Contracts;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>Cases that had no scenario: survey capacity, older data, vessels and objects, mod contracts.</summary>
    internal static partial class Scenarios
    {
        private const string GapsCareer = "autotest-gaps-career";

        public static IEnumerator Gaps(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return MoreThanCapacity(test);
            yield return OlderData(test);
            yield return ScienceStudyHasNoContractLine(test);
            yield return OtherModContracts(test);
            yield return CompleteAcceptedAboutHidden(test);
            yield return ObjectsAndVesselsAtHiddenBodies(test);
        }

        private static CelestialBody Planet(string name) => FlightGlobals.Bodies.First(b => b.bodyName == name);

        private static IEnumerator Pause(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        private static IEnumerator MoreThanCapacity(TestContext test)
        {
            test.Begin("a survey that finds more than the confirmation capacity");
            yield return KspGame.NewGame(GapsCareer, Game.Modes.CAREER);
            yield return KspGame.RewriteSkywatchData(s => s.GetNode("BODIES").SetValue("Mun", "Unknown", true));
            var candidates = Candidates();
            test.Check(candidates.Count == 2, "two candidates: " + string.Join(", ", candidates.ToArray()));
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, candidates)));
            Funding.Instance.AddFunds(50000, TransactionReasons.Cheating);
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            var report = Observatory.Log[0];
            test.Check(report.Lines.Count == 1 && report.MoreDetected == 1,
                $"{report.Lines.Count} confirmed, {report.MoreDetected} more");
            CheckText(test, report, "1 more moving object shows up on the exposures");
            test.Check(ReportText.Short(report).Contains("More moving objects await follow-up."),
                "short form: " + ReportText.Short(report));
        }

        private static IEnumerator OlderData(TestContext test)
        {
            test.Begin("a report saved without a duration");
            test.Check(Text(Observatory.Log[0]).Contains(" apart"), "with a duration the header says how far apart");
            yield return KspGame.RewriteSkywatchData(s =>
            {
                foreach (var report in s.GetNode("OBSERVATORY").GetNodes("REPORT")) report.RemoveValue("duration");
            });
            var header = ReportText.Header(Observatory.Log[0]);
            test.Check(!header.Contains(" apart"), "without it: " + header);

            test.Begin("a saved Characterized body that a new game hides");
            yield return KspGame.RewriteSkywatchData(s => s.GetNode("BODIES").SetValue("Minmus", "Characterized", true));
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Characterized, "kept as saved");
        }

        private static IEnumerator ScienceStudyHasNoContractLine(TestContext test)
        {
            test.Begin("science mode: the Study report says nothing about contracts");
            yield return KspGame.NewGame("autotest-gaps-science", Game.Modes.SCIENCE_SANDBOX);
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Surveyed);
            yield return null;
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Study);
            yield return FinishNow(test, 1);
            test.Check(!Text(Observatory.Log[0]).Contains("Mission Control can now plan"), "no contracts line");
        }

        private static void CheckCandidate(TestContext test, bool offered, string text, CelestialBody body = null)
        {
            var contract = TestTextContract.Candidate(text, body);
            test.Check((contract != null) == offered,
                $"\"{text}\"{(body != null ? " + field " + body.bodyName : "")}: {(offered ? "offered" : "refused")}");
            if (contract != null) Discard(contract);
        }

        private static IEnumerator OtherModContracts(TestContext test)
        {
            test.Begin("another mod's contract type: its own field and its text");
            yield return KspGame.NewGame("autotest-gaps-mods", Game.Modes.CAREER);
            yield return Pause(3f);
            CheckCandidate(test, false, "Deliver the package", Planet("Minmus"));
            CheckCandidate(test, false, "Plant a sign on Minmus");
            CheckCandidate(test, false, "Survey <color=#ff0000>Minmus</color>'s poles");
            CheckCandidate(test, true, "Plant a sign on the Mun", Planet("Mun"));
            CheckCandidate(test, true, "Deliver minmusite samples to Kerbin");
        }

        private static IEnumerator CompleteAcceptedAboutHidden(TestContext test)
        {
            test.Begin("an accepted contract about a body hidden again can be completed");
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Characterized);
            yield return null;
            ProgressTracking.Instance.CheatEarlyProgression();
            var tree = ProgressTracking.Instance.GetBodyTree("Minmus");
            tree.flyBy.CheatComplete();
            tree.orbit.CheatComplete();
            var contract = OfferAboutMoon(test);
            if (contract == null) yield break;
            test.Check(contract.Accept(), "accepted");
            Mod.Ledger.ForceSet("Minmus", DiscoveryState.Unknown);
            yield return Pause(2f);
            var funds = Funds;
            test.Check(contract.Complete() && contract.ContractState == Contract.State.Completed, "completed");
            yield return Pause(3f);
            test.Check(Funds > funds, "rewards paid: " + (Funds - funds));
            test.Check(System_.ContractsFinished.Contains(contract), "listed among the finished contracts");
        }

        private static string ProbePart() =>
            PartLoader.LoadedPartsList.First(p => p.partPrefab != null &&
                                                  p.partPrefab.FindModuleImplementing<ModuleCommand>() != null &&
                                                  p.partPrefab.CrewCapacity == 0).name;

        private static Vessel SpawnProbe(string name, Orbit orbit)
        {
            var node = ProtoVessel.CreateVesselNode(name, VesselType.Probe, orbit, 0,
                new[] { ProtoVessel.CreatePartNode(ProbePart(), 4711u) });
            return HighLogic.CurrentGame.AddVessel(node).vesselRef;
        }

        private static Orbit Around(string body, double altitude) =>
            new Orbit(0, 0, Planet(body).Radius + altitude, 0, 0, 0, Planetarium.GetUniversalTime(), Planet(body));

        private static IEnumerator ObjectsAndVesselsAtHiddenBodies(TestContext test)
        {
            test.Begin("an asteroid at a hidden body reveals nothing");
            yield return KspGame.NewGame("autotest-gaps-space", Game.Modes.CAREER);
            DiscoverableObjectsUtil.SpawnAsteroid("Autotest Rock", Around("Minmus", 20000), 1234u,
                UntrackedObjectClass.A, 1e9, 1e9);
            yield return Pause(3f);
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Unknown, "Minmus stays Unknown");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            KspGame.Save();
            yield return KspGame.Load("autotest-gaps-space");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Unknown, "still Unknown after the tracking station and a reload");

            test.Begin("tracking station: a vessel warping into a hidden sphere of influence");
            yield return KspGame.GoTo(GameScenes.TRACKSTATION);
            var moon = Planet("Minmus");
            var now = Planetarium.GetUniversalTime();
            // Just outside the moon's sphere of influence, on the far side from the planet, closing at 300 m/s.
            var position = moon.orbit.getRelativePositionAtUT(now);
            var velocity = moon.orbit.getOrbitalVelocityAtUT(now);
            var away = position.normalized;
            var orbit = new Orbit();
            orbit.UpdateFromStateVectors(position + away * (moon.sphereOfInfluence * 1.03), velocity - away * 300,
                moon.referenceBody, now);
            var probe = SpawnProbe("Autotest Probe", orbit);
            yield return Pause(3f);
            test.Check(probe.mainBody == moon.referenceBody && Mod.Ledger.Get("Minmus") == DiscoveryState.Unknown,
                $"outside the sphere of influence: orbiting {probe.mainBody.bodyName}, Minmus {Mod.Ledger.Get("Minmus")}");
            TimeWarp.SetRate(4, true, false);
            yield return Until(() => Mod.Ledger.Get("Minmus") != DiscoveryState.Unknown, 45f);
            TimeWarp.SetRate(0, true, false);
            test.Note($"| after warping {(Planetarium.GetUniversalTime() - now):0} s: the vessel orbits {probe.mainBody.bodyName}");
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Characterized,
                "revealed without leaving the tracking station: " + Mod.Ledger.Get("Minmus"));
            yield return Pause(2f);

            test.Begin("a vessel created around a hidden body reveals it");
            test.Check(Mod.Ledger.Get("Duna") == DiscoveryState.Unknown, "Duna hidden");
            SpawnProbe("Autotest Duna Probe", Around("Duna", 100000));
            yield return Pause(3f);
            test.Check(Mod.Ledger.Get("Duna") == DiscoveryState.Characterized, "Duna " + Mod.Ledger.Get("Duna"));
        }
    }
}
