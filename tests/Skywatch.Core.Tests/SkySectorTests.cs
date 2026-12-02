using System;
using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Levels;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-sky-sectors, tests 1 to 8, with invented systems.</summary>
    public class SkySectorTests
    {
        internal static SkyVector At(double degrees, double radius = 1, double height = 0) =>
            new SkyVector(radius * Math.Cos(degrees * Math.PI / 180), radius * Math.Sin(degrees * Math.PI / 180), height);

        private static readonly SkyVector Up = new SkyVector(0, 0, 1);
        private static readonly SkyVector X = new SkyVector(1, 0, 0);

        internal static SkyFrame Frame() => SkyFrame.Create(Up, X, X);

        /// <summary>
        /// Ciro (root) with Rhode (home: moons Pico, Luma), Gael (moons Iota, Nix; Nix has Mote), Vesper, and a second
        /// star Brasa with Orla.
        /// </summary>
        internal static List<BodyDescriptor> System() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Ciro", null, false, true, radius: 2.6e8),
            new BodyDescriptor("Rhode", "Ciro", true, false, radius: 600000, semiMajorAxis: 1.36e10),
            new BodyDescriptor("Pico", "Rhode", false, false, radius: 200000, semiMajorAxis: 1.2e7),
            new BodyDescriptor("Luma", "Rhode", false, false, radius: 60000, semiMajorAxis: 4.7e7),
            new BodyDescriptor("Gael", "Ciro", false, false, radius: 320000, semiMajorAxis: 2.0e10),
            new BodyDescriptor("Iota", "Gael", false, false, radius: 130000, semiMajorAxis: 3.2e6),
            new BodyDescriptor("Nix", "Gael", false, false, radius: 50000, semiMajorAxis: 8.0e6),
            new BodyDescriptor("Mote", "Nix", false, false, radius: 5000, semiMajorAxis: 100000),
            new BodyDescriptor("Vesper", "Ciro", false, false, radius: 700000, semiMajorAxis: 9.8e9),
            new BodyDescriptor("Brasa", "Ciro", false, false, radius: 1e8, semiMajorAxis: 9e11, isStar: true),
            new BodyDescriptor("Orla", "Brasa", false, false, radius: 500000, semiMajorAxis: 1e10),
        };

        /// <summary>Positions: Ciro at the origin, Rhode at (-1, 0, 0), so Ciro is at longitude 0 seen from Rhode.</summary>
        internal static Dictionary<string, SkyVector> Positions() => new Dictionary<string, SkyVector>
        {
            { "Ciro", new SkyVector(0, 0, 0) },
            { "Rhode", new SkyVector(-1, 0, 0) },
            { "Pico", new SkyVector(-1, 0.01, 0) },
            { "Luma", new SkyVector(-1, -0.02, 0) },
            { "Gael", new SkyVector(-1, 0, 0) + At(100, 2) },
            { "Iota", new SkyVector(-1, 0, 0) + At(140, 2) },
            { "Nix", new SkyVector(-1, 0, 0) + At(101, 2) },
            { "Mote", new SkyVector(-1, 0, 0) + At(101, 2) },
            { "Vesper", new SkyVector(-1, 0, 0) + At(20, 0.7) },
            { "Brasa", new SkyVector(-1, 0, 0) + At(200, 50) },
            { "Orla", new SkyVector(-1, 0, 0) + At(250, 50) },
        };

        internal static SectorMap Map(List<BodyDescriptor> bodies = null, Dictionary<string, SkyVector> positions = null,
            string home = "Rhode")
        {
            bodies = bodies ?? System();
            positions = positions ?? Positions();
            var hierarchy = new BodyHierarchy(bodies);
            return new SectorMap(hierarchy, new HomeSystem(hierarchy, bodies), home, Frame(),
                name => positions.TryGetValue(name, out var p) ? p : (SkyVector?)null);
        }

        // ---- Longitude (test 1) ----

        [Fact]
        public void Longitude_starts_at_the_reference_axis_and_grows_with_the_home_planet()
        {
            var frame = Frame();

            Assert.Equal(0, frame.Longitude(X), 6);
            Assert.Equal(90, frame.Longitude(new SkyVector(0, 1, 0)), 6);
            Assert.Equal(90, frame.Longitude(new SkyVector(0, 5, 30)), 6);
            Assert.Equal(0, frame.Longitude(new SkyVector(0, 0, 1)), 6);
            Assert.Equal(0, frame.Longitude(new SkyVector(0, 0, 0)), 6);
            Assert.Equal(0, frame.Longitude(new SkyVector(double.NaN, 1, 0)), 6);
        }

        [Fact]
        public void A_retrograde_home_orbit_still_puts_a_quarter_orbit_ahead_at_90_degrees()
        {
            // The normal points down, so "ahead" is toward -y.
            var frame = SkyFrame.Create(new SkyVector(0, 0, -1), X, X);

            Assert.Equal(90, frame.Longitude(new SkyVector(0, -1, 0)), 6);
        }

        // ---- Zero fallback (test 2) ----

        [Fact]
        public void A_reference_axis_perpendicular_to_the_ecliptic_falls_back_to_the_home_position_at_time_zero()
        {
            var normal = new SkyVector(1, 0, 0);
            var atTimeZero = new SkyVector(0, 3, 0);
            var first = SkyFrame.Create(normal, X, atTimeZero);
            var second = SkyFrame.Create(normal, X, atTimeZero);

            Assert.Equal(0, first.Longitude(new SkyVector(0, 1, 0)), 6);
            Assert.Equal(90, first.Longitude(new SkyVector(0, 0, 1)), 6);
            Assert.Equal(first.Longitude(new SkyVector(0.3, 0.5, 0.2)), second.Longitude(new SkyVector(0.3, 0.5, 0.2)));
        }

        [Fact]
        public void No_normal_means_no_frame()
        {
            Assert.Null(SkyFrame.Create(new SkyVector(0, 0, 0), X, X));
        }

        // ---- Sectors (test 3) ----

        [Theory]
        [InlineData(0, 1)]
        [InlineData(44.99, 1)]
        [InlineData(45, 2)]
        [InlineData(359.99, 8)]
        [InlineData(360, 1)]
        [InlineData(-10, 8)]
        [InlineData(-1e-15, 1)]
        [InlineData(double.NaN, 1)]
        public void Sector_borders_belong_to_the_higher_sector(double longitude, int sector)
        {
            Assert.Equal(sector, SectorGrid.Of(longitude));
        }

        // ---- Whole systems and the home system (tests 4, 5) ----

        [Fact]
        public void A_moon_is_in_its_planets_sector_whatever_its_own_direction()
        {
            var map = Map();

            Assert.Equal(3, map.SectorOf("Gael"));
            Assert.Equal(3, map.SectorOf("Iota")); // its own direction is at 140°, sector 4
            Assert.Equal(3, map.SectorOf("Mote"));
            Assert.Equal(new[] { "Gael", "Iota", "Nix", "Mote" }, map.BodiesIn(3));
        }

        [Fact]
        public void The_home_system_is_in_no_sector_and_other_stars_and_their_planets_are()
        {
            var map = Map();

            Assert.Null(map.SectorOf("Rhode"));
            Assert.Null(map.SectorOf("Pico"));
            Assert.Equal(1, map.SectorOf("Ciro"));
            Assert.Equal(5, map.SectorOf("Brasa"));
            Assert.Equal(6, map.SectorOf("Orla"));
            Assert.Equal("Orla", map.SystemBody("Orla"));
        }

        [Fact]
        public void A_home_world_that_is_a_moon_keeps_its_whole_family_out_of_the_sectors()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Gael", "Ciro", false, false, semiMajorAxis: 9e9),
                new BodyDescriptor("Rhode", "Gael", true, false),
                new BodyDescriptor("Iota", "Gael", false, false),
                new BodyDescriptor("Vesper", "Ciro", false, false),
            };
            var map = Map(bodies, Positions());

            Assert.Equal("Gael", map.HomePlanet);
            Assert.Null(map.SectorOf("Gael"));
            Assert.Null(map.SectorOf("Iota"));
            Assert.NotNull(map.SectorOf("Vesper"));
        }

        // ---- Candidates (test 6) ----

        private static readonly SkywatchSettings Settings = SkywatchSettings.Defaults;

        private static DiscoveryLedger Ledger(List<BodyDescriptor> bodies)
        {
            var ledger = new DiscoveryLedger();
            DiscoverySetup.Initialize(ledger, new BodyHierarchy(bodies), bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults, false, null);
            return ledger;
        }

        private static IList<SurveyTarget> Targets(DiscoveryLedger ledger, int sector)
        {
            var bodies = System();
            var hierarchy = new BodyHierarchy(bodies);
            var system = new HomeSystem(hierarchy, bodies);
            var instruments = new[] { Instrument() };
            var region = Map().BodiesIn(sector);
            var snapshots = region.ToDictionary(b => b,
                b => new BodySnapshot(b, 1.4e10, new Dictionary<string, double> { { "ksc", 5e8 } }));
            return BodyTargets.Build(ledger, hierarchy, system, region, "Rhode", null, snapshots, instruments, 1.36e10, Settings);
        }

        private static SurveyInstrument Instrument() =>
            new SurveyInstrument("ksc", new ObservationCapability(30, 1, 10, ObservationTypes.All));

        private static IList<string> Eligible(IList<SurveyTarget> targets) =>
            targets.Where(t => t.Eligible).Select(t => t.Id).ToList();

        [Fact]
        public void A_sector_survey_finds_planets_first_and_moons_only_after_the_planet_is_surveyed()
        {
            var ledger = Ledger(System());
            Assert.Equal(new[] { "Gael" }, Eligible(Targets(ledger, 3)));

            ledger.TryAdvance("Gael", DiscoveryState.Resolved);
            Assert.Empty(Eligible(Targets(ledger, 3)));

            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);
            var targets = Targets(ledger, 3);
            Assert.Equal(new[] { "Iota", "Nix" }, Eligible(targets));
            Assert.Equal(0, targets.First(t => t.Id == "Iota").Bonus);

            ledger.TryAdvance("Gael", DiscoveryState.Characterized);
            Assert.Equal(Settings.MoonBonus, Targets(ledger, 3).First(t => t.Id == "Iota").Bonus);
        }

        [Fact]
        public void Only_the_surveyed_sector_and_never_the_home_system_is_confirmed()
        {
            var ledger = Ledger(System());
            var map = Map();
            var targets = new[] { 1, 3 }.SelectMany(s => Targets(ledger, s)).ToList();

            var outcome = SurveyRules.Evaluate(targets, new SectorRegion(1, map), new[] { Instrument() }, 5, Settings);

            Assert.All(outcome.Confirmed, c => Assert.Equal(1, map.SectorOf(c.Id)));
            Assert.DoesNotContain(outcome.Confirmed, c => c.Id == "Gael" || c.Id == "Pico");
            Assert.Empty(new SectorRegion(1, map).Contains(new SurveyTarget("Pico", "body", 0, true)) ? new[] { 1 } : new int[0]);
        }

        // ---- Start rules (test 7) ----

        [Fact]
        public void Reasons_are_checked_in_order()
        {
            var request = new SurveyRequest
            {
                Mode = GameModeKind.Sandbox, ObservatoryAvailable = false, IsSector = true, HasSectors = false,
                Busy = true, Cost = 10, Funds = 0,
            };
            Assert.Equal(SurveyBlock.DiscoveryOff, SurveyStartRules.Check(request));
            request.Mode = GameModeKind.Career;
            Assert.Equal(SurveyBlock.Unavailable, SurveyStartRules.Check(request));
            request.ObservatoryAvailable = true;
            Assert.Equal(SurveyBlock.NoSectors, SurveyStartRules.Check(request));
            request.HasSectors = true;
            Assert.Equal(SurveyBlock.Busy, SurveyStartRules.Check(request));
            request.Busy = false;
            Assert.Equal(SurveyBlock.NotEnoughFunds, SurveyStartRules.Check(request));
            request.Funds = 10;
            Assert.Equal(SurveyBlock.None, SurveyStartRules.Check(request));
        }

        [Fact]
        public void The_surroundings_never_need_sectors()
        {
            Assert.Equal(SurveyBlock.None,
                SurveyStartRules.Check(new SurveyRequest { Mode = GameModeKind.Career, IsSector = false }));
        }

        [Fact]
        public void Sectors_open_at_the_first_level_that_has_them()
        {
            var nodes = new[]
            {
                ObservatoryLevelsTests.Node(), ObservatoryLevelsTests.Node().Add("sectors", "false"),
                ObservatoryLevelsTests.Node(),
            };

            Assert.Equal(3, SurveyStartRules.FirstSectorLevel(ObservatoryLevelsTests.Load(nodes)));
            Assert.Equal(2, SurveyStartRules.FirstSectorLevel(Settings));
        }

        [Fact]
        public void Survey_cost_is_the_levels_and_free_outside_career()
        {
            Assert.Equal(1500, SurveyStartRules.Cost(GameModeKind.Career, 2, Settings, 1, GameOptions.Defaults));
            Assert.Equal(0, SurveyStartRules.Cost(GameModeKind.Science, 2, Settings, 1, GameOptions.Defaults));
        }

        // ---- Level list (test 8) ----

        [Fact]
        public void Sectors_default_to_off_on_level_1_and_on_afterwards()
        {
            var warnings = new List<string>();
            var s = ObservatoryLevelsTests.Load(new[]
            {
                ObservatoryLevelsTests.Node(), ObservatoryLevelsTests.Node(), ObservatoryLevelsTests.Node(),
                ObservatoryLevelsTests.Node(),
            }, warnings);

            Assert.Empty(warnings);
            Assert.Equal(new[] { false, true, true, false },
                Enumerable.Range(1, 4).Select(i => s.Level(i).Sectors));
        }

        [Fact]
        public void An_invalid_flag_falls_back_in_a_default_level_and_drops_a_later_one()
        {
            var warnings = new List<string>();
            var s = ObservatoryLevelsTests.Load(new[]
            {
                ObservatoryLevelsTests.Node(), ObservatoryLevelsTests.Node().Add("sectors", "maybe"),
                ObservatoryLevelsTests.Node(), ObservatoryLevelsTests.Node().Add("sectors", "maybe"),
            }, warnings);

            Assert.Equal(3, s.LevelCount);
            Assert.True(s.Level(2).Sectors);
            Assert.Contains(warnings, w => w.Contains("sectors"));
        }

        [Fact]
        public void The_upgrade_announces_sectors_when_the_next_level_turns_them_on()
        {
            Assert.Contains(LevelPurchase.Changes(Settings.Level(1), Settings.Level(2)),
                c => c.Feature == LevelFeature.Sectors);
            Assert.DoesNotContain(LevelPurchase.Changes(Settings.Level(2), Settings.Level(3)),
                c => c.Feature == LevelFeature.Sectors);
        }
    }
}
