using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>docs/specs/v0.1-points.md, tests 19 to 21: the binary sign, the report lines and their persistence.</summary>
    public class BinaryStarsTests
    {
        private const string Ksc = "ksc-observatory";

        private static BodyDescriptor Root(string name) =>
            new BodyDescriptor(name, null, false, true, 2.6e8, 0, isStar: true);

        private static BodyDescriptor Point(string name, string parent) =>
            new BodyDescriptor(name, parent, false, false, 3e6, 1.2e12, isPoint: true);

        private static BodyDescriptor StarOf(string name, string parent, double radius) =>
            new BodyDescriptor(name, parent, false, false, radius, 1e9, isStar: true);

        private static BodyDescriptor Body(string name, string parent, double radius = 6e5) =>
            new BodyDescriptor(name, parent, false, false, radius, 1.4e10);

        /// <summary>A binary behind a point, a lone star, and an ordinary planet.</summary>
        private static SeenSystem Sky() => new SeenSystem(new List<BodyDescriptor>
        {
            Root("Ciro"), Body("Limnus", "Ciro"), StarOf("Lone", "Ciro", 5e7),
            Point("Duplex", "Ciro"), StarOf("Duplex A", "Duplex", 6e7), StarOf("Duplex B", "Duplex", 3e7),
        });

        private static DiscoveryLedger Ledger(SeenSystem system, params (string, DiscoveryState)[] set)
        {
            var ledger = new DiscoveryLedger();
            foreach (var body in system.Real) ledger.Register(body.Name, DiscoveryState.Unknown);
            ledger.ForceSet("Ciro", DiscoveryState.Characterized);
            foreach (var (name, state) in set) ledger.ForceSet(name, state);
            return ledger;
        }

        // ---------------- Sign (test 19) ----------------

        [Fact]
        public void A_star_whose_partner_is_Unknown_swings_around_an_unseen_point()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved));

            Assert.Equal(BinarySign.Unseen, BinaryStars.SignOf(ledger, system, "Duplex A"));
        }

        [Fact]
        public void When_every_partner_is_known_the_sign_is_known_with_the_partner_as_the_others()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved), ("Duplex B", DiscoveryState.Resolved));

            Assert.Equal(BinarySign.Known, BinaryStars.SignOf(ledger, system, "Duplex A"));
            Assert.Equal(new[] { "Duplex B" }, BinaryStars.PartnersOf(system, "Duplex A"));
            Assert.Equal(new[] { "Duplex A" }, BinaryStars.PartnersOf(system, "Duplex B"));
        }

        [Fact]
        public void With_three_stars_one_Unknown_is_enough_for_unseen()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Trio", "Ciro"),
                StarOf("Alpha", "Trio", 6e7), StarOf("Beta", "Trio", 4e7), StarOf("Gamma", "Trio", 2e7),
            });
            var ledger = Ledger(system, ("Alpha", DiscoveryState.Resolved), ("Beta", DiscoveryState.Resolved));

            Assert.Equal(BinarySign.Unseen, BinaryStars.SignOf(ledger, system, "Alpha"));
            Assert.Equal(new[] { "Beta", "Gamma" }, BinaryStars.PartnersOf(system, "Alpha"));

            ledger.ForceSet("Gamma", DiscoveryState.Resolved);
            Assert.Equal(BinarySign.Known, BinaryStars.SignOf(ledger, system, "Alpha"));
        }

        [Fact]
        public void A_star_behind_no_point_keeps_the_ordinary_star_line()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Lone", DiscoveryState.Resolved));

            Assert.Equal(BinarySign.None, BinaryStars.SignOf(ledger, system, "Lone"));
            Assert.Equal(BinarySign.None, BinaryStars.SignOf(ledger, system, "Limnus"));
            Assert.Equal(BinarySign.None, BinaryStars.SignOf(ledger, system, "Nobody"));
            Assert.Equal(BinarySign.None, BinaryStars.SignOf(null, system, "Duplex A"));
        }

        [Fact]
        public void Nested_star_points_use_the_partners_of_the_outermost_one()
        {
            var system = new SeenSystem(new List<BodyDescriptor>
            {
                Root("Ciro"), Point("Outer", "Ciro"), StarOf("Alpha", "Outer", 6e7), Point("Inner", "Outer"),
                StarOf("Beta", "Inner", 4e7), StarOf("Gamma", "Inner", 2e7),
            });
            var ledger = Ledger(system, ("Beta", DiscoveryState.Resolved), ("Gamma", DiscoveryState.Resolved));

            Assert.Equal(new[] { "Alpha", "Gamma" }, BinaryStars.PartnersOf(system, "Beta"));
            Assert.Equal(BinarySign.Unseen, BinaryStars.SignOf(ledger, system, "Beta"));
        }

        [Fact]
        public void The_state_of_a_partner_seen_through_its_parent_counts_as_visible()
        {
            var system = Sky();
            // B is Resolved but its parent (the root) is Characterized: visible. A star never hides behind its partner.
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Surveyed), ("Duplex B", DiscoveryState.Resolved));

            Assert.Equal(BinarySign.Known, BinaryStars.SignOf(ledger, system, "Duplex A"));
        }

        // ---------------- Report lines (test 20) ----------------

        private static ReportLine StarLine(string name, BinarySign sign = BinarySign.None) =>
            new ReportLine(name, "Ciro", null, null, true, sign);

        private static ActivityReport Report(ulong seed, params ReportLine[] lines) =>
            new ActivityReport(100, ActivityKinds.SurveySurroundings, "Ciro", new[] { Ksc }, lines, 0, false, 13,
                ReportOutcome.Discovery, 0, 0, 86400, seed);

        [Fact]
        public void A_survey_that_confirms_only_one_star_reads_unseen()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved));

            var lines = BinaryStars.WithSigns(new[] { StarLine("Duplex A") }, ledger, system);

            Assert.Equal(BinarySign.Unseen, lines[0].Binary);
        }

        [Fact]
        public void A_survey_that_confirms_both_stars_together_reads_known_for_both()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved), ("Duplex B", DiscoveryState.Resolved));

            var lines = BinaryStars.WithSigns(new[] { StarLine("Duplex A"), StarLine("Duplex B") }, ledger, system);

            Assert.All(lines, l => Assert.Equal(BinarySign.Known, l.Binary));
        }

        [Fact]
        public void Only_star_lines_get_a_sign_and_other_lines_are_left_as_they_are()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved), ("Lone", DiscoveryState.Resolved),
                ("Limnus", DiscoveryState.Resolved));
            var planet = new ReportLine("Limnus", "Ciro", 1.5, 3, true);

            var lines = BinaryStars.WithSigns(new[] { StarLine("Lone"), planet, StarLine("Duplex A") }, ledger, system);

            Assert.Equal(BinarySign.None, lines[0].Binary);
            Assert.Same(planet, lines[1]);
            Assert.Equal(BinarySign.Unseen, lines[2].Binary);
            Assert.Empty(BinaryStars.WithSigns(null, ledger, system));
        }

        [Fact]
        public void The_sign_and_the_variant_survive_export_and_load_and_do_not_change_when_the_partner_is_found_later()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Resolved));
            var state = new ObservatoryState(1);
            state.AddReport(Report(7, StarLine("Duplex A", BinarySign.Unseen)));
            var before = ReportRules.Choose(state.Log[0]).Lines[0];

            ledger.ForceSet("Duplex B", DiscoveryState.Characterized); // found later
            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(state.Export(), 5, new[] { Ksc }, warnings);

            Assert.Empty(warnings);
            var line = Assert.Single(Assert.Single(loaded.Log).Lines);
            Assert.Equal(BinarySign.Unseen, line.Binary);
            var after = ReportRules.Choose(loaded.Log[0]).Lines[0];
            Assert.True(after.IsBinary);
            Assert.Equal(VariantSet.BinaryUnseen, after.Seen);
            Assert.Equal(before.SeenIndex, after.SeenIndex);
        }

        [Fact]
        public void A_line_without_a_sign_loads_as_none_and_keeps_the_fixed_star_line()
        {
            var state = new ObservatoryState(1);
            state.AddReport(Report(7, StarLine("Duplex A")));

            var loaded = ObservatoryState.Load(state.Export(), 5, new[] { Ksc }, new List<string>());

            Assert.Equal(BinarySign.None, loaded.Log[0].Lines[0].Binary);
            Assert.Null(ReportRules.Choose(loaded.Log[0]).Lines[0]);
        }

        [Fact]
        public void An_unknown_saved_sign_loads_as_none()
        {
            var node = new DataNode(ObservatoryState.NodeName);
            var report = new DataNode("REPORT").Add("ut", "50").Add("region", "Ciro").Add("reach", "1");
            report.AddNode(new DataNode("LINE").Add("body", "Duplex A").Add("parent", "Ciro").Add("binary", "Sideways")
                .Add("parentIsStar", "True"));
            node.AddNode(report);

            var loaded = ObservatoryState.Load(node, 5, new[] { Ksc }, new List<string>());

            Assert.Equal(BinarySign.None, loaded.Log[0].Lines[0].Binary);
        }

        [Fact]
        public void Each_binary_set_has_three_plain_and_two_kerbal_variants()
        {
            foreach (var set in new[] { VariantSet.BinaryUnseen, VariantSet.BinaryKnown })
            {
                var sign = set == VariantSet.BinaryKnown ? BinarySign.Known : BinarySign.Unseen;
                var seen = new HashSet<int>();
                for (ulong seed = 1; seed <= 400 && seen.Count < ReportRules.VariantCount; seed++)
                {
                    var variants = ReportRules.Choose(Report(seed, StarLine("Duplex A", sign))).Lines[0];
                    Assert.Equal(set, variants.Seen);
                    seen.Add(variants.SeenIndex);
                }
                Assert.Equal(ReportRules.VariantCount, seen.Count);
                Assert.Equal(3, seen.Count(i => !ReportRules.IsKerbal(i)));
                Assert.Equal(2, seen.Count(ReportRules.IsKerbal));
            }
        }

        [Fact]
        public void Binary_lines_follow_the_choosing_rules_no_repeats_and_one_kerbal_line_at_most()
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                var report = Report(seed, StarLine("Duplex A", BinarySign.Known), StarLine("Duplex B", BinarySign.Known),
                    StarLine("Third", BinarySign.Known), StarLine("Fourth", BinarySign.Known));

                var lines = ReportRules.Choose(report).Lines;

                Assert.Equal(4, lines.Select(l => l.SeenIndex).Distinct().Count());
                Assert.True(lines.Count(l => ReportRules.IsKerbal(l.SeenIndex)) <= 1, "seed " + seed);
            }
        }

        [Fact]
        public void The_choice_is_the_same_for_the_same_report_and_follows_the_report_order_of_nothing_else()
        {
            var report = Report(11, StarLine("Duplex A", BinarySign.Unseen), StarLine("Duplex B", BinarySign.Unseen));

            var first = ReportRules.Choose(report).Lines;
            var second = ReportRules.Choose(report).Lines;

            Assert.Equal(first.Select(l => l.SeenIndex), second.Select(l => l.SeenIndex));
        }

        [Fact]
        public void An_unseen_and_a_known_set_never_collide_with_the_other_sets_counts()
        {
            // A report with an ordinary body line and a binary line draws from different sets: the binary line counts
            // as a body line for the one-Kerbal-line rule, but never reuses an index of another set.
            var report = Report(3, new ReportLine("Limnus", "Ciro", 1.5, 3, true), StarLine("Duplex A", BinarySign.Unseen));

            var lines = ReportRules.Choose(report).Lines;

            Assert.False(lines[0].IsBinary);
            Assert.True(lines[1].IsBinary);
            var kerbal = lines.Count(l => ReportRules.IsKerbal(l.SeenIndex)) + (ReportRules.IsKerbal(lines[0].OrbitIndex) ? 1 : 0);
            Assert.True(kerbal <= 1);
        }

        // ---------------- Details (test 21) ----------------

        [Fact]
        public void The_details_sign_is_computed_from_the_visible_states_and_never_names_an_unknown_star()
        {
            var system = Sky();
            var ledger = Ledger(system, ("Duplex A", DiscoveryState.Surveyed));

            Assert.Equal(BinarySign.Unseen, BinaryStars.SignOf(ledger, system, "Duplex A"));

            ledger.ForceSet("Duplex B", DiscoveryState.Resolved);
            Assert.Equal(BinarySign.Known, BinaryStars.SignOf(ledger, system, "Duplex A"));
            // The partners handed to the text are only those visible Resolved or above.
            Assert.All(BinaryStars.PartnersOf(system, "Duplex A"),
                p => Assert.True(PointRules.StateOf(ledger, system, p) >= DiscoveryState.Resolved));
        }
    }
}
