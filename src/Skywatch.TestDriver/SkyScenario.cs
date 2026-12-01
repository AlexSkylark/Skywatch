using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Survey;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>Slice 3 of v0.1: sky sectors, faint companions, the region history (docs/specs/v0.1-sky-sectors.md).</summary>
    internal static partial class Scenarios
    {
        private const string SkyCareer = "autotest-sky-career";

        private static ObservatoryWindow Window => ObservatoryWindow.Instance;

        public static IEnumerator SkySectors(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return SkyLevelOne(test);
            yield return SkyFindDuna(test);
            yield return SkyEmptySector(test);
            yield return SkyCompanionsOfDuna(test);
            yield return SkyQuickload(test);
            yield return SkyOtherScenes(test);
            yield return SkyLevelThree(test);
            yield return SkyScienceAndSandbox(test);
            yield return SkyOldSave(test);
            yield return SkyNeverTogether(test);
        }

        /// <summary>Marks the window for a full refresh and waits for it.</summary>
        private static IEnumerator Refresh(TestContext test)
        {
            yield return OpenWindow(test, false, false);
            Window.MarkDirty();
            yield return new WaitForSecondsRealtime(1.5f);
        }

        private static int SectorNow(string body) => SectorAt(body, Now);

        private static int SectorAt(string body, double ut)
        {
            var map = SkyPositions.At(new Sky(Mod), Mod, ut).Map;
            return map.SectorOf(body) ?? 0;
        }

        private static double? MagnitudeAt(string body, double ut) => new Sky(Mod).Magnitude(body, ut);

        /// <summary>Moves the game's time to the first day from now when the condition holds.</summary>
        private static IEnumerator SetTime(TestContext test, string what, Func<double, bool> condition)
        {
            var day = (double)KSPUtil.dateTimeFormatter.Day;
            var start = Math.Floor(Now / day) + 1;
            for (var d = start; d < start + 4000; d++)
            {
                if (!condition(d * day)) continue;
                Planetarium.SetUniversalTime(d * day);
                test.Note($"time set to day {d:0}: {what}");
                yield return new WaitForSecondsRealtime(2f);
                yield break;
            }
            test.Check(false, "no day found when " + what);
        }

        /// <summary>A game seed with which the next activity confirms <paramref name="wanted"/> and nothing else.</summary>
        private static IEnumerator SeedFor(string[] wanted, string[] others)
        {
            var number = Observatory.NextActivityNumber;
            var seed = FindSeed(s =>
            {
                var activity = StableHash.ActivitySeed(s, number);
                return wanted.All(n => StableHash.Roll(activity, n) < 0.5) &&
                       others.All(n => StableHash.Roll(activity, n) > 0.95);
            });
            yield return KspGame.SetGameSeed(seed);
        }

        /// <summary>The bodies a survey of this sector could roll for now.</summary>
        private static string[] SectorCandidates(int sector)
        {
            var instruments = new[] { KscObservatory.Current().AsInstrument() };
            return ActivityController.BuildSectorTargets(Mod, sector, instruments, Now, out _)
                .Where(t => t.Eligible).Select(t => t.Id).ToArray();
        }

        private static IEnumerator SurveySectorNow(TestContext test, int sector)
        {
            ActivityController.Instance.StartSectorSurvey(sector);
            test.Check(Running != null && Running.Kind == ActivityKinds.SurveySector &&
                       Running.Region == sector.ToString(), "survey of sector " + sector + " started");
            yield return FinishNow(test, 1);
        }

        /// <summary>
        /// A planet pack: a planet of the pack found by its sector, then (after it is Surveyed) a moon of it. No body
        /// names: whatever the pack offers within reach.
        /// </summary>
        /// <summary>
        /// With a pack, a sector can hold too many candidates for a seed that only one of them passes: the others are
        /// marked as known for the one survey.
        /// </summary>
        private static List<string> SetAside(IEnumerable<string> candidates, string wanted)
        {
            var aside = candidates.Where(n => n != wanted).ToList();
            foreach (var name in aside) Mod.Ledger.ForceSet(name, DiscoveryState.Resolved);
            return aside;
        }

        private static void Restore(IEnumerable<string> aside)
        {
            foreach (var name in aside) Mod.Ledger.ForceSet(name, DiscoveryState.Unknown);
        }

        private static IEnumerator PlanetsSky(TestContext test)
        {
            test.Begin("planet pack: sectors, faint companions, colours");
            Observatory.Level = 3;
            Funding.Instance.AddFunds(100000, TransactionReasons.Cheating);
            var reach = KscObservatory.Current().Capability.Reach;
            var root = FlightGlobals.Bodies[0];
            var stock = new[] { "Moho", "Eve", "Duna", "Dres", "Jool", "Eeloo", "Kerbin" };
            var own = FlightGlobals.Bodies.FirstOrDefault(b => b != root && b.referenceBody == root &&
                !stock.Contains(b.bodyName) && MagnitudeAt(b.bodyName, Now) <= reach - 1);
            if (test.Check(own != null, "a planet of the pack within reach now"))
            {
                var known = Mod.Ledger.Get(own.bodyName);
                Mod.Ledger.ForceSet(own.bodyName, DiscoveryState.Unknown);
                var where = SectorNow(own.bodyName);
                var aside = SetAside(SectorCandidates(where), own.bodyName);
                yield return SeedFor(new[] { own.bodyName }, new string[0]);
                yield return SurveySectorNow(test, where);
                Restore(aside);
                test.Check(Mod.Ledger.Get(own.bodyName) == DiscoveryState.Resolved,
                    $"{own.bodyName} (pack planet) found by sector {where}, was {known}");
            }

            // A planet with a moon that is also within reach, pack bodies first.
            var planets = FlightGlobals.Bodies
                // Not the planet found above: lowering a paid body again is not something play can do.
                .Where(b => b != root && b != own && b.referenceBody == root && b != FlightGlobals.GetHomeBody())
                .OrderBy(b => stock.Contains(b.bodyName) ? 1 : 0).ToList();
            CelestialBody planet = null, moon = null;
            var day = (double)KSPUtil.dateTimeFormatter.Day;
            var time = 0.0;
            for (var d = Math.Floor(Now / day) + 1; d < Math.Floor(Now / day) + 800 && moon == null; d += 5)
            {
                foreach (var candidate in planets)
                {
                    if (!(MagnitudeAt(candidate.bodyName, d * day) <= reach - 1)) continue;
                    var child = candidate.orbitingBodies.FirstOrDefault(m =>
                        MagnitudeAt(m.bodyName, d * day) <= reach - 0.5);
                    if (child == null) continue;
                    planet = candidate;
                    moon = child;
                    time = d * day;
                    break;
                }
            }
            if (!test.Check(moon != null, "a planet with a moon within reach")) yield break;
            test.Note($"planet {planet.bodyName}, moon {moon.bodyName}");
            Planetarium.SetUniversalTime(time);
            yield return new WaitForSecondsRealtime(2f);
            Mod.Ledger.ForceSet(planet.bodyName, DiscoveryState.Unknown);
            foreach (var child in planet.orbitingBodies) Mod.Ledger.ForceSet(child.bodyName, DiscoveryState.Unknown);

            var sector = SectorNow(planet.bodyName);
            var candidates = SectorCandidates(sector);
            test.Check(candidates.Contains(planet.bodyName) && !candidates.Contains(moon.bodyName),
                $"sector {sector} candidates: " + string.Join(", ", candidates));
            var others = SetAside(candidates, planet.bodyName);
            yield return SeedFor(new[] { planet.bodyName }, new string[0]);
            yield return SurveySectorNow(test, sector);
            Restore(others);
            test.Check(Mod.Ledger.Get(planet.bodyName) == DiscoveryState.Resolved, planet.bodyName + " found by sector");
            ActivityController.Instance.StartOnBody(planet.bodyName, BodyAction.Observe);
            yield return FinishNow(test, 1);
            yield return Refresh(test);
            test.Check(Window.Companions.Contains(planet.bodyName), "faint companions");
            sector = SectorNow(planet.bodyName);
            others = SetAside(SectorCandidates(sector), moon.bodyName);
            yield return SeedFor(new[] { moon.bodyName }, new string[0]);
            yield return SurveySectorNow(test, sector);
            Restore(others);
            test.Check(Mod.Ledger.Get(moon.bodyName) == DiscoveryState.Resolved, moon.bodyName + " found after Observe");
            yield return Refresh(test);
            Window.SelectRegion(sector);
            Window.Select(planet.bodyName);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.Strip.Mark(planet.bodyName) != null, "on the strip");
            foreach (var line in Window.RegionLines) test.Note("| " + line);
            yield return test.Screenshot("planets-sky");
            RunSelfTests();
            CloseWindow();
            // The checks that follow expect the level of a new game.
            Observatory.Level = 1;
        }

        private static IEnumerator SkyLevelOne(TestContext test)
        {
            test.Begin("sky: level 1");
            yield return KspGame.NewGame(SkyCareer, Game.Modes.CAREER);
            var candidates = Candidates();
            yield return KspGame.SetGameSeed(FindSeed(s => Passes(s, 1, candidates)));
            Funding.Instance.AddFunds(500000, TransactionReasons.Cheating);
            test.Check(ActivityController.WhyNotSector(Mod) == ObservatoryText.SectorsOpenAt(2),
                "sector reason: " + ActivityController.WhyNotSector(Mod));
            ActivityController.Instance.StartSectorSurvey(3);
            test.Check(Running == null, "no sector survey at level 1");
            yield return Refresh(test);
            test.Check(Window.Companions.Contains("Kerbin"), "the home planet has faint companions");
            test.Check(Window.Strip != null && Window.Strip.Marks.Select(m => m.Name).SequenceEqual(new[] { "Sun" }),
                "the strip has the star only");
            test.Check(Window.Strip.HomeCompanions && Window.Strip.AntiStar == null, "companions at home, no opposition line");
            Window.SelectRegion(0);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.RegionButton == null && Window.SelectedBody == "Kerbin" &&
                       Window.BodyRegionButton == ObservatoryText.SurveyButton("Kerbin"),
                "surroundings: surveyed from the home planet's details: " + Window.BodyRegionButton);
            Window.Select("Mun");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.BodyRegionButton == null, "no surroundings survey on a moon of the home planet");
            Window.SelectRegion(0);
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (var line in Window.RegionLines) test.Note("| " + line);
            yield return test.Screenshot("sky-level1");
            ActivityController.Instance.StartSurvey();
            yield return FinishNow(test, 1);
            yield return Refresh(test);
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Resolved, "Minmus found");
            test.Check(!Window.Companions.Contains("Kerbin"), "the companions mark is gone");
            Window.SelectRegion(0);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.BodyRegionButton == null && Window.DetailLines.Contains(ObservatoryText.NoMoreCompanions),
                "nothing left to look for: no surroundings survey");
            foreach (var line in Window.RegionLines) test.Note("| " + line);
            test.Check(Window.HistoryText != null &&
                       Window.HistoryText.StartsWith("Last surveyed today", StringComparison.Ordinal) &&
                       Window.HistoryText.Contains("Minmus"), "history of the surroundings: " + Window.HistoryText);
            test.Check(Window.DetailLines.Contains(Window.HistoryText) && Window.Eyepiece != null && Window.Eyepiece.FromAbove &&
                       Window.Eyepiece.Moons.Any(m => m.Name == "Minmus"), "surroundings view with Minmus and the history");
            RunSelfTests();
        }

        private static IEnumerator SkyFindDuna(TestContext test)
        {
            test.Begin("sky: level 2, find Duna");
            LevelUpgrade.Confirm(2);
            test.Check(Observatory.Level == 2, "level 2 bought");
            test.Check(ActivityController.WhyNotSector(Mod) == null, "sector surveys allowed: " + ActivityController.WhyNotSector(Mod));
            yield return Refresh(test);
            test.Check(Window.Strip.Marks.Select(m => m.Name).SequenceEqual(new[] { "Sun" }), "only the star on the strip");

            yield return SetTime(test, "Duna and Ike are well within reach",
                ut => MagnitudeAt("Duna", ut) <= 3.5 && MagnitudeAt("Ike", ut) <= 4.0);
            var sector = SectorNow("Duna");
            test.Note("Duna is in sector " + sector);
            yield return SeedFor(new[] { "Duna" }, SectorCandidates(sector).Where(n => n != "Duna").ToArray());
            var funds = Funds;
            yield return SurveySectorNow(test, sector);
            test.Check(Near(funds - Funds, 1500), "1500 funds charged: " + (funds - Funds));
            var report = Observatory.Log[0];
            test.Check(Mod.Ledger.Get("Duna") == DiscoveryState.Resolved, "Duna is Resolved");
            CheckText(test, report, $"Two exposures of sector {sector} of the sky (longitude {(sector - 1) * 45}° to {sector * 45}°)",
                "Duna, ", " science,");
            test.Check(ReportText.Short(report) == $"Survey of sector {sector}: orbit determined for Duna.", ReportText.Short(report));
            var record = Observatory.History.Get(SectorKeys.History(sector));
            test.Check(record != null && record.Confirmed.SequenceEqual(new[] { "Duna" }) && record.Surveys == 1,
                "the sector's history names Duna");
            yield return Refresh(test);
            Window.SelectRegion(sector);
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (var line in Window.RegionLines) test.Note("| " + line);
            test.Check(Window.Strip.Mark("Duna") != null && Window.Strip.Mark("Duna").Shape == MarkShape.Hollow,
                "Duna is a hollow ring on the strip");
            test.Check(Window.RegionLines.Contains(ObservatoryText.KnownHere("Duna")), "known here: Duna");
            yield return test.Screenshot("sky-duna-found");
            RunSelfTests();
        }

        private static IEnumerator SkyEmptySector(TestContext test)
        {
            test.Begin("sky: a sector with nothing to find");
            var empty = Enumerable.Range(1, 8).FirstOrDefault(s =>
                SectorCandidates(s).Length == 0 && Observatory.History.Get(SectorKeys.History(s)) == null);
            if (!test.Check(empty > 0, "a sector without candidates: " + empty)) yield break;
            yield return SurveySectorNow(test, empty);
            var report = Observatory.Log[0];
            CheckText(test, report, $"in sector {empty}: only known objects and background stars.");
            test.Check(ReportText.Short(report) == $"Survey of sector {empty}: nothing new.", ReportText.Short(report));
            var record = Observatory.History.Get(SectorKeys.History(empty));
            test.Check(record != null && record.NothingNew && !record.HasHint, "history: nothing new, no hint");
            yield return Refresh(test);
            test.Check(!Window.Strip.SectorHint(empty), "no ~ on the strip");
            Window.SelectRegion(empty);
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (var line in Window.RegionLines) test.Note("| " + line);
        }

        private static IEnumerator SkyCompanionsOfDuna(TestContext test)
        {
            test.Begin("sky: faint companions of Duna");
            yield return SetTime(test, "Duna and Ike are within reach again",
                ut => MagnitudeAt("Duna", ut) <= 3.5 && MagnitudeAt("Ike", ut) <= 4.0);
            ActivityController.Instance.StartOnBody("Duna", BodyAction.Observe);
            test.Check(Running != null, "observing Duna");
            yield return FinishNow(test, 1);
            var report = Observatory.Log[0];
            test.Check(report.Companions == CompanionSign.Companions, "report sign: " + report.Companions);
            CheckText(test, report, ReportText.AroundIt(CompanionSign.Companions));
            yield return Refresh(test);
            test.Check(Window.Companions.Contains("Duna"), "Duna is marked");
            test.Check(Window.Rows.Any(r => r.BodyName == "Duna" && r.Companions), "catalog row note");
            Window.Select("Duna");
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (var line in Window.DetailLines) test.Note("| " + line);
            test.Check(Window.DetailLines.Contains(ObservatoryText.CompanionsLine), "companions line in the details");
            test.Check(Window.Eyepiece != null && Window.Eyepiece.Companions && Window.Eyepiece.Moons.Count == 0,
                "eyepiece: halo and no dot");
            test.Check(Window.BodyRegionButton == ObservatoryText.SurveyItsSector, "Survey its sector offered");
            yield return test.Screenshot("sky-duna-companions");

            var sector = SectorNow("Duna");
            yield return SeedFor(new[] { "Ike" }, SectorCandidates(sector).Where(n => n != "Ike").ToArray());
            yield return Refresh(test);
            Window.Select("Duna");
            yield return new WaitForSecondsRealtime(1.5f);
            Window.SurveyBodyRegion();
            test.Check(Running != null && Running.Region == sector.ToString() && Window.SelectedSector == sector,
                "the body button surveys sector " + sector + " and selects it");
            yield return FinishNow(test, 1);
            test.Check(Mod.Ledger.Get("Ike") == DiscoveryState.Resolved, "Ike is Resolved");
            yield return Refresh(test);
            Window.Select("Duna");
            yield return new WaitForSecondsRealtime(1.5f);
            var mark = Window.Strip.Mark("Duna");
            test.Check(mark != null && mark.Moons.Count == 1 && mark.Moons[0].Name == "Ike", "one moon mark");
            test.Check(!Window.Companions.Contains("Duna"), "no companions left");
            test.Check(Window.BodyRegionButton == null, "no sector survey in the details without companions");
            var dot = Window.Eyepiece != null ? Window.Eyepiece.Moons.FirstOrDefault() : null;
            test.Check(dot != null && dot.Name == "Ike" && Math.Abs(dot.X) <= 1,
                "eyepiece shows Ike at " + (dot != null ? dot.X.ToString("0.000") : "-"));
            foreach (var line in Window.RegionLines) test.Note("| " + line);
            yield return test.Screenshot("sky-duna-eyepiece");
            RunSelfTests();
        }

        private static IEnumerator SkyNeverTogether(TestContext test)
        {
            test.Begin("sky: a planet and its moon are never confirmed together");
            // A game of its own: lowering bodies a report named would (rightly) fail the leak self-tests.
            yield return KspGame.NewGame("autotest-sky-together", Game.Modes.CAREER);
            Funding.Instance.AddFunds(50000, TransactionReasons.Cheating);
            Observatory.Level = 2;
            yield return SetTime(test, "Duna and Ike are well within reach",
                ut => MagnitudeAt("Duna", ut) <= 3.5 && MagnitudeAt("Ike", ut) <= 4.0);
            var sector = SectorNow("Duna");
            var candidates = SectorCandidates(sector);
            test.Check(candidates.Contains("Duna") && !candidates.Contains("Ike"),
                "candidates: " + string.Join(", ", candidates));
            yield return SeedFor(new[] { "Duna", "Ike" }, candidates.Where(n => n != "Duna").ToArray());
            yield return SurveySectorNow(test, sector);
            test.Check(Mod.Ledger.Get("Duna") == DiscoveryState.Resolved && Mod.Ledger.Get("Ike") == DiscoveryState.Unknown,
                "Duna confirmed, Ike not");
        }

        private static IEnumerator SkyQuickload(TestContext test)
        {
            test.Begin("sky: quicksave during a sector survey, complete twice");
            var sector = SectorNow("Duna");
            var surveys = Observatory.History.Get(SectorKeys.History(sector)).Surveys;
            ActivityController.Instance.StartSectorSurvey(sector);
            var funds = Funds;
            KspGame.Save("quicksave");
            yield return WarpToEnd(test);
            var text = Text(Observatory.Log[0]);
            var count = Observatory.History.Get(SectorKeys.History(sector)).Surveys;
            test.Check(count == surveys + 1, "history counted once: " + count);

            yield return KspGame.Load(SkyCareer, "quicksave");
            test.Check(Running != null && Running.Region == sector.ToString(), "the survey is running again");
            yield return WarpToEnd(test);
            test.Check(Text(Observatory.Log[0]) == text, "the same report");
            test.Check(Observatory.History.Get(SectorKeys.History(sector)).Surveys == count, "the same history");
            test.Check(Near(Funds, funds), "charged once");
        }

        private static IEnumerator SkyOtherScenes(TestContext test)
        {
            foreach (var scene in new[] { GameScenes.TRACKSTATION, GameScenes.EDITOR })
            {
                test.Begin("sky: a sector survey completes in " + scene);
                ActivityController.Instance.StartSectorSurvey(2);
                var reports = Observatory.Log.Count;
                yield return KspGame.GoTo(scene);
                test.Check(Running != null, "still running after the scene change");
                yield return FinishNow(test, 0);
                yield return new WaitForSecondsRealtime(3f);
                test.Check(Running == null, "completed");
                test.Check(Observatory.Log.Count == Math.Min(reports + 1, ObservatoryState.LogCapacity), "exactly one new report");
                if (scene == GameScenes.TRACKSTATION)
                {
                    yield return Refresh(test);
                    Window.SelectRegion(SectorNow("Duna"));
                    Window.Select("Duna");
                    yield return new WaitForSecondsRealtime(1.5f);
                    RunSelfTests();
                    yield return test.Screenshot("sky-tracking-station");
                    CloseWindow();
                }
                yield return KspGame.GoTo(GameScenes.SPACECENTER);
            }
        }

        private static IEnumerator SkyLevelThree(TestContext test)
        {
            test.Begin("sky: level 3, Jool");
            Observatory.Level = 3;
            yield return SetTime(test, "a large moon of Jool is within reach", ut => MagnitudeAt("Laythe", ut) <= 8.3);
            Mod.Ledger.ForceSet("Jool", DiscoveryState.Surveyed);
            yield return Refresh(test);
            test.Check(Window.Companions.Contains("Jool"), "Jool has faint companions");
            var sector = SectorNow("Jool");
            var candidates = SectorCandidates(sector);
            test.Note("candidates: " + string.Join(", ", candidates));
            yield return SeedFor(new[] { "Laythe" }, new string[0]);
            yield return SurveySectorNow(test, sector);
            test.Check(Mod.Ledger.Get("Laythe") == DiscoveryState.Resolved, "Laythe is Resolved");
            foreach (var name in new[] { "Eve", "Moho", "Duna" }) Mod.Ledger.ForceSet(name, DiscoveryState.Surveyed);
            yield return Refresh(test);
            Window.SelectRegion(sector);
            Window.Select("Jool");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.Strip.Mark("Jool").Moons.Any(m => m.Name == "Laythe"), "moon mark above Jool");
            foreach (var line in Window.RegionLines) test.Note("| " + line);
            yield return test.Screenshot("sky-jool");
            RunSelfTests();

            // Several known moons around one planet, and the home planet's view from above.
            foreach (var name in new[] { "Vall", "Tylo", "Bop", "Pol" }) Mod.Ledger.ForceSet(name, DiscoveryState.Resolved);
            yield return Refresh(test);
            Window.Select("Jool");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return test.Screenshot("sky-jool-five-moons");
            Window.SelectRegion(0);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.Eyepiece != null && Window.Eyepiece.FromAbove && Window.Eyepiece.Moons.Count == 2,
                "surroundings view: both home moons");
            yield return test.Screenshot("sky-kerbin-surroundings");
            RunSelfTests();
            Window.SelectRegion(SectorNow("Jool"));

            // The band follows time warp, well within the few seconds of a full refresh.
            TimeWarp.SetRate(7, true, false);
            yield return new WaitForSecondsRealtime(0.5f);
            var seen = new System.Collections.Generic.HashSet<double>();
            for (var i = 0; i < 8; i++)
            {
                seen.Add(Window.Strip.Mark("Sun").Longitude);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return test.Screenshot("sky-warping");
            TimeWarp.SetRate(0, true, false);
            yield return new WaitForSecondsRealtime(1f);
            test.Check(seen.Count >= 4, "the star moved on the band during warp: " + seen.Count + " positions in 2 s");
            CloseWindow();
        }

        private static IEnumerator SkyScienceAndSandbox(TestContext test)
        {
            test.Begin("sky: science mode");
            yield return KspGame.NewGame("autotest-sky-science", Game.Modes.SCIENCE_SANDBOX);
            Observatory.Level = 2;
            yield return SetTime(test, "Duna is well within reach", ut => MagnitudeAt("Duna", ut) <= 3.5);
            var sector = SectorNow("Duna");
            yield return SeedFor(new[] { "Duna" }, SectorCandidates(sector).Where(n => n != "Duna").ToArray());
            test.Check(ActivityController.SurveyCost(Mod) == 0, "free");
            var science = Science;
            yield return SurveySectorNow(test, sector);
            test.Check(Mod.Ledger.Get("Duna") == DiscoveryState.Resolved && Science > science, "same discovery, pays science");

            test.Begin("sky: sandbox");
            yield return KspGame.NewGame("autotest-sky-sandbox", Game.Modes.SANDBOX);
            test.Check(ActivityController.WhyNotSector(Mod) == ObservatoryText.DiscoveryOff, "discovery is off");
            yield return Refresh(test);
            test.Check(Window.Strip == null && Window.RegionButton == null, "no Sky section");
            Window.Select("Duna");
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.BodyRegionButton == null && Window.Eyepiece == null, "no sky actions on a body");
            yield return test.Screenshot("sky-sandbox");
            CloseWindow();
        }

        private static IEnumerator SkyOldSave(TestContext test)
        {
            test.Begin("sky: a slice 2 save with an activity and no history");
            yield return NewGameWithHomeMoon(test, "autotest-sky-old", Game.Modes.CAREER);
            ActivityController.Instance.StartOnBody("Minmus", BodyAction.Observe);
            yield return KspGame.RewriteSkywatchData(scenario =>
            {
                var observatory = scenario.GetNode("OBSERVATORY");
                observatory.RemoveNode("HISTORY");
                foreach (var activity in observatory.GetNodes("ACTIVITY"))
                {
                    foreach (var instrument in activity.GetNodes("INSTRUMENT")) instrument.RemoveValues("sectors");
                }
                foreach (var report in observatory.GetNodes("REPORT")) report.RemoveValues("companions");
            });
            test.Check(Running != null && Observatory.History.Count == 0, "loaded: observing, empty history");
            yield return FinishNow(test, 1);
            test.Check(Mod.Ledger.Get("Minmus") == DiscoveryState.Surveyed, "completed");
            yield return Refresh(test);
            Window.SelectRegion(0);
            yield return new WaitForSecondsRealtime(1.5f);
            test.Check(Window.HistoryText == ObservatoryText.NeverSurveyed, "never surveyed: " + Window.HistoryText);
            RunSelfTests();
            CloseWindow();
        }
    }
}
