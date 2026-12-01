#if DEBUG
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Skywatch.Core.Activities;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// The balancing measurement of v0.1 slice 3 (docs/specs/v0.1-sky-sectors.md, "Balancing"): samples real orbits,
    /// reads the game's science values and facility prices, simulates blind and informed players with Core's rules and,
    /// in the stock system, checks the experience targets.
    /// </summary>
    internal static partial class Scenarios
    {
        private const int MeasuredYears = 10;
        private const int Runs = 100;

        private static string Num(double value) =>
            double.IsInfinity(value) || double.IsNaN(value) ? "-" : value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <param name="targets">Check the stock targets; false for planet packs (report only).</param>
        public static IEnumerator Balance(TestContext test, bool targets)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("balance: new career");
            yield return KspGame.NewGame(targets ? "autotest-balance-career" : "autotest-balance-planets-career",
                Game.Modes.CAREER);
            yield return new WaitForSecondsRealtime(2f);
            var settings = SettingsLoader.Current;

            test.Begin("balance: sampling the orbits");
            var sky = new Sky(Mod);
            var day = (double)KSPUtil.dateTimeFormatter.Day;
            var year = Sky.Period(sky.HomePlanet);
            var measuredDays = (int)Math.Floor(MeasuredYears * year / day);
            var table = new BalanceSky
            {
                Bodies = SkywatchScenario.DescribeBodies(),
                HomeWorld = sky.Home.bodyName,
                HomeOrbitRadius = sky.HomeOrbitRadius,
                Days = measuredDays,
                StarSector = new int[measuredDays * 2],
            };
            // Twice the measured span, so a simulated player starting late never runs off the table.
            var total = measuredDays * 2;
            var sampled = table.Bodies.Select(b => b.Name)
                .Where(n => n != table.HomeWorld && Mod.Hierarchy.GetParent(n) != null).ToList();
            foreach (var name in sampled) table.Samples[name] = new BalanceSample[total];

            for (var d = 0; d < total; d++)
            {
                var ut = d * day;
                var positions = SkyPositions.At(sky, Mod, ut);
                var map = positions.Map;
                table.StarSector[d] = map.SectorOf(map.RootStar) ?? 1;
                var observer = positions.Position(table.HomeWorld).Value;
                foreach (var name in sampled)
                {
                    var position = positions.Position(name).Value;
                    var star = sky.System.StarOf(name);
                    var outlook = sky.Outlook(name, ut);
                    table.Samples[name][d] = new BalanceSample
                    {
                        ObserverDistance = (position - observer).Length,
                        StarDistance = star != null ? (position - positions.Position(star).Value).Length : 0,
                        Sector = map.SectorOf(name) ?? 0,
                        ShowsBest = outlook.HasValue && outlook.Value.ShowsBest,
                        BestInDays = outlook.HasValue ? outlook.Value.Delay / day : 0,
                    };
                }
                if (d % 100 == 99) yield return null;
            }
            test.Note($"{measuredDays} measured days ({MeasuredYears} home years of {Num(year / day)} days), " +
                      $"{sampled.Count} bodies, home world {table.HomeWorld}");

            var measured = BalanceSimulator.Measure(table, settings);
            var science = ScienceValues(measured);
            WriteSamples(test, table, settings, sampled, measuredDays);
            WriteBodies(test, measured, science, settings);
            WriteDurations(test, measured, settings, sky);

            test.Begin("balance: bodies (best and worst magnitude, share of days within reach per level)");
            foreach (var body in measured)
            {
                test.Note($"{body.Name}: best {Num(body.Best)} worst {Num(body.Worst)} within " +
                          string.Join(" / ", body.WithinReach.Select(w => Num(w * 100) + "%").ToArray()) +
                          $" opened by {body.OpenedBy}, sectors {(body.InHomeSystem ? "home" : string.Join("", body.Sectors.Select(s => s.ToString()).ToArray()))}, " +
                          $"S={Num(science[body.Name])} science={Num(settings.ScienceBase * science[body.Name])} " +
                          $"reputation={Num(settings.ReputationBase * science[body.Name])}");
            }

            test.Begin("balance: facility prices");
            var trackingStation = TrackingStationPrices();
            for (var level = 2; level <= settings.LevelCount; level++)
            {
                test.Note($"level {level}: Observatory {Num(Modified(settings.Level(level).UpgradeFunds))} funds, " +
                          $"{Num(settings.Level(level).UpgradeScience)} science; Tracking Station " +
                          (level - 1 < trackingStation.Length ? Num(trackingStation[level - 1]) : "-") + " funds");
            }

            test.Begin("balance: simulated players");
            var csv = new StringBuilder("level,strategy,runs,meanSurveys,completed,steadyInTime\n");
            var results = new Dictionary<string, StrategyResult>();
            for (var level = 2; level <= settings.LevelCount; level++)
            {
                foreach (var informed in new[] { false, true })
                {
                    var result = BalanceSimulator.Play(table, measured, level, informed, Runs, settings);
                    var strategy = informed ? "informed" : "blind";
                    results[strategy + level] = result;
                    csv.Append($"{level},{strategy},{result.Runs},{Num(result.MeanSurveys)},{result.Completed},{result.SteadyInTime}\n");
                    test.Note($"level {level} {strategy}: {Num(result.MeanSurveys)} surveys on average, found everything in " +
                              $"{result.Completed}/{result.Runs} runs, steady bodies in time in {result.SteadyInTime}/{result.Runs}; found " +
                              string.Join(", ", result.Found.Select(f => f.Key + " " + f.Value).ToArray()));
                    yield return null;
                }
            }
            Write(test, "strategies.csv", csv.ToString());

            // The top level's automatic reach must cover whatever system is loaded.
            var never = measured.Where(b => b.OpenedBy == 0).Select(b => $"{b.Name} ({Num(b.Best)})").ToArray();
            test.Check(never.Length == 0, $"every body comes within reach of some level (top {Num(settings.Level(settings.LevelCount).Reach)}) " +
                                          string.Join(", ", never));

            if (!targets)
            {
                test.Note("planet pack: no targets");
                yield break;
            }
            test.Begin("balance: stock targets");
            CheckTargets(test, table, measured, results, science,
                trackingStation, settings);
        }

        private static void CheckTargets(TestContext test, BalanceSky table, IList<BalanceBody> measured,
            IDictionary<string, StrategyResult> results, IDictionary<string, double> science, double[] trackingStation,
            SkywatchSettings settings)
        {
            var top = settings.LevelCount;
            var byName = table.Bodies.ToDictionary(b => b.Name);
            Func<int, List<BalanceBody>> opened = level => measured.Where(b => b.OpenedBy == level).ToList();
            Func<IEnumerable<BalanceBody>, string> names = bodies => string.Join(", ", bodies.Select(b => b.Name).ToArray());

            for (var level = 2; level <= top; level++)
            {
                var set = opened(level);
                test.Note($"level {level} opens: {names(set)}");

                var empty = 0;
                for (var d = 0; d < table.Days; d++)
                {
                    var any = set.Any(b =>
                    {
                        var s = table.Samples[b.Name][d];
                        var m = Magnitude.Rounded(Magnitude.Apparent(byName[b.Name].Radius, s.ObserverDistance,
                            s.StarDistance, table.HomeOrbitRadius, settings.Theta0Arcseconds));
                        return m.HasValue && m.Value <= settings.Level(level).Reach;
                    });
                    if (!any) empty++;
                }
                test.Check(empty == 0, $"E1 level {level}: days with nothing new within reach: {empty}/{table.Days}");

                var blind = results["blind" + level];
                var informed = results["informed" + level];
                test.Check(informed.MeanSurveys <= blind.MeanSurveys / 2,
                    $"E2 level {level}: informed {Num(informed.MeanSurveys)} surveys, blind {Num(blind.MeanSurveys)} " +
                    $"(at most {Num(blind.MeanSurveys / 2)})");
                var steady = set.Where(b => !b.InHomeSystem && b.WithinReach[level - 1] >= 1);
                test.Check(blind.SteadyInTime >= blind.Runs * 0.9,
                    $"E3 level {level}: blind finds the always-visible ({names(steady)}) within " +
                    $"{BalanceSimulator.BlindLimit} surveys in {blind.SteadyInTime}/{blind.Runs} runs");
                var timed = set.Where(b => b.WithinReach[level - 1] > 0.05 && b.WithinReach[level - 1] < 0.95).ToList();
                test.Check(timed.Count > 0, $"E4 level {level}: bodies where timing matters: {names(timed)}");
            }

            // E5: every body comes within reach of the highest level at least once in every home year.
            var yearDays = table.Days / (double)MeasuredYears;
            foreach (var body in measured)
            {
                var gap = 0;
                var longest = 0;
                for (var d = 0; d < table.Days; d++)
                {
                    var s = table.Samples[body.Name][d];
                    var m = Magnitude.Rounded(Magnitude.Apparent(byName[body.Name].Radius, s.ObserverDistance,
                        s.StarDistance, table.HomeOrbitRadius, settings.Theta0Arcseconds));
                    gap = m.HasValue && m.Value <= settings.Level(top).Reach ? 0 : gap + 1;
                    longest = Math.Max(longest, gap);
                }
                test.Check(longest <= yearDays,
                    $"E5 {body.Name}: longest {longest} days beyond reach {Num(settings.Level(top).Reach)} " +
                    $"(at most {Num(yearDays)})");
            }

            for (var level = 1; level < top; level++)
            {
                var reach = settings.Level(level).Reach;
                var announced = opened(level + 1).Where(b => b.Best - reach <= settings.FaintSignalWindow).ToList();
                test.Check(announced.Count > 0,
                    $"E6 level {level}: announced by {names(announced)}; the next level opens " +
                    string.Join(", ", opened(level + 1).Select(b => $"{b.Name} ({Num(b.Best)})").ToArray()));
            }

            for (var level = 2; level <= top; level++)
            {
                var price = Modified(settings.Level(level).UpgradeFunds);
                var station = level - 1 < trackingStation.Length ? trackingStation[level - 1] : 0;
                test.Check(price < station, $"G level {level}: {Num(price)} funds, Tracking Station {Num(station)}");
                var total = opened(level).Sum(b => settings.ScienceBase * science[b.Name]);
                test.Check(settings.Level(level).UpgradeScience <= total / 2,
                    $"H level {level}: {Num(settings.Level(level).UpgradeScience)} science, opens {Num(total)} " +
                    $"(at most {Num(total / 2)})");
            }
        }

        private static Dictionary<string, double> ScienceValues(IList<BalanceBody> measured)
        {
            var result = new Dictionary<string, double>();
            foreach (var body in measured)
            {
                var values = Body(body.Name).scienceValues;
                result[body.Name] = values != null ? values.InSpaceHighDataValue : SettingsLoader.Current.DefaultScienceValue;
            }
            return result;
        }

        /// <summary>A funds price as the game would take it: difficulty and strategies applied.</summary>
        private static double Modified(double price)
        {
            var amount = price * HighLogic.CurrentGame.Parameters.Career.FundsLossMultiplier;
            var query = CurrencyModifierQuery.RunQuery(TransactionReasons.StructureConstruction, -(float)amount, 0f, 0f);
            return -query.GetTotal(Currency.Funds);
        }

        /// <summary>Upgrade costs by level index (1 = to level 2), as stock shows them.</summary>
        private static double[] TrackingStationPrices()
        {
            ScenarioUpgradeableFacilities.ProtoUpgradeable station;
            if (!ScenarioUpgradeableFacilities.protoUpgradeables.TryGetValue("SpaceCenter/TrackingStation", out station) ||
                station.facilityRefs == null || station.facilityRefs.Count == 0)
                return new double[0];
            return station.facilityRefs[0].UpgradeLevels.Select(l => Modified(l.levelCost)).ToArray();
        }

        private static void WriteSamples(TestContext test, BalanceSky table, SkywatchSettings settings,
            IList<string> sampled, int days)
        {
            var radius = table.Bodies.ToDictionary(b => b.Name, b => b.Radius);
            var csv = new StringBuilder("day,body,magnitude,sector\n");
            for (var d = 0; d < days; d++)
            {
                foreach (var name in sampled)
                {
                    var s = table.Samples[name][d];
                    var m = Magnitude.Rounded(Magnitude.Apparent(radius[name], s.ObserverDistance, s.StarDistance,
                        table.HomeOrbitRadius, settings.Theta0Arcseconds));
                    csv.Append(d).Append(',').Append(name).Append(',').Append(m.HasValue ? Num(m.Value) : "")
                        .Append(',').Append(s.Sector).Append('\n');
                }
            }
            Write(test, "magnitudes.csv", csv.ToString());
        }

        private static void WriteBodies(TestContext test, IList<BalanceBody> measured,
            IDictionary<string, double> science, SkywatchSettings settings)
        {
            var csv = new StringBuilder("body,best,worst,openedBy,S,discoveryScience,reputation");
            for (var level = 1; level <= settings.LevelCount; level++) csv.Append(",withinLevel").Append(level);
            csv.Append('\n');
            foreach (var body in measured)
            {
                csv.Append(body.Name).Append(',').Append(Num(body.Best)).Append(',').Append(Num(body.Worst)).Append(',')
                    .Append(body.OpenedBy).Append(',').Append(Num(science[body.Name])).Append(',')
                    .Append(Num(settings.ScienceBase * science[body.Name])).Append(',')
                    .Append(Num(settings.ReputationBase * science[body.Name]));
                foreach (var share in body.WithinReach) csv.Append(',').Append(Num(share));
                csv.Append('\n');
            }
            Write(test, "bodies.csv", csv.ToString());
        }

        /// <summary>Observe and Study days per body per level, at the body's best magnitude.</summary>
        private static void WriteDurations(TestContext test, IList<BalanceBody> measured, SkywatchSettings settings,
            Sky sky)
        {
            var csv = new StringBuilder("body,level,observeDays,studyDays\n");
            foreach (var body in measured)
            {
                for (var level = 1; level <= settings.LevelCount; level++)
                {
                    var l = settings.Level(level);
                    var margin = l.Reach - body.Best;
                    if (margin < 0) continue;
                    var study = ActivityRules.StudyDays(Sky.Period(Body(body.Name)), Sky.Period(sky.HomePlanet), margin,
                        l.Speed, settings, out _);
                    csv.Append(body.Name).Append(',').Append(level).Append(',')
                        .Append(Num(ActivityRules.ObserveDays(margin, l.Speed, settings))).Append(',')
                        .Append(Num(study)).Append('\n');
                }
            }
            Write(test, "durations.csv", csv.ToString());
        }

        private static void Write(TestContext test, string file, string text) =>
            File.WriteAllText(Path.Combine(test.OutputDirectory, file), text);
    }
}
#endif
