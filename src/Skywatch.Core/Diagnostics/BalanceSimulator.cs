#if DEBUG
using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Settings;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Diagnostics
{
    /// <summary>One body on one sampled day, as the game's orbits give it.</summary>
    public struct BalanceSample
    {
        public double ObserverDistance;
        public double StarDistance;

        /// <summary>0 for the home system.</summary>
        public int Sector;

        /// <summary>The window says "best ... in N days" for this body.</summary>
        public bool ShowsBest;

        /// <summary>Days until that best.</summary>
        public double BestInDays;
    }

    /// <summary>The sampled sky: one entry per body per game day from time 0.</summary>
    public sealed class BalanceSky
    {
        public IList<BodyDescriptor> Bodies { get; set; }
        public string HomeWorld { get; set; }
        public double HomeOrbitRadius { get; set; }

        /// <summary>Days the targets are measured on; the samples may go further for the simulated players.</summary>
        public int Days { get; set; }

        public Dictionary<string, BalanceSample[]> Samples { get; } =
            new Dictionary<string, BalanceSample[]>(StringComparer.Ordinal);

        /// <summary>The root star's sector on each sampled day.</summary>
        public int[] StarSector { get; set; }
    }

    public sealed class BalanceBody
    {
        public string Name { get; set; }
        public double Best { get; set; } = double.PositiveInfinity;
        public double Worst { get; set; } = double.NegativeInfinity;

        /// <summary>Share of the measured days within reach, per level (index 0 = level 1).</summary>
        public double[] WithinReach { get; set; }

        /// <summary>
        /// The first level that can find it: reaches it on some day and, outside the home system, surveys sectors.
        /// 0 if none does.
        /// </summary>
        public int OpenedBy { get; set; }

        public bool InHomeSystem { get; set; }
        public SortedSet<int> Sectors { get; } = new SortedSet<int>();
    }

    public sealed class StrategyResult
    {
        public int Runs { get; set; }
        public double MeanSurveys { get; set; }

        /// <summary>Runs that found everything the level opens.</summary>
        public int Completed { get; set; }

        /// <summary>
        /// Runs that found every always-visible body of the level within <see cref="BalanceSimulator.BlindLimit"/>
        /// surveys.
        /// </summary>
        public int SteadyInTime { get; set; }

        /// <summary>For each body the level opens: the runs that found it.</summary>
        public Dictionary<string, int> Found { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>
    /// The balancing measurement (docs/specs/v0.1-sky-sectors.md, "Balancing"): which bodies each level opens, and how
    /// many surveys a blind and an informed player need, using the real survey rules and rolls. Observe and Study are
    /// taken as done as soon as a body is found. Development builds only.
    /// </summary>
    public static class BalanceSimulator
    {
        public const int MaxSurveys = 64;
        public const int BlindLimit = 16;
        private const double SkipDays = 30;
        private const string Instrument = "ksc-observatory";

        public static IList<BalanceBody> Measure(BalanceSky sky, SkywatchSettings settings)
        {
            var hierarchy = new BodyHierarchy(sky.Bodies);
            var system = new HomeSystem(hierarchy, sky.Bodies);
            var home = new HashSet<string>(system.Surroundings(system.PlanetOf(sky.HomeWorld)), StringComparer.Ordinal);
            var result = new List<BalanceBody>();
            foreach (var body in sky.Bodies)
            {
                if (body.Name == sky.HomeWorld || hierarchy.GetParent(body.Name) == null ||
                    !sky.Samples.TryGetValue(body.Name, out var samples))
                    continue;

                var measured = new BalanceBody
                {
                    Name = body.Name,
                    InHomeSystem = home.Contains(body.Name),
                    WithinReach = new double[settings.LevelCount],
                };
                var star = system.IsStar(body.Name);
                for (var day = 0; day < sky.Days; day++)
                {
                    if (samples[day].Sector > 0) measured.Sectors.Add(samples[day].Sector);
                    var magnitude = star ? double.NegativeInfinity : MagnitudeOf(sky, body, samples[day], settings);
                    if (!magnitude.HasValue) continue;
                    measured.Best = Math.Min(measured.Best, magnitude.Value);
                    measured.Worst = Math.Max(measured.Worst, magnitude.Value);
                    for (var level = 1; level <= settings.LevelCount; level++)
                    {
                        if (magnitude.Value <= settings.Level(level).Reach) measured.WithinReach[level - 1] += 1;
                    }
                }
                for (var level = settings.LevelCount; level >= 1; level--)
                {
                    measured.WithinReach[level - 1] /= Math.Max(1, sky.Days);
                    var searchable = measured.InHomeSystem || settings.Level(level).Sectors;
                    if (searchable && measured.WithinReach[level - 1] > 0) measured.OpenedBy = level;
                }
                result.Add(measured);
            }
            return result;
        }

        private static double? MagnitudeOf(BalanceSky sky, BodyDescriptor body, BalanceSample sample,
            SkywatchSettings settings) =>
            Magnitude.Rounded(Magnitude.Apparent(body.Radius, sample.ObserverDistance, sample.StarDistance,
                sky.HomeOrbitRadius, settings.Theta0Arcseconds));

        /// <summary>Runs one strategy at one level from <paramref name="runs"/> start days spread over the sample.</summary>
        public static StrategyResult Play(BalanceSky sky, IList<BalanceBody> measured, int level, bool informed,
            int runs, SkywatchSettings settings)
        {
            var result = new StrategyResult { Runs = runs };
            var wanted = new List<string>();
            var steady = new List<string>();
            foreach (var body in measured)
            {
                if (body.InHomeSystem || body.OpenedBy != level) continue;
                wanted.Add(body.Name);
                if (body.WithinReach[level - 1] >= 1) steady.Add(body.Name);
            }

            double total = 0;
            for (var run = 0; run < runs; run++)
            {
                var player = new Player(sky, measured, level, run, settings);
                var start = (double)run * sky.Days / runs;
                var surveys = informed ? player.Informed(start, wanted) : player.Blind(start, wanted);
                total += surveys;
                if (player.Found(wanted)) result.Completed++;
                foreach (var name in wanted)
                {
                    result.Found.TryGetValue(name, out var found);
                    result.Found[name] = found + (player.FoundAt.ContainsKey(name) ? 1 : 0);
                }
                var inTime = true;
                foreach (var name in steady)
                    inTime &= player.FoundAt.TryGetValue(name, out var at) && at <= BlindLimit;
                if (inTime) result.SteadyInTime++;
            }
            result.MeanSurveys = runs > 0 ? total / runs : 0;
            return result;
        }

        private sealed class Player
        {
            private readonly BalanceSky _sky;
            private readonly SkywatchSettings _settings;
            private readonly BodyHierarchy _hierarchy;
            private readonly HomeSystem _system;
            private readonly DiscoveryLedger _ledger = new DiscoveryLedger();
            private readonly SurveyInstrument _instrument;
            private readonly int _run;
            private readonly double _duration;
            private int _surveys;

            public Player(BalanceSky sky, IList<BalanceBody> measured, int level, int run, SkywatchSettings settings)
            {
                _sky = sky;
                _settings = settings;
                _run = run;
                _hierarchy = new BodyHierarchy(sky.Bodies);
                _system = new HomeSystem(_hierarchy, sky.Bodies);
                DiscoverySetup.Initialize(_ledger, _hierarchy, sky.Bodies, sky.HomeWorld, GameModeKind.Career,
                    Options.GameOptions.Defaults, false, null);
                // What the lower levels open has been found already.
                foreach (var body in measured)
                {
                    if (body.OpenedBy > 0 && body.OpenedBy < level)
                        DiscoveryVisibility.Reveal(_ledger, _hierarchy, body.Name, DiscoveryState.Characterized, "balance");
                }
                var l = settings.Level(level);
                _instrument = new SurveyInstrument(Instrument,
                    new ObservationCapability(l.Reach, l.Speed, l.Capacity, ObservationTypes.All));
                _duration = settings.SurveyBaseDays / l.Speed;
            }

            /// <summary>The survey number that found each body.</summary>
            public Dictionary<string, int> FoundAt { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

            public bool Found(IList<string> names)
            {
                foreach (var name in names)
                {
                    if (_ledger.Get(name) == DiscoveryState.Unknown) return false;
                }
                return true;
            }

            public int Blind(double day, IList<string> wanted)
            {
                while (_surveys < MaxSurveys && !Found(wanted))
                {
                    Survey(_surveys % SectorGrid.Count + 1, ref day);
                }
                return _surveys;
            }

            public int Informed(double day, IList<string> wanted)
            {
                var visited = new HashSet<int>();
                var emptyUntil = new Dictionary<int, double>();
                var visits = new List<KeyValuePair<double, string>>();
                // What is already known shows its faint companions as soon as the level is bought.
                foreach (var body in _sky.Bodies) Plan(body.Name, day, visits);
                while (_surveys < MaxSurveys && !Found(wanted))
                {
                    int sector;
                    if (visits.Count > 0)
                    {
                        var next = visits[0];
                        visits.RemoveAt(0);
                        day = Math.Max(day, next.Key);
                        sector = At(next.Value, day).Sector;
                    }
                    else
                    {
                        sector = Choose(day, visited, emptyUntil);
                        if (sector == 0)
                        {
                            if (visited.Count > 0) visited.Clear();
                            else day += 1;
                            continue;
                        }
                    }
                    if (sector == 0) continue;

                    visited.Add(sector);
                    var outcome = Survey(sector, ref day);
                    if (outcome.Confirmed.Count == 0 && !outcome.FaintSignals && outcome.MoreDetected == 0)
                        emptyUntil[sector] = day + SkipDays;
                    else
                        emptyUntil.Remove(sector);

                    foreach (var found in outcome.Confirmed) Plan(found.Id, day, visits);
                }
                return _surveys;
            }

            /// <summary>A body with faint companions gets a survey of its sector at its best, or now if near it.</summary>
            private void Plan(string body, double day, List<KeyValuePair<double, string>> visits)
            {
                if (!_sky.Samples.ContainsKey(body)) return;
                var sample = At(body, day);
                if (sample.Sector == 0) return;
                var wait = sample.ShowsBest ? sample.BestInDays : 0;
                if (!HasCompanions(body, day, wait)) return;
                visits.Add(new KeyValuePair<double, string>(day + wait, body));
                visits.Sort((a, b) => a.Key.CompareTo(b.Key));
            }

            /// <summary>Opposite the star first, then the star's sector and its neighbours, then the others.</summary>
            private int Choose(double day, ICollection<int> visited, IDictionary<int, double> emptyUntil)
            {
                var star = _sky.StarSector[Index(day, _sky.StarSector.Length)];
                var opposite = Turn(star, SectorGrid.Count / 2);
                var order = new List<int> { opposite, star, Turn(star, -1), Turn(star, 1) };
                for (var i = 1; i < SectorGrid.Count; i++) order.Add(Turn(opposite, i));
                foreach (var sector in order)
                {
                    if (visited.Contains(sector)) continue;
                    if (emptyUntil.TryGetValue(sector, out var until) && day < until) continue;
                    return sector;
                }
                return 0;
            }

            private static int Turn(int sector, int steps) =>
                ((sector - 1 + steps) % SectorGrid.Count + SectorGrid.Count) % SectorGrid.Count + 1;

            private bool HasCompanions(string body, double day, double bestInDays)
            {
                var request = new CompanionRequest
                {
                    Ledger = _ledger,
                    Hierarchy = _hierarchy,
                    System = _system,
                    HomeWorld = _sky.HomeWorld,
                    MagnitudeNow = (parent, child) => MagnitudeAt(child, day),
                    MagnitudeAtBest = (parent, child) => MagnitudeAt(child, day + bestInDays),
                    Reach = _instrument.Capability.Reach,
                    Window = _settings.FaintSignalWindow,
                };
                return FaintCompanions.Evaluate(body, request) == CompanionSign.Companions;
            }

            private double? MagnitudeAt(string body, double day) =>
                _system.Descriptor(body) != null && _sky.Samples.ContainsKey(body)
                    ? MagnitudeOf(_sky, _system.Descriptor(body), At(body, day), _settings)
                    : null;

            private SurveyOutcome Survey(int sector, ref double day)
            {
                _surveys++;
                day += _duration;
                var region = new List<string>();
                var snapshots = new Dictionary<string, BodySnapshot>(StringComparer.Ordinal);
                foreach (var body in _sky.Bodies)
                {
                    if (!_sky.Samples.ContainsKey(body.Name)) continue;
                    var sample = At(body.Name, day);
                    if (sample.Sector != sector) continue;
                    region.Add(body.Name);
                    snapshots[body.Name] = new BodySnapshot(body.Name, sample.StarDistance,
                        new Dictionary<string, double> { { Instrument, sample.ObserverDistance } });
                }
                var instruments = new[] { _instrument };
                var targets = BodyTargets.Build(_ledger, _hierarchy, _system, region, _sky.HomeWorld, null, snapshots,
                    instruments, _sky.HomeOrbitRadius, _settings);
                var outcome = SurveyRules.Evaluate(targets, new TargetSetRegion("balance", region), instruments,
                    StableHash.ActivitySeed((ulong)_run + 1, _surveys), _settings);
                foreach (var found in outcome.Confirmed)
                {
                    _ledger.TryAdvance(found.Id, DiscoveryState.Characterized);
                    FoundAt[found.Id] = _surveys;
                }
                return outcome;
            }

            private BalanceSample At(string body, double day)
            {
                var samples = _sky.Samples[body];
                return samples[Index(day, samples.Length)];
            }

            private static int Index(double day, int length) => (int)(Math.Round(day) % length);
        }
    }
}
#endif
