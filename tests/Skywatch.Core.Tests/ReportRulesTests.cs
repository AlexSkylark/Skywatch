using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-survey-surroundings, "Reports" and tests 20-22, with invented systems.</summary>
    public class ReportRulesTests
    {
        private const string Ksc = "ksc-observatory";

        private static ReportLine Line(string body, double? magnitude = -2, double? margin = 3, bool parentIsStar = false) =>
            new ReportLine(body, "Rhode", magnitude, margin, parentIsStar);

        private static ActivityReport Report(IList<ReportLine> lines, ulong? seed, double ut = 1000, double reach = 1,
            ReportOutcome outcome = ReportOutcome.Discovery) =>
            new ActivityReport(ut, ActivityKinds.SurveySurroundings, "Rhode", null, lines, 0, false, reach, outcome, 0, 0,
                86400, seed);

        private static string Key(ReportVariants v) =>
            string.Join(";", v.Lines.Select(l => l == null ? "star" : $"{l.Seen}:{l.SeenIndex},{l.Orbit}:{l.OrbitIndex}")) +
            "|" + v.Closing;

        private static IList<ReportLine> Many(int count) =>
            Enumerable.Range(0, count).Select(i => Line("Body" + i)).ToList();

        // ---- Bands ----

        [Theory]
        [InlineData(0.0, 0.0, VariantSet.SeenNearLimit)]
        [InlineData(0.01, 0.99, VariantSet.SeenNearLimit)]
        [InlineData(0.0, 1.0, VariantSet.SeenClear)]
        [InlineData(-5.0, 6.0, VariantSet.SeenClear)]
        [InlineData(-5.1, 0.2, VariantSet.SeenVeryBright)]
        [InlineData(-5.1, 6.1, VariantSet.SeenVeryBright)]
        public void Band_comes_from_the_unrounded_margin_and_very_bright_wins(double magnitude, double margin, VariantSet expected)
        {
            Assert.Equal(expected, ReportRules.Band(magnitude, margin, 1));
        }

        [Fact]
        public void Without_a_stored_margin_the_band_falls_back_to_reach_minus_magnitude_then_clear()
        {
            Assert.Equal(VariantSet.SeenNearLimit, ReportRules.Band(0.01, null, 1));
            Assert.Equal(VariantSet.SeenClear, ReportRules.Band(0.0, null, 1));
            Assert.Equal(VariantSet.SeenClear, ReportRules.Band(0.5, null, null));
        }

        // ---- Order (test 20) ----

        [Fact]
        public void Order_keeps_brightness_and_only_moves_a_parent_ahead_of_its_own_moon()
        {
            var hierarchy = new BodyHierarchy(new[]
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Pico", "Rhode", false, false),
                new BodyDescriptor("Grain", "Pico", false, false),
                new BodyDescriptor("Luma", "Rhode", false, false),
            });
            ConfirmedTarget C(string id) => new ConfirmedTarget(id, 0);

            // A bright deep moon stays ahead of an unrelated, shallower, fainter one.
            Assert.Equal(new[] { "Grain", "Luma" },
                ReportRules.Order(new[] { C("Grain"), C("Luma") }, hierarchy).Select(c => c.Id));
            Assert.Equal(new[] { "Pico", "Grain", "Luma" },
                ReportRules.Order(new[] { C("Grain"), C("Luma"), C("Pico") }, hierarchy).Select(c => c.Id));
        }

        [Fact]
        public void Shuffled_survey_input_gives_an_identical_report()
        {
            var settings = SkywatchSettings.Defaults;
            var instrument = new SurveyInstrument(Ksc, new ObservationCapability(9, 1, 4, ObservationTypes.WideFieldSurvey));
            var targets = new[] { -8.0, 8.5, 2.0, -1.0 }
                .Select((m, i) => new SurveyTarget("Body" + i, "body", i, true).WithMagnitude(Ksc, m)).ToArray();
            var region = new TargetSetRegion("Rhode", targets.Select(t => t.Id));
            var hierarchy = new BodyHierarchy(new[] { new BodyDescriptor("Rhode", null, true, false) });

            string Run(IEnumerable<SurveyTarget> input, ulong seed)
            {
                var outcome = SurveyRules.Evaluate(input, region, new[] { instrument }, seed, settings);
                var lines = ReportRules.Order(outcome.Confirmed, hierarchy)
                    .Select(c => new ReportLine(c.Id, "Rhode", c.Magnitude, c.Margin)).ToList();
                return string.Join(",", lines.Select(l => l.BodyName)) + " " + Key(ReportRules.Choose(Report(lines, seed)));
            }

            for (ulong seed = 0; seed < 50; seed++)
            {
                Assert.Equal(Run(targets, seed), Run(targets.Reverse(), seed));
                Assert.Equal(Run(targets, seed), Run(new[] { targets[2], targets[0], targets[3], targets[1] }, seed));
            }
        }

        // ---- Variants ----

        [Fact]
        public void Same_report_gives_the_same_choices_and_the_seed_matters()
        {
            Assert.Equal(Key(ReportRules.Choose(Report(Many(3), 7))), Key(ReportRules.Choose(Report(Many(3), 7))));
            Assert.True(Enumerable.Range(0, 20).Select(s => Key(ReportRules.Choose(Report(Many(3), (ulong)s)))).Distinct().Count() > 1);
        }

        [Fact]
        public void Older_reports_derive_the_seed_from_their_time()
        {
            Assert.Equal(Key(ReportRules.Choose(Report(Many(2), null, ut: 500))),
                Key(ReportRules.Choose(Report(Many(2), null, ut: 500))));
            Assert.NotEqual(ReportRules.Seed(Report(Many(1), null, ut: 500)), ReportRules.Seed(Report(Many(1), null, ut: 501)));
            Assert.Equal(42UL, ReportRules.Seed(Report(Many(1), 42)));
        }

        [Fact]
        public void No_sentence_repeats_while_unused_ones_remain()
        {
            for (ulong seed = 0; seed < 500; seed++)
            {
                var lines = ReportRules.Choose(Report(Many(3), seed)).Lines;
                Assert.Equal(3, lines.Select(l => l.SeenIndex).Distinct().Count());
                Assert.Equal(3, lines.Select(l => l.OrbitIndex).Distinct().Count());
            }
        }

        [Fact]
        public void At_most_one_kerbal_part_in_all_body_lines()
        {
            var seenKerbal = false;
            var orbitKerbal = false;
            for (ulong seed = 0; seed < 500; seed++)
            {
                var lines = ReportRules.Choose(Report(Many(4), seed)).Lines;
                foreach (var l in lines)
                    Assert.False(ReportRules.IsKerbal(l.SeenIndex) && ReportRules.IsKerbal(l.OrbitIndex));
                Assert.True(lines.Count(l => ReportRules.IsKerbal(l.SeenIndex) || ReportRules.IsKerbal(l.OrbitIndex)) <= 1);
                seenKerbal |= lines.Any(l => ReportRules.IsKerbal(l.SeenIndex));
                orbitKerbal |= lines.Any(l => ReportRules.IsKerbal(l.OrbitIndex));
            }
            Assert.True(seenKerbal && orbitKerbal); // both parts can carry the joke
        }

        [Fact]
        public void More_lines_than_variants_reuse_the_least_used_one()
        {
            for (ulong seed = 0; seed < 200; seed++)
            {
                var lines = ReportRules.Choose(Report(Many(11), seed)).Lines;
                // Only the plain variants can be reused (one Kerbal part per report), so their uses stay balanced.
                foreach (var indices in new[] { lines.Select(l => l.SeenIndex), lines.Select(l => l.OrbitIndex) })
                {
                    var uses = Enumerable.Range(0, ReportRules.PlainVariants).Select(i => indices.Count(x => x == i)).ToArray();
                    Assert.InRange(uses.Max() - uses.Min(), 0, 1);
                }
            }
        }

        [Fact]
        public void Closing_uses_every_variant_across_seeds_and_ignores_the_lines()
        {
            var closings = new HashSet<int>();
            for (ulong seed = 0; seed < 200; seed++)
            {
                var closing = ReportRules.Choose(Report(Many(2), seed)).Closing;
                Assert.Equal(closing, ReportRules.Choose(Report(new List<ReportLine>(), seed)).Closing);
                closings.Add(closing);
            }
            Assert.Equal(ReportRules.VariantCount, closings.Count);
        }

        [Fact]
        public void A_star_line_has_no_variants_and_the_orbit_set_follows_the_parent()
        {
            var chosen = ReportRules.Choose(Report(new[]
            {
                Line("Ember", magnitude: null, margin: null),
                Line("Pico"),
                Line("Gael", parentIsStar: true),
            }, 3));

            Assert.Null(chosen.Lines[0]);
            Assert.Equal(VariantSet.OrbitMoon, chosen.Lines[1].Orbit);
            Assert.Equal(VariantSet.OrbitPlanet, chosen.Lines[2].Orbit);
        }

        // ---- Margin (test 22) ----

        [Fact]
        public void A_confirmed_target_carries_the_margin_of_the_best_member_of_the_group()
        {
            var near = new SurveyInstrument("near", new ObservationCapability(5, 1, 1, ObservationTypes.WideFieldSurvey));
            var far = new SurveyInstrument("far", new ObservationCapability(3, 1, 1, ObservationTypes.WideFieldSurvey));
            var target = new SurveyTarget("Pico", "body", 1, true).WithMagnitude("near", 4.5).WithMagnitude("far", 0.5);
            var star = new SurveyTarget("Ember", "body", 2, true, alwaysWithinReach: true);
            var settings = SkywatchSettings.Defaults;
            var region = new TargetSetRegion("Rhode", new[] { "Pico", "Ember" });

            ConfirmedTarget Find(SurveyTarget t)
            {
                for (ulong seed = 0; ; seed++)
                {
                    var outcome = SurveyRules.Evaluate(new[] { t }, region, new[] { near, far }, seed, settings);
                    if (outcome.Confirmed.Count > 0) return outcome.Confirmed[0];
                }
            }

            var pico = Find(target);
            Assert.Equal(2.5, pico.Margin);     // far: 3 − 0.5, better than near: 5 − 4.5
            Assert.Equal(0.5, pico.Magnitude);
            Assert.Null(Find(star).Margin);
        }
    }
}
