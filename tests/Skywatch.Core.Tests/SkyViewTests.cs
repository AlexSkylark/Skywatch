using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-sky-sectors, tests 9 to 15, on the invented system of <see cref="SkySectorTests"/>.</summary>
    public class SkyViewTests
    {
        private const string Ksc = "ksc";

        private static (DiscoveryLedger, BodyHierarchy, List<BodyDescriptor>) World()
        {
            var bodies = SkySectorTests.System();
            var hierarchy = new BodyHierarchy(bodies);
            var ledger = new DiscoveryLedger();
            DiscoverySetup.Initialize(ledger, hierarchy, bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults, false, null);
            return (ledger, hierarchy, bodies);
        }

        // ---- Faint companions (test 9) ----

        private static CompanionRequest Request(DiscoveryLedger ledger, Dictionary<string, double> now,
            Dictionary<string, double> best = null, string vessel = null)
        {
            var bodies = SkySectorTests.System();
            var hierarchy = new BodyHierarchy(bodies);
            return new CompanionRequest
            {
                Ledger = ledger,
                Hierarchy = hierarchy,
                System = new HomeSystem(hierarchy, bodies),
                HomeWorld = "Rhode",
                BodiesWithVessels = vessel != null ? new[] { vessel } : null,
                MagnitudeNow = (parent, child) => now.TryGetValue(child, out var m) ? m : (double?)null,
                MagnitudeAtBest = (parent, child) =>
                    best != null && best.TryGetValue(child, out var m) ? m : (double?)null,
                Reach = 4,
                Window = 2,
            };
        }

        private static Dictionary<string, double> Iota(double magnitude) =>
            new Dictionary<string, double> { { "Iota", magnitude } };

        [Theory]
        [InlineData(3.9, CompanionSign.Companions)]
        [InlineData(5.5, CompanionSign.Traces)]
        [InlineData(6.5, CompanionSign.None)]
        public void The_sign_follows_the_reach_and_the_window(double magnitude, CompanionSign expected)
        {
            var (ledger, _, _) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);

            Assert.Equal(expected, FaintCompanions.Evaluate("Gael", Request(ledger, Iota(magnitude))));
        }

        [Fact]
        public void A_child_within_reach_only_at_the_parents_best_counts()
        {
            var (ledger, _, _) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);

            Assert.Equal(CompanionSign.Companions,
                FaintCompanions.Evaluate("Gael", Request(ledger, Iota(9), Iota(3))));
        }

        [Fact]
        public void A_resolved_parent_or_a_child_with_a_vessel_gives_nothing()
        {
            var (ledger, _, _) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Resolved);
            Assert.Equal(CompanionSign.None, FaintCompanions.Evaluate("Gael", Request(ledger, Iota(1))));

            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);
            Assert.Equal(CompanionSign.None,
                FaintCompanions.Evaluate("Gael", Request(ledger, Iota(1), vessel: "Iota")));
        }

        [Fact]
        public void A_moon_of_a_moon_counts_for_the_moon_only()
        {
            var (ledger, _, _) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);
            ledger.TryAdvance("Iota", DiscoveryState.Surveyed);
            ledger.TryAdvance("Nix", DiscoveryState.Surveyed);
            var request = Request(ledger, new Dictionary<string, double> { { "Mote", 1 } });

            Assert.Equal(CompanionSign.None, FaintCompanions.Evaluate("Gael", request));
            Assert.Equal(CompanionSign.Companions, FaintCompanions.Evaluate("Nix", request));
        }

        [Fact]
        public void The_home_world_has_companions_for_its_hidden_moon_and_the_root_has_none()
        {
            var (ledger, _, _) = World();
            var request = Request(ledger, new Dictionary<string, double> { { "Luma", 0 }, { "Gael", 0 } });

            Assert.Equal(CompanionSign.Companions, FaintCompanions.Evaluate("Rhode", request));
            Assert.Equal(CompanionSign.None, FaintCompanions.Evaluate("Ciro", request));
        }

        [Theory]
        [InlineData(CompanionSign.None, CompanionSign.Companions, CompanionSign.Companions)]
        [InlineData(CompanionSign.Traces, CompanionSign.None, CompanionSign.Traces)]
        [InlineData(CompanionSign.Traces, CompanionSign.Companions, CompanionSign.Companions)]
        [InlineData(CompanionSign.None, CompanionSign.None, CompanionSign.None)]
        public void The_surroundings_take_the_strongest_sign_of_the_system(CompanionSign planet, CompanionSign moon,
            CompanionSign expected)
        {
            var signs = new Dictionary<string, CompanionSign>
            {
                { "Rhode", planet }, { "Luma", moon }, { "Gael", CompanionSign.Companions },
            };

            // Gael is outside the system, and a body without a sign says nothing.
            Assert.Equal(expected, FaintCompanions.Surroundings(signs, new[] { "Rhode", "Luma", "Unlisted" }));
        }

        [Fact]
        public void Signs_cover_every_listed_body_and_only_companions_are_marked()
        {
            var (ledger, _, _) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);

            var signs = FaintCompanions.Signs(new[] { "Gael", "Rhode" },
                Request(ledger, new Dictionary<string, double> { { "Iota", 5.5 }, { "Luma", 0 } }));

            Assert.Equal(CompanionSign.Traces, signs["Gael"]);
            Assert.Equal(CompanionSign.Companions, signs["Rhode"]);
            Assert.Equal(new[] { "Rhode" }, FaintCompanions.Marked(signs));
        }

        // ---- Observe report (test 10) ----

        private static ActivityReport ObserveReport(CompanionSign sign)
        {
            var activity = new Activity(1, ActivityKinds.Observe, "",
                new[] { new SurveyInstrument(Ksc, new ObservationCapability(4, 1, 1, ObservationTypes.All)) }, 0, 10, 3)
            {
                TargetBody = "Gael",
            };
            return ActivityReport.ForBody(activity, false, "Ciro", true, 1, null, false, sign);
        }

        [Fact]
        public void The_observe_report_keeps_what_it_saw_around_the_body()
        {
            var state = new ObservatoryState(1);
            state.AddReport(ObserveReport(CompanionSign.Traces));
            state.AddReport(ObserveReport(CompanionSign.NotRecorded));

            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(state.Export(), 2, new[] { Ksc }, warnings);

            Assert.Empty(warnings);
            Assert.Equal(CompanionSign.NotRecorded, loaded.Log[0].Companions);
            Assert.Equal(CompanionSign.Traces, loaded.Log[1].Companions);
        }

        // ---- History (test 11) ----

        private static ActivityReport SurveyReport(string kind, string region, double ut, bool faint = false, int more = 0,
            params string[] found) =>
            new ActivityReport(ut, kind, region, new[] { Ksc },
                found.Select(f => new ReportLine(f, "Ciro", 1)).ToList(), more, faint, 4,
                found.Length > 0 ? ReportOutcome.Discovery : ReportOutcome.NothingNew, 0, 0);

        [Fact]
        public void A_completed_survey_updates_its_region_once_and_others_not_at_all()
        {
            var state = new ObservatoryState(1);
            var instrument = new SurveyInstrument(Ksc, new ObservationCapability(4, 1, 1, ObservationTypes.All));
            var activity = state.Start(ActivityKinds.SurveySector, "3", new[] { instrument }, 0, 4, 100);

            Assert.Null(state.History.Get("sector-3")); // a running or cancelled survey counts nothing
            if (state.Remove(activity)) state.AddReport(SurveyReport(activity.Kind, activity.Region, 400, true, 0, "Gael"));
            if (state.Remove(activity)) state.AddReport(SurveyReport(activity.Kind, activity.Region, 400));
            state.AddReport(ObserveReport(CompanionSign.None));

            var record = state.History.Get("sector-3");
            Assert.Equal(1, record.Surveys);
            Assert.Equal(new[] { "Gael" }, record.Confirmed);
            Assert.True(record.HasHint);
            Assert.Equal(1, state.History.Count);
        }

        [Fact]
        public void History_round_trips_and_skips_bad_entries()
        {
            var state = new ObservatoryState(1);
            state.AddReport(SurveyReport(ActivityKinds.SurveySurroundings, "Rhode", 100, false, 2, "Pico", "Luma"));
            state.AddReport(SurveyReport(ActivityKinds.SurveySurroundings, "Rhode", 200));
            var node = state.Export();
            var history = node.NodesNamed(RegionHistory.NodeName).Single();
            history.AddNode(new DataNode("REGION").Add("id", "sector-9").Add("ut", "1").Add("reach", "1").Add("surveys", "1"));
            history.AddNode(new DataNode("REGION").Add("id", "sector-2").Add("ut", "soon"));

            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(node, 2, new[] { Ksc }, warnings);

            Assert.Equal(2, warnings.Count);
            Assert.Equal(1, loaded.History.Count);
            var record = loaded.History.Get(SectorKeys.Surroundings);
            Assert.Equal(2, record.Surveys);
            Assert.True(record.NothingNew);
            Assert.Equal(200, record.UT);
        }

        [Fact]
        public void The_history_line_counts_whole_days_and_names_only_known_bodies()
        {
            var (ledger, hierarchy, _) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Resolved);
            var history = new RegionHistory();
            history.Record(SurveyReport(ActivityKinds.SurveySector, "3", 100, false, 1, "Gael", "Vesper"));

            var line = history.Line("sector-3", ledger, hierarchy, 100 + 2.9 * 50, 50);

            Assert.Equal(2, line.DaysAgo);
            Assert.Equal(new[] { "Gael" }, line.Names);
            Assert.True(line.MoreDetected);
            Assert.False(line.NothingNew);
            Assert.Null(history.Line("sector-4", ledger, hierarchy, 0, 50));
        }

        [Fact]
        public void A_sector_activity_with_an_invalid_sector_is_dropped()
        {
            var state = new ObservatoryState(1);
            var instrument = new SurveyInstrument(Ksc, new ObservationCapability(4, 1, 1, ObservationTypes.All));
            state.Start(ActivityKinds.SurveySector, "9", new[] { instrument }, 0, 4, 100);

            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(state.Export(), 2, new[] { Ksc }, warnings);

            Assert.Empty(loaded.Activities);
            Assert.Contains("sector", Assert.Single(warnings));
        }

        [Fact]
        public void The_capability_snapshot_remembers_sectors()
        {
            var state = new ObservatoryState(1);
            var instrument = new SurveyInstrument(Ksc, new ObservationCapability(4, 1, 1, ObservationTypes.All));
            state.Start(ActivityKinds.SurveySector, "2", new[] { instrument }, 0, 4, 100);

            var loaded = ObservatoryState.Load(state.Export(), 2, new[] { Ksc }, new List<string>());

            Assert.True(loaded.Activities[0].Instruments[0].Capability.Supports(ObservationTypes.SectorSurvey));
        }

        // ---- Strip (test 12) ----

        private static SkyInput Input(DiscoveryLedger ledger, BodyHierarchy hierarchy, List<BodyDescriptor> bodies,
            bool sectorsOpen = true, ICollection<string> companions = null, RegionHistory history = null) =>
            new SkyInput
            {
                Ledger = ledger,
                Hierarchy = hierarchy,
                Descriptors = bodies,
                Map = SkySectorTests.Map(),
                SectorsOpen = sectorsOpen,
                Companions = companions,
                History = history,
            };

        [Fact]
        public void The_strip_has_only_known_bodies_outside_the_home_system()
        {
            var (ledger, hierarchy, bodies) = World();
            var strip = SkyStrip.Build(Input(ledger, hierarchy, bodies));

            Assert.Equal(new[] { "Ciro" }, strip.Marks.Select(m => m.Name));
            Assert.Equal(MarkShape.Star, strip.Marks[0].Shape);
            Assert.Equal(new[] { "Pico" }, strip.HomeMoons.Select(m => m.Name));
            Assert.Equal(180, strip.AntiStar.Value, 6);

            ledger.TryAdvance("Gael", DiscoveryState.Resolved);
            ledger.TryAdvance("Vesper", DiscoveryState.Surveyed);
            ledger.TryAdvance("Luma", DiscoveryState.Resolved);
            strip = SkyStrip.Build(Input(ledger, hierarchy, bodies));

            Assert.Equal(MarkShape.Hollow, strip.Mark("Gael").Shape);
            Assert.Equal(MarkShape.Filled, strip.Mark("Vesper").Shape);
            Assert.Equal(100.0 / 360, strip.Mark("Gael").Fraction, 6);
            Assert.Null(strip.Mark("Rhode"));
            Assert.Null(strip.Mark("Pico"));
            Assert.Null(strip.Mark("Iota"));
            Assert.Equal(new[] { "Pico", "Luma" }, strip.HomeMoons.Select(m => m.Name));
        }

        [Fact]
        public void A_level_without_sectors_shows_the_star_only()
        {
            var (ledger, hierarchy, bodies) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);

            var strip = SkyStrip.Build(Input(ledger, hierarchy, bodies, sectorsOpen: false));

            Assert.Equal(new[] { "Ciro" }, strip.Marks.Select(m => m.Name));
            Assert.Null(strip.AntiStar);
        }

        [Fact]
        public void Moon_marks_stop_at_six_and_count_known_moons_only()
        {
            var bodies = SkySectorTests.System();
            for (var i = 0; i < 8; i++)
                bodies.Add(new BodyDescriptor("Extra" + i, "Gael", false, false, radius: 1000, semiMajorAxis: 1e7 + i));
            var hierarchy = new BodyHierarchy(bodies);
            var ledger = new DiscoveryLedger();
            DiscoverySetup.Initialize(ledger, hierarchy, bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults, false, null);
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);
            for (var i = 0; i < 7; i++) ledger.TryAdvance("Extra" + i, DiscoveryState.Resolved);
            var positions = SkySectorTests.Positions();
            var input = Input(ledger, hierarchy, bodies);
            input.Map = SkySectorTests.Map(bodies, positions);

            var gael = SkyStrip.Build(input).Mark("Gael");

            Assert.Equal(6, gael.DrawnMoons);
            Assert.Equal(1, gael.MoreMoons);
            Assert.DoesNotContain(gael.Moons, m => m.Name == "Extra7");
        }

        [Theory]
        [InlineData(0, new int[0])]
        [InlineData(1, new[] { 1 })]
        [InlineData(2, new[] { 2 })]
        [InlineData(3, new[] { 3 })]
        [InlineData(4, new[] { 2, 2 })]
        [InlineData(5, new[] { 3, 2 })]
        [InlineData(6, new[] { 3, 3 })]
        [InlineData(7, new[] { 3, 2, 2 })]
        public void Moon_marks_go_in_rows_of_two_or_three(int count, int[] rows)
        {
            Assert.Equal(rows, SkyStrip.MoonRows(count));
        }

        [Fact]
        public void Hints_mark_the_sectors_and_the_home_cell()
        {
            var (ledger, hierarchy, bodies) = World();
            var history = new RegionHistory();
            history.Record(SurveyReport(ActivityKinds.SurveySector, "3", 1, true));
            history.Record(SurveyReport(ActivityKinds.SurveySector, "4", 1));
            history.Record(SurveyReport(ActivityKinds.SurveySurroundings, "Rhode", 1, false, 1));

            var strip = SkyStrip.Build(Input(ledger, hierarchy, bodies, history: history));

            Assert.True(strip.SectorHint(3));
            Assert.False(strip.SectorHint(4));
            Assert.True(strip.HomeHint);
        }

        [Fact]
        public void Colliding_names_alternate_between_the_two_rows()
        {
            var labels = new[] { new StripLabel(100, 40, 2), new StripLabel(110, 40, 3), new StripLabel(300, 40, 5) };

            var placed = StripLabels.Place(labels, 400, 7);

            Assert.Equal(new[] { true, true, true }, placed.Select(l => l.Drawn));
            Assert.Equal(new[] { 0, 1, 0 }, placed.Select(l => l.Row));
        }

        [Fact]
        public void The_selected_sector_is_placed_first_and_names_without_room_go_to_the_tooltip()
        {
            var labels = new[]
            {
                new StripLabel(100, 40, 2), new StripLabel(110, 40, 2), new StripLabel(125, 40, 3),
            };

            var other = StripLabels.Place(labels, 400, 7);
            var selected = StripLabels.Place(labels, 400, 3);

            Assert.Equal(new[] { true, true, false }, other.Select(l => l.Drawn));
            Assert.Equal(new[] { true, false, true }, selected.Select(l => l.Drawn));
            Assert.Equal(0, selected[2].Row);
        }

        [Fact]
        public void The_starfield_is_fixed_and_dimmer_than_any_marker()
        {
            var first = Starfield.Generate(200);
            var second = Starfield.Generate(200);

            Assert.Equal(200, first.Count);
            Assert.Equal(first.Select(s => (s.X, s.Y, s.Alpha, s.Size)), second.Select(s => (s.X, s.Y, s.Alpha, s.Size)));
            Assert.All(first, s =>
            {
                Assert.InRange(s.X, 0, 1);
                Assert.InRange(s.Y, 0, 1);
                Assert.InRange(s.Alpha, Starfield.MinAlpha, Starfield.MaxAlpha);
                Assert.InRange(s.Size, 1, Starfield.MaxSize);
            });
            Assert.True(Starfield.MaxAlpha < 0.5);
            // The smallest body marker is a moon mark, several units wide.
            Assert.True(Starfield.MaxSize <= 2);
        }

        [Fact]
        public void Names_stay_inside_the_strip()
        {
            var placed = StripLabels.Place(new[] { new StripLabel(2, 40, 1), new StripLabel(399, 40, 8) }, 400, 1);

            Assert.Equal(0, placed[0].Left);
            Assert.Equal(360, placed[1].Left);
        }

        [Fact]
        public void Names_sit_next_to_their_dots_and_never_on_each_other()
        {
            var marks = new[] { new NamedMark(50, 50, 4, 30, 12), new NamedMark(60, 50, 4, 30, 12) };

            var placed = MarkLabels.Place(marks, 120, 100);

            Assert.Equal(54, placed[0].Value.Top);          // under its dot
            Assert.Equal(34, placed[1].Value.Top);          // over it, the place below being taken
            Assert.False(placed[0].Value.Overlaps(placed[1].Value));
        }

        [Fact]
        public void A_name_without_room_is_left_to_the_tooltip()
        {
            var marks = new[] { new NamedMark(20, 10, 4, 30, 12) };

            var placed = MarkLabels.Place(marks, 40, 20, new[] { new LabelBox(0, 0, 40, 20) });

            Assert.Null(placed[0]);
        }

        [Fact]
        public void The_home_planet_is_seen_from_above_with_its_known_moons_in_their_directions()
        {
            var (ledger, hierarchy, bodies) = World();
            var positions = new Dictionary<string, SkyVector>
            {
                { "Ciro", new SkyVector(5, 0, 0) },
                { "Rhode", new SkyVector(0, 0, 0) },
                { "Luma", new SkyVector(0, 1e7, 0) },
            };
            var input = Input(ledger, hierarchy, bodies);
            input.Map = SkySectorTests.Map(bodies, positions);
            SkyVector? Position(string n) => positions.TryGetValue(n, out var p) ? p : (SkyVector?)null;

            Assert.Empty(EyepieceView.Build(input, "Rhode", Position).Moons); // the moon is still Unknown
            ledger.TryAdvance("Luma", DiscoveryState.Resolved);
            var view = EyepieceView.Build(input, "Rhode", Position);

            Assert.True(view.FromAbove);
            var moon = Assert.Single(view.Moons);
            Assert.Equal("Luma", moon.Name);
            Assert.True(moon.Hollow);
            Assert.Equal(0, moon.X, 6);
            Assert.True(moon.Y > 0.5);
            Assert.Null(EyepieceView.Build(input, "Luma", Position));
        }

        [Fact]
        public void One_or_two_moons_keep_their_side_in_the_eyepiece()
        {
            var apart = EyepieceSpacing.Schematic(new[] { -0.01, 0.4 });
            Assert.True(apart[0].X < 0 && apart[0].Y > 0);
            Assert.True(apart[1].X > 0 && apart[1].Y < 0);

            var together = EyepieceSpacing.Schematic(new[] { 0.6, 0.1 });
            Assert.True(together[0].X > 0 && together[0].Y > 0);
            Assert.True(together[1].X > 0 && together[1].Y < 0);
            Assert.True(Radius(together[0]) < Radius(together[1]));      // orbit order, not apparent offset

            var alone = EyepieceSpacing.Schematic(new[] { -0.3 })[0];
            Assert.True(alone.X < 0 && alone.Y > 0);
            Assert.Equal(0.75, Radius(alone), 6);
        }

        [Fact]
        public void Many_moons_are_spread_all_around_in_orbit_order()
        {
            var places = EyepieceSpacing.Schematic(new double[] { 0.1, 0.1, 0.1, 0.1, 0.1 });

            var radii = places.Select(Radius).ToList();
            Assert.Equal(radii.OrderBy(r => r), radii);
            Assert.All(places, p => Assert.True(Radius(p) <= 1.000001));
            var angles = places.Select(p => System.Math.Atan2(p.Y, p.X) * 180 / System.Math.PI)
                .Select(a => (a + 360) % 360).OrderBy(a => a).ToList();
            for (var i = 0; i < angles.Count; i++)
            {
                var gap = (angles[(i + 1) % angles.Count] - angles[i] + 360) % 360;
                Assert.InRange(gap, 40, 140);
            }
        }

        private static double Radius(EyepiecePlace p) => System.Math.Sqrt(p.X * p.X + p.Y * p.Y);

        // ---- Eyepiece (test 13) ----

        [Fact]
        public void Moons_appear_left_and_right_of_their_planet_scaled_by_the_outermost_known_one()
        {
            var (ledger, hierarchy, bodies) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);
            ledger.TryAdvance("Iota", DiscoveryState.Resolved);
            // Seen from Rhode at the origin of this test, Gael is along +x, so "increasing longitude" is +y.
            var positions = new Dictionary<string, SkyVector>
            {
                { "Ciro", new SkyVector(5, 0, 0) },
                { "Rhode", new SkyVector(0, 0, 0) },
                { "Gael", new SkyVector(1e10, 0, 0) },
                { "Iota", new SkyVector(1e10, 3.2e6, 0) },
                { "Nix", new SkyVector(1e10 - 8e6, 0, 0) },
            };
            var input = Input(ledger, hierarchy, bodies);
            input.Map = SkySectorTests.Map(bodies, positions);
            SkyVector? Position(string n) => positions.TryGetValue(n, out var p) ? p : (SkyVector?)null;

            var view = EyepieceView.Build(input, "Gael", Position);
            Assert.Equal(new[] { "Iota" }, view.Moons.Select(m => m.Name)); // Nix is Unknown: no dot
            Assert.Equal(EyepieceView.OutermostAt, view.Moons[0].X, 6);

            ledger.TryAdvance("Nix", DiscoveryState.Resolved);
            view = EyepieceView.Build(input, "Nix", Position);
            Assert.Equal("Gael", view.Planet);
            Assert.Equal(EyepieceView.OutermostAt * 3.2 / 8, view.Moons[0].X, 6);
            Assert.Equal(0, view.Moons[1].X, 6); // in line with the planet
            Assert.True(view.Moons[1].Highlighted);

            positions["Iota"] = new SkyVector(1e10, -3.2e6, 0);
            Assert.True(EyepieceView.Build(input, "Gael", Position).Moons[0].X < 0);
        }

        [Fact]
        public void No_eyepiece_for_the_home_system_the_root_or_unknown_bodies()
        {
            var (ledger, hierarchy, bodies) = World();
            var input = Input(ledger, hierarchy, bodies);

            Assert.Null(EyepieceView.Build(input, "Pico", n => null));
            Assert.Null(EyepieceView.Build(input, "Ciro", n => null));
            Assert.Null(EyepieceView.Build(input, "Gael", n => null));
        }

        // ---- Sector report (test 14) ----

        [Fact]
        public void A_sector_report_keeps_its_sector_and_reach_through_the_save()
        {
            var state = new ObservatoryState(1);
            state.AddReport(SurveyReport(ActivityKinds.SurveySector, "3", 100));

            var loaded = ObservatoryState.Load(state.Export(), 2, new[] { Ksc }, new List<string>());

            var report = loaded.Log[0];
            Assert.Equal(3, SectorKeys.ParseRegion(report.Region));
            Assert.Equal(90, SectorGrid.Start(3));
            Assert.Equal(135, SectorGrid.End(3));
            Assert.Equal(4, report.Reach);
            Assert.Equal(ReportOutcome.NothingNew, report.Outcome);
        }

        // ---- Known here (test 15) ----

        [Fact]
        public void Known_here_lists_planets_with_their_known_moons_and_companions()
        {
            var (ledger, hierarchy, bodies) = World();
            ledger.TryAdvance("Gael", DiscoveryState.Surveyed);
            ledger.TryAdvance("Nix", DiscoveryState.Resolved);
            ledger.TryAdvance("Iota", DiscoveryState.Resolved);

            var strip = SkyStrip.Build(Input(ledger, hierarchy, bodies, companions: new[] { "Gael" }));
            var planets = strip.PlanetsIn(3);

            Assert.Equal(new[] { "Gael" }, planets.Select(p => p.Name));
            Assert.True(planets[0].Companions);
            Assert.Equal(new[] { "Iota", "Nix" }, planets[0].Moons.Select(m => m.Name));
            Assert.Empty(strip.PlanetsIn(4));
            Assert.Equal(new[] { "Ciro" }, strip.StarsIn(1).Select(m => m.Name));
        }
    }
}
