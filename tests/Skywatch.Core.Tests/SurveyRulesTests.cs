using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-survey-surroundings, tests 5-12, 18 and 19, with invented systems.</summary>
    public class SurveyRulesTests
    {
        private static readonly SkywatchSettings Settings = SkywatchSettings.Defaults;
        private const string Ksc = "ksc-observatory";

        private static SurveyInstrument Instrument(string id, double reach, int capacity, double speed = 1) =>
            new SurveyInstrument(id, new ObservationCapability(reach, speed, capacity, ObservationTypes.WideFieldSurvey));

        // ---- Home planet and surroundings (test 5) ----

        private static List<BodyDescriptor> HomeOrbitsStar() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Ciro", null, false, true),
            new BodyDescriptor("Rhode", "Ciro", true, false, radius: 600000, semiMajorAxis: 1.36e10),
            new BodyDescriptor("Pico", "Rhode", false, false, radius: 200000, semiMajorAxis: 1.2e7),
            new BodyDescriptor("Luma", "Rhode", false, false, radius: 60000, semiMajorAxis: 4.7e7),
            new BodyDescriptor("Gael", "Ciro", false, false, radius: 320000, semiMajorAxis: 2.0e10),
            new BodyDescriptor("Iota", "Gael", false, false, radius: 130000, semiMajorAxis: 3.2e6),
        };

        [Fact]
        public void Home_planet_orbiting_a_star_heads_its_surroundings()
        {
            var bodies = HomeOrbitsStar();
            var system = new HomeSystem(new BodyHierarchy(bodies), bodies);

            Assert.Equal("Rhode", system.PlanetOf("Rhode"));
            Assert.Equal(new[] { "Rhode", "Pico", "Luma" }, system.Surroundings("Rhode"));
            Assert.Equal("Ciro", system.StarOf("Luma"));
        }

        [Fact]
        public void Home_world_that_is_a_moon_has_its_parent_as_home_planet()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Gael", "Ciro", false, false, semiMajorAxis: 9e9),
                new BodyDescriptor("Rhode", "Gael", true, false),
                new BodyDescriptor("Iota", "Gael", false, false),
            };
            var system = new HomeSystem(new BodyHierarchy(bodies), bodies);

            Assert.Equal("Gael", system.PlanetOf("Rhode"));
            Assert.Equal(new[] { "Gael", "Rhode", "Iota" }, system.Surroundings("Gael"));
        }

        [Fact]
        public void Home_planet_without_moons_has_only_itself_and_stars_have_no_planet()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Brasa", "Ciro", false, false, isStar: true),
                new BodyDescriptor("Orla", "Brasa", false, false),
            };
            var system = new HomeSystem(new BodyHierarchy(bodies), bodies);

            Assert.Equal(new[] { "Rhode" }, system.Surroundings("Rhode"));
            Assert.Null(system.PlanetOf("Ciro"));
            Assert.Null(system.PlanetOf("Brasa"));
            Assert.Equal("Orla", system.PlanetOf("Orla"));
            Assert.Equal("Brasa", system.StarOf("Orla"));
        }

        // ---- Body targets (tests 6, 7) ----

        private static (DiscoveryLedger ledger, BodyHierarchy hierarchy, HomeSystem system) Setup(List<BodyDescriptor> bodies)
        {
            var hierarchy = new BodyHierarchy(bodies);
            var ledger = new DiscoveryLedger();
            DiscoverySetup.Initialize(ledger, hierarchy, bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults, false, null);
            return (ledger, hierarchy, new HomeSystem(hierarchy, bodies));
        }

        private static IDictionary<string, BodySnapshot> Snapshots(params (string body, double toObserver, double toStar)[] items) =>
            items.ToDictionary(i => i.body,
                i => new BodySnapshot(i.body, i.toStar, new Dictionary<string, double> { { Ksc, i.toObserver } }));

        [Fact]
        public void Only_eligible_bodies_of_the_region_become_candidates()
        {
            var bodies = HomeOrbitsStar();
            var (ledger, hierarchy, system) = Setup(bodies);
            // Defaults: Ciro, Rhode and Pico (most prominent moon) Characterized; Luma, Gael, Iota Unknown.
            ledger.ForceSet("Iota", DiscoveryState.Characterized); // a moon of an Unknown planet

            var targets = BodyTargets.Build(ledger, hierarchy, system, system.Bodies.Select(b => b.Name).ToList(),
                "Rhode", new HashSet<string>(), Snapshots(), new[] { Instrument(Ksc, 1, 1) }, 1.36e10, Settings);
            var eligible = targets.Where(t => t.Eligible).Select(t => t.Id).ToArray();

            Assert.Equal(new[] { "Luma", "Gael" }, eligible);
        }

        [Fact]
        public void Moon_of_an_Unknown_planet_and_bodies_with_vessels_are_never_candidates()
        {
            var bodies = HomeOrbitsStar();
            var (ledger, hierarchy, system) = Setup(bodies);

            var targets = BodyTargets.Build(ledger, hierarchy, system, system.Bodies.Select(b => b.Name).ToList(),
                "Rhode", new HashSet<string> { "Luma" }, Snapshots(), new[] { Instrument(Ksc, 1, 1) }, 1.36e10, Settings);

            Assert.False(targets.Single(t => t.Id == "Iota").Eligible);
            Assert.False(targets.Single(t => t.Id == "Luma").Eligible);
            Assert.False(targets.Single(t => t.Id == "Rhode").Eligible);
            Assert.False(targets.Single(t => t.Id == "Ciro").Eligible);
        }

        [Fact]
        public void Moon_bonus_only_when_the_parent_is_visible_as_Characterized()
        {
            var bodies = HomeOrbitsStar();
            var (ledger, hierarchy, system) = Setup(bodies);
            ledger.ForceSet("Gael", DiscoveryState.Surveyed);

            var targets = BodyTargets.Build(ledger, hierarchy, system, system.Bodies.Select(b => b.Name).ToList(),
                "Rhode", null, Snapshots(), new[] { Instrument(Ksc, 1, 1) }, 1.36e10, Settings);

            Assert.Equal(Settings.MoonBonus, targets.Single(t => t.Id == "Luma").Bonus);   // home planet Characterized
            Assert.Equal(0, targets.Single(t => t.Id == "Iota").Bonus);                    // Gael only Surveyed
            Assert.Equal(0, targets.Single(t => t.Id == "Gael").Bonus);                    // a planet, not a moon
        }

        // ---- Survey evaluation (tests 3, 8-12, 18, 19) ----

        private static SurveyTarget T(string id, int order, double magnitude, double bonus = 0) =>
            new SurveyTarget(id, "body", order, true, bonus: bonus).WithMagnitude(Ksc, magnitude);

        private static ISurveyRegion All(params SurveyTarget[] targets) => new TargetSetRegion("test", targets.Select(t => t.Id));

        private static ulong SeedWhereAllPass(IEnumerable<string> ids, double chance)
        {
            for (ulong seed = 1; seed < 100000; seed++)
            {
                if (ids.All(id => StableHash.Roll(seed, id) < chance)) return seed;
            }
            throw new System.InvalidOperationException("no seed");
        }

        [Fact]
        public void Reach_is_a_hard_maximum_in_a_survey()
        {
            var target = T("Faint", 1, 1.01, bonus: 100);
            for (ulong seed = 1; seed < 200; seed++)
            {
                var outcome = SurveyRules.Evaluate(new[] { target }, All(target), new[] { Instrument(Ksc, 1, 3) }, seed, Settings);
                Assert.Empty(outcome.Confirmed);
            }
        }

        [Fact]
        public void Stars_in_the_region_are_always_within_reach()
        {
            var star = new SurveyTarget("Brasa", "body", 1, true, alwaysWithinReach: true);
            var seed = SeedWhereAllPass(new[] { "Brasa" }, 0.95);
            var outcome = SurveyRules.Evaluate(new[] { star }, All(star), new[] { Instrument(Ksc, -50, 1) }, seed, Settings);

            Assert.Single(outcome.Confirmed);
            Assert.Null(outcome.Confirmed[0].Magnitude);
        }

        [Fact]
        public void Same_seed_same_result_regardless_of_order_and_different_seeds_differ()
        {
            var targets = Enumerable.Range(1, 30).Select(i => T("Body" + i, i, 0.8)).ToArray(); // margin 0.2: chance 0.545
            var instruments = new[] { Instrument(Ksc, 1, 30) };

            var a = SurveyRules.Evaluate(targets, All(targets), instruments, 42, Settings).Confirmed.Select(c => c.Id).OrderBy(x => x).ToArray();
            var b = SurveyRules.Evaluate(targets.Reverse().ToArray(), All(targets), instruments, 42, Settings).Confirmed.Select(c => c.Id).OrderBy(x => x).ToArray();
            var c2 = SurveyRules.Evaluate(targets, All(targets), instruments, 43, Settings).Confirmed.Select(c => c.Id).OrderBy(x => x).ToArray();

            Assert.Equal(a, b);
            Assert.NotEqual(a, c2);
        }

        [Fact]
        public void Hash_gives_fixed_values()
        {
            Assert.Equal(0xcbf29ce484222325UL, StableHash.Fnv1a(""));
            Assert.Equal(0xaf63dc4c8601ec8cUL, StableHash.Fnv1a("a"));
            Assert.Equal(StableHash.Roll(7, "Luma"), StableHash.Roll(7, "Luma"));
            var roll = StableHash.Roll(StableHash.ActivitySeed(123, 1), "Luma");
            Assert.InRange(roll, 0, 0.9999999999);
        }

        [Fact]
        public void Capacity_confirms_the_brightest_and_counts_the_rest()
        {
            var targets = new[] { T("Dim", 1, -1), T("Bright", 2, -9), T("Mid", 3, -5), T("Mid2", 4, -5) };
            var seed = SeedWhereAllPass(targets.Select(t => t.Id), 0.95);

            var outcome = SurveyRules.Evaluate(targets, All(targets), new[] { Instrument(Ksc, 1, 2) }, seed, Settings);

            Assert.Equal(new[] { "Bright", "Mid" }, outcome.Confirmed.Select(c => c.Id)); // tie Mid/Mid2 keeps order
            Assert.Equal(2, outcome.MoreDetected);
        }

        [Fact]
        public void Faint_signals_from_near_misses_and_failed_rolls()
        {
            var instruments = new[] { Instrument(Ksc, 1, 1) };
            var near = T("Near", 1, 2.5);   // 1.5 beyond reach
            var far = T("Far", 2, 3.5);     // 2.5 beyond reach
            Assert.True(SurveyRules.Evaluate(new[] { near }, All(near), instruments, 1, Settings).FaintSignals);
            Assert.False(SurveyRules.Evaluate(new[] { far }, All(far), instruments, 1, Settings).FaintSignals);

            var risky = T("Risky", 3, 1); // margin 0: chance 0.5
            ulong failing = 1;
            while (StableHash.Roll(failing, "Risky") < 0.5) failing++;
            var outcome = SurveyRules.Evaluate(new[] { risky }, All(risky), instruments, failing, Settings);
            Assert.Empty(outcome.Confirmed);
            Assert.True(outcome.FaintSignals);
        }

        [Fact]
        public void Groups_add_speeds_and_take_the_best_reach_and_capacity()
        {
            var weak = Instrument("weak", 1, 1, speed: 1);
            var strong = Instrument("strong", 6, 3, speed: 0.5);
            var group = new[] { weak, strong };
            Assert.Equal(1.5, InstrumentGroup.TotalSpeed(group));
            Assert.Equal(6, InstrumentGroup.BestReach(group));
            Assert.Equal(3, InstrumentGroup.BestCapacity(group));

            // Only the strong member sees this target.
            var target = new SurveyTarget("Deep", "body", 1, true).WithMagnitude("weak", 4).WithMagnitude("strong", 4);
            var seed = SeedWhereAllPass(new[] { "Deep" }, 0.95);
            Assert.Single(SurveyRules.Evaluate(new[] { target }, All(target), group, seed, Settings).Confirmed);
            Assert.Empty(SurveyRules.Evaluate(new[] { target }, All(target), new[] { weak }, seed, Settings).Confirmed);
        }

        [Fact]
        public void Another_target_kind_goes_through_the_same_rules()
        {
            // An invented second kind: fixed magnitude, no parent, its own state.
            var anomaly = new SurveyTarget("anomaly-7", "anomaly", 1, true).WithMagnitude(Ksc, -8);
            var body = T("Luma", 2, -6);
            var beyond = new SurveyTarget("anomaly-9", "anomaly", 3, true).WithMagnitude(Ksc, 5);
            var seed = SeedWhereAllPass(new[] { "anomaly-7", "Luma" }, 0.95);

            var outcome = SurveyRules.Evaluate(new[] { body, anomaly, beyond }, All(body, anomaly, beyond),
                new[] { Instrument(Ksc, 1, 1) }, seed, Settings);

            Assert.Equal(new[] { "anomaly-7" }, outcome.Confirmed.Select(c => c.Id)); // brightest across both kinds
            Assert.Equal(1, outcome.MoreDetected);
        }

        [Fact]
        public void Another_region_kind_gives_the_same_result_and_outside_targets_are_never_candidates()
        {
            var bodies = HomeOrbitsStar();
            var (ledger, hierarchy, system) = Setup(bodies);
            var snapshots = Snapshots(("Luma", 4.7e7, 1.36e10), ("Gael", 1e10, 2.0e10));
            var instruments = new[] { Instrument(Ksc, 1, 3) };
            var surroundings = system.Surroundings("Rhode");
            var targets = BodyTargets.Build(ledger, hierarchy, system, system.Bodies.Select(b => b.Name).ToList(),
                "Rhode", null, snapshots, instruments, 1.36e10, Settings);
            var seed = SeedWhereAllPass(new[] { "Luma", "Gael" }, 0.95);

            var viaSurroundings = SurveyRules.Evaluate(targets, new TargetSetRegion("surroundings", surroundings), instruments, seed, Settings);
            var viaOther = SurveyRules.Evaluate(targets, new TargetSetRegion("other", new[] { "Luma", "Pico", "Rhode" }), instruments, seed, Settings);

            Assert.Equal(new[] { "Luma" }, viaSurroundings.Confirmed.Select(c => c.Id));
            Assert.Equal(viaSurroundings.Confirmed.Select(c => c.Id), viaOther.Confirmed.Select(c => c.Id));
            Assert.DoesNotContain(viaSurroundings.Confirmed, c => c.Id == "Gael"); // outside the surroundings
        }

        [Fact]
        public void Stock_like_level_1_never_confirms_a_planet()
        {
            var bodies = HomeOrbitsStar();
            var (ledger, hierarchy, system) = Setup(bodies);
            var instruments = new[] { Instrument(Ksc, Settings.Level(1).Reach, Settings.Level(1).Capacity) };
            var targets = BodyTargets.Build(ledger, hierarchy, system, system.Bodies.Select(b => b.Name).ToList(),
                "Rhode", null, Snapshots(("Luma", 4.7e7, 1.36e10), ("Gael", 6e9, 2.0e10)), instruments, 1.36e10, Settings);
            var region = new TargetSetRegion("surroundings", system.Surroundings("Rhode"));

            for (ulong seed = 1; seed < 100; seed++)
                Assert.DoesNotContain(SurveyRules.Evaluate(targets, region, instruments, seed, Settings).Confirmed, c => c.Id == "Gael");
        }
    }
}
