using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using Skywatch.Core.Observation;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-contract-filter, tests 1 to 14.</summary>
    public class ContractFilterTests
    {
        // Sol (star) > Gael (home) > Iota, Pell; Sol > Rhode > Moss; Sol > Eve; Sol > "Gael Prime"; Sol > "Gael II"
        private static readonly string[][] System_ =
        {
            new[] { "Sol", null }, new[] { "Gael", "Sol" }, new[] { "Iota", "Gael" }, new[] { "Pell", "Gael" },
            new[] { "Rhode", "Sol" }, new[] { "Moss", "Rhode" }, new[] { "Eve", "Sol" }, new[] { "Gael Prime", "Sol" },
            new[] { "Gael II", "Sol" },
        };

        private static readonly BodyHierarchy Hierarchy = new BodyHierarchy(System_.Select(b =>
            new BodyDescriptor(b[0], b[1], b[0] == "Gael", b[1] == null, 1, 1, b[1] == null)));

        private static List<FilterBody> Bodies(string displayOfPell = "Pell") => System_
            .Select(b => new FilterBody(b[0], b[0] == "Pell" ? displayOfPell : b[0])).ToList();

        private static DiscoveryLedger Ledger(params (string, DiscoveryState)[] overrides)
        {
            var ledger = new DiscoveryLedger();
            foreach (var b in System_) ledger.ForceSet(b[0], DiscoveryState.Characterized);
            foreach (var (name, state) in overrides) ledger.ForceSet(name, state);
            return ledger;
        }

        private static ContractFacts Facts(IList<string> fields = null, IList<string> texts = null,
            ContractStage stage = ContractStage.Offered, DiscoveryState minimum = DiscoveryState.Characterized) =>
            new ContractFacts(stage, fields, texts, minimum);

        private static FilterDecision Decide(ContractFacts facts, DiscoveryLedger ledger,
            GameModeKind mode = GameModeKind.Career, bool enabled = true, List<FilterBody> bodies = null) =>
            ContractFilterRule.Decide(facts, ledger, Hierarchy, bodies ?? Bodies(), mode, Options(enabled));

        private static GameOptions Options(bool filter, bool discovery = true) =>
            new GameOptions(discovery, false, filter, 1, 1);

        private static DiscoveryLedger HiddenPell() => Ledger(("Pell", DiscoveryState.Unknown));

        [Theory]
        [InlineData(GameModeKind.Career, true)]
        [InlineData(GameModeKind.Science, true)]
        [InlineData(GameModeKind.Sandbox, false)]
        [InlineData(GameModeKind.Other, false)]
        public void Only_modes_with_discovery_remove(GameModeKind mode, bool removed)
        {
            Assert.Equal(removed, Decide(Facts(new[] { "Pell" }), HiddenPell(), mode).Remove);
        }

        [Fact]
        public void A_filter_turned_off_keeps_everything()
        {
            Assert.False(Decide(Facts(new[] { "Pell" }, new[] { "Orbit Pell" }), HiddenPell(), enabled: false).Remove);
        }

        [Theory]
        [InlineData(ContractStage.Candidate, true)]
        [InlineData(ContractStage.Offered, true)]
        [InlineData(ContractStage.Other, false)]
        public void Only_offers_and_candidates_are_removed(ContractStage stage, bool removed)
        {
            var decision = Decide(Facts(new[] { "Pell" }, stage: stage), HiddenPell());

            Assert.Equal(removed, decision.Remove);
            Assert.Equal("Pell", decision.Hidden.BodyName); // reported either way, for the log
        }

        [Theory]
        [InlineData(DiscoveryState.Characterized, false)]
        [InlineData(DiscoveryState.Surveyed, true)]
        [InlineData(DiscoveryState.Resolved, true)]
        [InlineData(DiscoveryState.Unknown, true)]
        public void A_field_body_below_characterized_removes(DiscoveryState state, bool removed)
        {
            Assert.Equal(removed, Decide(Facts(new[] { "Pell" }), Ledger(("Pell", state))).Remove);
        }

        [Fact]
        public void A_moon_is_judged_by_its_visible_state()
        {
            var decision = Decide(Facts(new[] { "Moss" }), Ledger(("Rhode", DiscoveryState.Surveyed)));

            Assert.True(decision.Remove);
            Assert.Equal("Moss", decision.Hidden.BodyName);
            Assert.Equal(DiscoveryState.Surveyed, decision.Hidden.VisibleState);
        }

        [Fact]
        public void One_hidden_body_among_several_is_named()
        {
            var decision = Decide(Facts(new[] { "Gael", "Iota", "Pell", "Rhode" }), HiddenPell());

            Assert.True(decision.Remove);
            Assert.Equal("Pell", decision.Hidden.BodyName);
        }

        [Fact]
        public void No_reference_and_always_known_bodies_are_kept()
        {
            var ledger = Ledger(("Pell", DiscoveryState.Unknown), ("Rhode", DiscoveryState.Unknown));

            Assert.False(Decide(Facts(), ledger).Remove);
            Assert.False(Decide(Facts(new[] { "Sol", "Gael" }, new[] { "From Gael around Sol" }), ledger).Remove);
        }

        [Fact]
        public void A_body_outside_the_hierarchy_is_ignored_with_a_warning()
        {
            var alone = Decide(Facts(new[] { "Barycenter" }), HiddenPell());
            var withHidden = Decide(Facts(new[] { "Barycenter", "Pell" }), HiddenPell());

            Assert.False(alone.Remove);
            Assert.Equal(new[] { "Barycenter" }, alone.UnknownBodies);
            Assert.True(withHidden.Remove);
            Assert.Equal(new[] { "Barycenter" }, withHidden.UnknownBodies);
        }

        [Fact]
        public void A_lower_minimum_state_lets_a_resolved_body_pass()
        {
            var resolved = Ledger(("Pell", DiscoveryState.Resolved));
            var facts = Facts(new[] { "Pell" }, new[] { "Observe Pell" }, minimum: DiscoveryState.Resolved);

            Assert.False(Decide(facts, resolved).Remove);
            Assert.True(Decide(facts, HiddenPell()).Remove);
            Assert.False(Decide(Facts(new[] { "Pell" }, minimum: DiscoveryState.Unknown), HiddenPell()).Remove);
        }

        [Theory]
        [InlineData("Eve", true)]
        [InlineData("Eve's orbit", true)]
        [InlineData("(Eve)", true)]
        [InlineData("An Eve-orbit survey", true)]
        [InlineData("Eve first", true)]
        [InlineData("Go to Eve", true)]
        [InlineData("Every kerbal", false)]
        [InlineData("Ask Steve", false)]
        [InlineData("on the eve of launch", false)]
        [InlineData("Eve2", false)]
        public void Names_match_whole_words_with_their_case(string text, bool matches)
        {
            Assert.Equal(matches, NameScan.Find(new[] { text }, new[] { "Eve" }, null).Contains("Eve"));
        }

        [Theory]
        [InlineData("Visit Gael Prime", false)]
        [InlineData("Gael Prime and Gael", true)]
        [InlineData("Gael, then Gael Prime", true)]
        public void A_hidden_name_is_not_found_inside_a_known_longer_name(string text, bool matches)
        {
            Assert.Equal(matches, NameScan.Find(new[] { text }, new[] { "Gael" }, new[] { "Gael Prime" }).Contains("Gael"));
        }

        [Fact]
        public void A_longer_hidden_name_is_found_although_it_starts_with_a_known_one()
        {
            Assert.Contains("Gael II", NameScan.Find(new[] { "Land on Gael II." }, new[] { "Gael II" }, new[] { "Gael" }));
            Assert.Empty(NameScan.Find(new[] { "Land on Gael III." }, new[] { "Gael II" }, null));
        }

        [Fact]
        public void Display_name_and_body_name_both_match_and_only_hidden_ones()
        {
            var bodies = Bodies(displayOfPell: "The Pebble");
            var ledger = HiddenPell();

            Assert.True(Decide(Facts(texts: new[] { "Flag on The Pebble" }), ledger, bodies: bodies).Remove);
            var byName = Decide(Facts(texts: new[] { "Flag on Pell" }), ledger, bodies: bodies);
            Assert.True(byName.Remove);
            Assert.Equal(ReferenceSource.Text, byName.Hidden.Source);
            Assert.False(Decide(Facts(texts: new[] { "Iota, Rhode and Eve" }), ledger, bodies: bodies).Remove);
        }

        [Fact]
        public void Fields_come_before_text_and_then_the_body_order()
        {
            var ledger = Ledger(("Pell", DiscoveryState.Unknown), ("Eve", DiscoveryState.Unknown));

            var field = Decide(Facts(new[] { "Eve" }, new[] { "Pell" }), ledger).Hidden;
            var order = Decide(Facts(new[] { "Eve", "Pell" }), ledger).Hidden;
            var text = Decide(Facts(texts: new[] { "Eve", "Pell" }), ledger).Hidden;

            Assert.Equal(("Eve", ReferenceSource.Field), (field.BodyName, field.Source));
            Assert.Equal("Pell", order.BodyName);
            Assert.Equal(("Pell", ReferenceSource.Text), (text.BodyName, text.Source));
        }

        [Fact]
        public void The_order_of_fields_and_texts_does_not_change_the_decision()
        {
            var ledger = Ledger(("Pell", DiscoveryState.Unknown), ("Eve", DiscoveryState.Unknown));

            var a = Decide(Facts(new[] { "X", "Eve", "Pell", "A" }, new[] { "one", "two" }), ledger);
            var b = Decide(Facts(new[] { "Pell", "A", "Eve", "X" }, new[] { "two", "one" }), ledger);

            Assert.Equal(a.Hidden.BodyName, b.Hidden.BodyName);
            Assert.Equal(a.UnknownBodies, b.UnknownBodies);
        }

        [Fact]
        public void The_old_setting_is_gone_and_gets_the_unknown_key_warning()
        {
            var warnings = new List<string>();
            SkywatchSettings.Load(new[] { new KeyValuePair<string, string>("filterContracts", "False") }, warnings);
            Assert.Single(warnings);
            Assert.Contains("filterContracts", warnings[0]);
        }

        [Fact]
        public void The_option_defaults_to_on_and_discovery_off_disables_the_filter()
        {
            Assert.True(GameOptions.Defaults.FilterContracts);
            Assert.True(ContractFilterRule.IsActive(GameModeKind.Career, GameOptions.Defaults));
            Assert.False(ContractFilterRule.IsActive(GameModeKind.Career, Options(true, discovery: false)));
            Assert.False(ContractFilterRule.IsActive(GameModeKind.Career, Options(false)));
        }

        [Fact]
        public void Discovery_off_removes_nothing_even_with_hidden_references()
        {
            var decision = Decide(Facts(new[] { "Pell" }), HiddenPell());
            Assert.True(decision.Remove);
            var off = ContractFilterRule.Decide(Facts(new[] { "Pell" }), HiddenPell(), Hierarchy, Bodies(),
                GameModeKind.Career, Options(true, discovery: false));
            Assert.False(off.Remove);
        }

        [Theory]
        [InlineData(GameModeKind.Career, true, true)]
        [InlineData(GameModeKind.Career, false, false)]
        [InlineData(GameModeKind.Science, true, false)]
        [InlineData(GameModeKind.Sandbox, true, false)]
        public void The_study_line_is_for_career_with_the_filter_on(GameModeKind mode, bool enabled, bool shown)
        {
            Assert.Equal(shown, ContractFilterRule.ShowsStudyLine(mode, Options(enabled)));
        }

        private static ObservatoryState RoundTrip(string kind, bool announces, out DataNode saved)
        {
            const string ksc = "ksc-observatory";
            var state = new ObservatoryState(5);
            var activity = state.StartOnBody(kind, "Pell",
                new[] { new SurveyInstrument(ksc, new ObservationCapability(1, 1, 1, ObservationTypes.All)) }, 0, 10, -2, 3);
            state.AddReport(ActivityReport.ForBody(activity, false, "Gael", false, 1, null, announces));
            saved = state.Export();
            return ObservatoryState.Load(saved, 1, new[] { ksc }, new List<string>(), new[] { "Pell" });
        }

        [Fact]
        public void The_study_line_survives_a_save()
        {
            Assert.True(RoundTrip(ActivityKinds.Study, true, out _).Log[0].AnnouncesMissions);
            Assert.False(RoundTrip(ActivityKinds.Observe, true, out _).Log[0].AnnouncesMissions);
        }

        [Fact]
        public void A_report_saved_without_the_line_loads_without_it()
        {
            var loaded = RoundTrip(ActivityKinds.Study, false, out var saved);

            Assert.Null(saved.NodesNamed("REPORT").Single().Get("announcesMissions"));
            Assert.False(loaded.Log[0].AnnouncesMissions);
        }
    }
}
