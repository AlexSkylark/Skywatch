using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Levels;
using Skywatch.Core.Observation;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-per-save-options: what to test (Core).</summary>
    public class OptionsTests
    {
        private static readonly GameOptions Off = new GameOptions(false, false, true, 1, 1);
        private static readonly GameOptions Known = new GameOptions(true, true, true, 1, 1);

        private static GameOptions Factors(double rewards, double prices) => new GameOptions(true, false, true, rewards, prices);

        // ---------------- GameOptions ----------------

        [Fact]
        public void Defaults_are_the_behaviour_before_the_options()
        {
            var d = GameOptions.Defaults;
            Assert.True(d.DiscoveryOn);
            Assert.False(d.HomeStarPlanetsKnown);
            Assert.True(d.FilterContracts);
            Assert.Equal(1, d.RewardsFactor);
            Assert.Equal(1, d.PricesFactor);
        }

        [Theory]
        [InlineData(0.25)]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(0.7500001)] // a value that went through the slider's single precision
        public void Valid_factors_are_kept_without_a_warning(double value)
        {
            var warnings = new List<string>();
            var options = GameOptions.Validate(true, false, true, value, value, warnings);
            Assert.Empty(warnings);
            Assert.Equal(System.Math.Round(value * 4) / 4, options.RewardsFactor, 6);
            Assert.Equal(System.Math.Round(value * 4) / 4, options.PricesFactor, 6);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(0.2)]
        [InlineData(3.25)]
        [InlineData(10)]
        [InlineData(0.3)] // off its step of 25%
        public void Invalid_factors_fall_back_to_the_default_not_the_nearest_bound(double value)
        {
            var warnings = new List<string>();
            var options = GameOptions.Validate(true, false, true, value, 2, warnings);
            Assert.Single(warnings);
            Assert.Equal(1, options.RewardsFactor);
            Assert.Equal(2, options.PricesFactor);
        }

        // ---------------- Option 1: discovery ----------------

        [Theory]
        [InlineData(GameModeKind.Career)]
        [InlineData(GameModeKind.Science)]
        public void Discovery_off_hides_nothing_in_career_and_science(GameModeKind mode)
        {
            Assert.True(DiscoveryDefaults.HidesBodies(mode, GameOptions.Defaults));
            Assert.False(DiscoveryDefaults.HidesBodies(mode, Off));
            var states = DiscoveryDefaults.InitialStates(Stock(), "Kerbin", mode, Off);
            Assert.All(states, s => Assert.Equal(DiscoveryState.Characterized, s.Value));
        }

        [Fact]
        public void Sandbox_ignores_the_options()
        {
            var states = DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Sandbox, Known);
            Assert.All(states, s => Assert.Equal(DiscoveryState.Characterized, s.Value));
        }

        // ---------------- Option 2: home star's planets ----------------

        private static List<BodyDescriptor> Stock() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Sun", null, false, true, isStar: true),
            new BodyDescriptor("Moho", "Sun", false, false),
            new BodyDescriptor("Kerbin", "Sun", true, false, radius: 600000, semiMajorAxis: 13599840256),
            new BodyDescriptor("Mun", "Kerbin", false, false, radius: 200000, semiMajorAxis: 12000000),
            new BodyDescriptor("Minmus", "Kerbin", false, false, radius: 60000, semiMajorAxis: 47000000),
            new BodyDescriptor("Duna", "Sun", false, false),
            new BodyDescriptor("Ike", "Duna", false, false),
            new BodyDescriptor("Pico", "Sun", false, false),
        };

        private static DiscoveryState StateOf(IList<KeyValuePair<BodyDescriptor, DiscoveryState>> states, string name) =>
            states.Single(s => s.Key.Name == name).Value;

        [Fact]
        public void Home_star_planets_start_Resolved_and_everything_else_as_before()
        {
            var states = DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career, Known);

            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Sun"));
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Kerbin"));
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Mun"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Minmus")); // a home moon, as today
            Assert.Equal(DiscoveryState.Resolved, StateOf(states, "Moho"));
            Assert.Equal(DiscoveryState.Resolved, StateOf(states, "Duna"));
            Assert.Equal(DiscoveryState.Resolved, StateOf(states, "Pico"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Ike")); // moons of those planets
        }

        [Fact]
        public void The_default_options_leave_the_planets_Unknown()
        {
            var states = DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career, GameOptions.Defaults);
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Duna"));
            Assert.Empty(OptionsOnLoad.Apply(LedgerOf(states), Stock(), "Kerbin", GameModeKind.Career, GameOptions.Defaults));
        }

        [Fact]
        public void Only_the_home_stars_planets_count_in_a_pack_with_two_stars_and_a_barycenter()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true, isStar: true),
                new BodyDescriptor("Dusa", "Ciro", false, false, isStar: true),
                new BodyDescriptor("Pell", "Dusa", false, false),
                new BodyDescriptor("Lune", "Pell", false, false),
                new BodyDescriptor("Gael", "Ciro", false, false),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Twin", "Ciro", false, false, isPoint: true),
                new BodyDescriptor("Twin A", "Twin", false, false),
                new BodyDescriptor("Iota", "Ciro", false, false),
            };

            Assert.Equal(new[] { "Gael", "Iota" }, DiscoveryDefaults.HomeStarPlanets(bodies, "Rhode"));
            var states = DiscoveryDefaults.InitialStates(bodies, "Rhode", GameModeKind.Career, Known);
            Assert.Equal(DiscoveryState.Resolved, StateOf(states, "Gael"));
            Assert.Equal(DiscoveryState.Resolved, StateOf(states, "Iota"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Dusa")); // a star is not a planet
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Pell"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Twin")); // a point the system does not draw
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Twin A"));
        }

        [Fact]
        public void A_home_world_that_is_a_moon_makes_its_parent_planet_Resolved_not_its_siblings()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true, isStar: true),
                new BodyDescriptor("Giant", "Ciro", false, false),
                new BodyDescriptor("Rhode", "Giant", true, false, radius: 600000, semiMajorAxis: 1e7),
                new BodyDescriptor("Luma", "Giant", false, false, radius: 1000, semiMajorAxis: 9e8),
                new BodyDescriptor("Gael", "Ciro", false, false),
            };

            Assert.Equal(new[] { "Giant", "Gael" }, DiscoveryDefaults.HomeStarPlanets(bodies, "Rhode"));
            var states = DiscoveryDefaults.InitialStates(bodies, "Rhode", GameModeKind.Career, Known);
            Assert.Equal(DiscoveryState.Resolved, StateOf(states, "Giant"));
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Rhode"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Luma"));
        }

        [Fact]
        public void The_home_star_planets_are_empty_when_the_star_cannot_be_found()
        {
            Assert.Empty(DiscoveryDefaults.HomeStarPlanets(Stock(), "Nowhere"));
            Assert.Empty(DiscoveryDefaults.HomeStarPlanets(Stock(), null));
            Assert.Empty(DiscoveryDefaults.HomeStarPlanets(null, "Kerbin"));
            var lonely = new[] { new BodyDescriptor("Rhode", null, true, true) };
            Assert.Empty(DiscoveryDefaults.HomeStarPlanets(lonely, "Rhode"));
        }

        [Fact]
        public void The_order_is_the_body_order_and_stable()
        {
            var first = DiscoveryDefaults.HomeStarPlanets(Stock(), "Kerbin");
            var second = DiscoveryDefaults.HomeStarPlanets(Stock(), "Kerbin");
            Assert.Equal(new[] { "Moho", "Duna", "Pico" }, first);
            Assert.Equal(first, second);
        }

        // ---------------- Load rules ----------------

        private static DiscoveryLedger LedgerOf(IList<KeyValuePair<BodyDescriptor, DiscoveryState>> states)
        {
            var ledger = new DiscoveryLedger();
            foreach (var s in states) ledger.Register(s.Key.Name, s.Value);
            return ledger;
        }

        [Fact]
        public void Discovery_off_raises_every_body_on_load_and_never_lowers()
        {
            var ledger = LedgerOf(DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career,
                GameOptions.Defaults));
            var raises = OptionsOnLoad.Apply(ledger, Stock(), "Kerbin", GameModeKind.Career, Off);

            Assert.All(Stock(), b => Assert.Equal(DiscoveryState.Characterized, ledger.Get(b.Name)));
            Assert.All(raises, r => Assert.True(r.NewState > r.OldState));
            Assert.DoesNotContain(raises, r => r.BodyName == "Kerbin"); // already there: not a change
            Assert.Equal(Stock().Count - 3, raises.Count); // the Sun, Kerbin and Mun started there
        }

        [Fact]
        public void Turning_discovery_back_on_hides_nothing()
        {
            var ledger = LedgerOf(DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career, Off));
            var raises = OptionsOnLoad.Apply(ledger, Stock(), "Kerbin", GameModeKind.Career, GameOptions.Defaults);

            Assert.Empty(raises);
            Assert.All(Stock(), b => Assert.Equal(DiscoveryState.Characterized, ledger.Get(b.Name)));
        }

        [Fact]
        public void Home_star_planets_known_raises_only_the_Unknown_ones_on_load()
        {
            var ledger = LedgerOf(DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career,
                GameOptions.Defaults));
            ledger.ForceSet("Duna", DiscoveryState.Surveyed);

            var raises = OptionsOnLoad.Apply(ledger, Stock(), "Kerbin", GameModeKind.Career, Known);

            Assert.Equal(new[] { "Moho", "Pico" }, raises.Select(r => r.BodyName).ToArray());
            Assert.Equal(DiscoveryState.Surveyed, ledger.Get("Duna")); // never lowered
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Ike"));
            Assert.Equal(DiscoveryState.Unknown, ledger.Get("Minmus"));
        }

        [Fact]
        public void Turning_option_2_off_changes_nothing_and_sandbox_is_left_alone()
        {
            var ledger = LedgerOf(DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career, Known));
            Assert.Empty(OptionsOnLoad.Apply(ledger, Stock(), "Kerbin", GameModeKind.Career, GameOptions.Defaults));
            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duna"));

            var unknown = LedgerOf(DiscoveryDefaults.InitialStates(Stock(), "Kerbin", GameModeKind.Career,
                GameOptions.Defaults));
            Assert.Empty(OptionsOnLoad.Apply(unknown, Stock(), "Kerbin", GameModeKind.Sandbox, Off));
            Assert.Equal(DiscoveryState.Unknown, unknown.Get("Duna"));
        }

        [Fact]
        public void Setup_applies_the_load_rules_before_the_home_world_and_vessel_rules()
        {
            var ledger = new DiscoveryLedger();
            foreach (var b in Stock()) ledger.Register(b.Name, DiscoveryState.Unknown);
            var result = DiscoverySetup.Initialize(ledger, new BodyHierarchy(Stock()), Stock(), "Kerbin",
                GameModeKind.Career, Known, false, null);

            Assert.Equal(DiscoveryState.Resolved, ledger.Get("Duna"));
            Assert.Equal(DiscoveryState.Characterized, ledger.Get("Kerbin"));
            Assert.Equal(3, result.OptionRaises.Count);
        }

        // ---------------- Activities when discovery is off ----------------

        private static SurveyInstrument Instrument(string id) =>
            new SurveyInstrument(id, new ObservationCapability(1, 1, 1, ObservationTypes.All));

        private static ObservatoryState WithTwoActivities()
        {
            var state = new ObservatoryState(5);
            var survey = state.Start(ActivityKinds.SurveySurroundings, "Kerbin", new[] { Instrument("a") }, 0, 1, 100);
            survey.Cost = 1000;
            var study = state.StartOnBody(ActivityKinds.Study, "Duna", new[] { Instrument("b") }, 0, 10, -2, 3);
            study.Cost = 2500;
            return state;
        }

        [Fact]
        public void Discovery_off_cancels_running_activities_and_refunds_what_they_cost()
        {
            var state = WithTwoActivities();
            var cancelled = DiscoveryOff.CancelRunning(state, GameModeKind.Career, Off);

            Assert.Empty(state.Activities);
            Assert.Equal(2, cancelled.Count);
            Assert.Equal(3500, cancelled.Sum(c => c.Refund));
        }

        [Fact]
        public void An_activity_without_a_recorded_cost_is_cancelled_with_no_refund()
        {
            var state = new ObservatoryState(5);
            state.Start(ActivityKinds.SurveySurroundings, "Kerbin", new[] { Instrument("a") }, 0, 1, 100);
            var cancelled = DiscoveryOff.CancelRunning(state, GameModeKind.Career, Off);
            Assert.Single(cancelled);
            Assert.Equal(0, cancelled[0].Refund);
        }

        [Fact]
        public void Nothing_is_cancelled_with_discovery_on_or_outside_career_and_science()
        {
            var state = WithTwoActivities();
            Assert.Empty(DiscoveryOff.CancelRunning(state, GameModeKind.Career, GameOptions.Defaults));
            Assert.Empty(DiscoveryOff.CancelRunning(state, GameModeKind.Sandbox, Off));
            Assert.Equal(2, state.Activities.Count);
        }

        [Fact]
        public void Science_mode_refunds_no_funds()
        {
            var cancelled = DiscoveryOff.CancelRunning(WithTwoActivities(), GameModeKind.Science, Off);
            Assert.Equal(2, cancelled.Count);
            Assert.Equal(0, cancelled.Sum(c => c.Refund));
        }

        [Fact]
        public void The_cost_is_saved_and_an_older_save_reads_zero()
        {
            var node = WithTwoActivities().Export();
            var warnings = new List<string>();
            var loaded = ObservatoryState.Load(node, 1, new[] { "a", "b" }, warnings);
            Assert.Empty(warnings);
            Assert.Equal(new[] { 1000.0, 2500.0 }, loaded.Activities.Select(a => a.Cost).ToArray());

            var old = new ObservatoryState(5);
            old.Start(ActivityKinds.SurveySurroundings, "Kerbin", new[] { Instrument("a") }, 0, 1, 100);
            var oldNode = old.Export();
            Assert.Null(oldNode.NodesNamed("ACTIVITY").First().Get("cost")); // a free activity writes no cost
            Assert.Equal(0, ObservatoryState.Load(oldNode, 1, new[] { "a" }, warnings).Activities[0].Cost);
        }

        [Fact]
        public void A_level_purchase_is_not_offered_with_discovery_off()
        {
            var settings = SkywatchSettings.Defaults;
            var decision = LevelPurchase.Decide(GameModeKind.Career, 1, settings, Off, 1e9, 1000);
            Assert.Equal(PurchaseBlock.DiscoveryOff, decision.Block);
            Assert.Equal(settings.LevelCount, decision.Level);
            Assert.Equal(settings.LevelCount, LevelPurchase.DisplayLevel(GameModeKind.Career, 1, settings, Off));
        }

        // ---------------- Prices ----------------

        [Theory]
        [InlineData(0.5, 0.25)]
        [InlineData(0.5, 1)]
        [InlineData(0.5, 3)]
        [InlineData(1, 0.25)]
        [InlineData(1, 1)]
        [InlineData(1, 3)]
        [InlineData(2, 0.25)]
        [InlineData(2, 1)]
        [InlineData(2, 3)]
        public void Career_activity_costs_are_base_times_penalty_times_option(double penalty, double option)
        {
            var settings = SkywatchSettings.Defaults;
            var options = Factors(1, option);
            Assert.Equal(System.Math.Round(1000 * penalty * option), SurveyStartRules.Cost(GameModeKind.Career, 1, settings, penalty, options));
            Assert.Equal(System.Math.Round(1500 * penalty * option), SurveyStartRules.Cost(GameModeKind.Career, 2, settings, penalty, options));
            Assert.Equal(System.Math.Round(1000 * penalty * option), ActivityRules.Cost(BodyAction.Observe, GameModeKind.Career, settings, penalty, options));
            Assert.Equal(System.Math.Round(2000 * penalty * option), ActivityRules.Cost(BodyAction.Study, GameModeKind.Career, settings, penalty, options));
        }

        [Fact]
        public void The_default_option_in_normal_difficulty_costs_what_it_did_before()
        {
            var settings = SkywatchSettings.Defaults;
            Assert.Equal(1000, SurveyStartRules.Cost(GameModeKind.Career, 1, settings, 1, GameOptions.Defaults));
            Assert.Equal(2000, SurveyStartRules.Cost(GameModeKind.Career, 1, settings, 2, GameOptions.Defaults));
            Assert.Equal(1000, SurveyStartRules.Cost(GameModeKind.Career, 1, settings, 2, Factors(1, 0.5)));
        }

        [Fact]
        public void Science_mode_activities_are_free_whatever_the_options()
        {
            var settings = SkywatchSettings.Defaults;
            Assert.Equal(0, SurveyStartRules.Cost(GameModeKind.Science, 1, settings, 2, Factors(1, 3)));
            Assert.Equal(0, ActivityRules.Cost(BodyAction.Study, GameModeKind.Science, settings, 2, Factors(1, 3)));
        }

        [Fact]
        public void An_unusable_penalty_counts_as_one()
        {
            var settings = SkywatchSettings.Defaults;
            Assert.Equal(1000, SurveyStartRules.Cost(GameModeKind.Career, 1, settings, double.NaN, GameOptions.Defaults));
            Assert.Equal(1000, SurveyStartRules.Cost(GameModeKind.Career, 1, settings, -3, GameOptions.Defaults));
        }

        [Theory]
        [InlineData(1, 1, 75000)]
        [InlineData(2, 0.5, 75000)] // 75,000 × 2 × 0.5
        [InlineData(0.5, 3, 112500)]
        [InlineData(1, 0.25, 18750)]
        public void Career_level_price_is_base_times_penalty_times_option(double penalty, double option, double expected)
        {
            var settings = SkywatchSettings.Defaults;
            Assert.Equal(expected, LevelPurchase.ChargeBase(GameModeKind.Career, 1, settings, penalty, Factors(1, option)));
        }

        [Theory]
        [InlineData(1, 100)]
        [InlineData(0.25, 25)]
        [InlineData(3, 300)]
        public void Science_level_price_is_the_option_alone(double option, double expected)
        {
            var settings = SkywatchSettings.Defaults;
            // The funds penalty has no science counterpart: it is ignored here by construction.
            Assert.Equal(expected, LevelPurchase.ChargeBase(GameModeKind.Science, 1, settings, 2, Factors(1, option)));
        }

        [Fact]
        public void Prices_are_rounded_to_whole_units_and_there_is_no_price_for_the_highest_level_or_sandbox()
        {
            Assert.Equal(2, Prices.Science(7, Factors(1, 0.25))); // 1.75
            Assert.Equal(0, Prices.Science(0, Factors(1, 3)));
            var settings = SkywatchSettings.Defaults;
            Assert.Equal(0, LevelPurchase.ChargeBase(GameModeKind.Career, settings.LevelCount, settings, 1, GameOptions.Defaults));
            Assert.Equal(0, LevelPurchase.ChargeBase(GameModeKind.Sandbox, 1, settings, 1, GameOptions.Defaults));
        }

        // ---------------- Rewards ----------------

        [Fact]
        public void Rewards_follow_the_option_and_the_default_changes_nothing()
        {
            var settings = SkywatchSettings.Defaults;
            var normal = Rewards.ForStage(DiscoveryState.Resolved, 2, GameModeKind.Career, 1, 1, settings, GameOptions.Defaults);
            var doubled = Rewards.ForStage(DiscoveryState.Resolved, 2, GameModeKind.Career, 1, 1, settings, Factors(2, 1));
            Assert.Equal(3, normal.Science, 6); // 15 × 2 × 10%
            Assert.Equal(6, doubled.Science, 6);
            Assert.Equal(normal.Reputation * 2, doubled.Reputation, 6);

            var quarter = Rewards.ForStage(DiscoveryState.Characterized, 2, GameModeKind.Career, 1, 1, settings, Factors(0.25, 1));
            Assert.Equal(4.5, quarter.Science, 6); // 15 × 2 × 0.25 × 60%
        }

        [Fact]
        public void Science_mode_pays_science_scaled_by_the_option_and_no_reputation()
        {
            var settings = SkywatchSettings.Defaults;
            var r = Rewards.ForStage(DiscoveryState.Resolved, 2, GameModeKind.Science, 1, 1, settings, Factors(3, 1));
            Assert.Equal(9, r.Science, 6);
            Assert.Equal(0, r.Reputation);
        }

        [Fact]
        public void Nothing_is_paid_with_discovery_off()
        {
            var settings = SkywatchSettings.Defaults;
            var r = Rewards.ForStage(DiscoveryState.Resolved, 2, GameModeKind.Career, 1, 1, settings, Off);
            Assert.Equal(0, r.Science);
            Assert.Equal(0, r.Reputation);
            Assert.Equal(0, Rewards.CampaignShare(DiscoveryState.Resolved, 2, GameModeKind.Career, settings, Off));
        }

        [Fact]
        public void The_campaign_cap_and_shares_follow_the_option()
        {
            var settings = SkywatchSettings.Defaults;
            Assert.Equal(30, Rewards.CampaignCap(2, settings, GameOptions.Defaults), 6);
            Assert.Equal(60, Rewards.CampaignCap(2, settings, Factors(2, 1)), 6);
            Assert.Equal(36, Rewards.CampaignShare(DiscoveryState.Characterized, 2, GameModeKind.Career, settings, Factors(2, 1)), 6);
            Assert.Equal(60, Rewards.CampaignCeiling(DiscoveryState.Characterized, 2, settings, Factors(2, 1)), 6);
        }

        [Fact]
        public void Lowering_the_option_mid_campaign_takes_nothing_back_and_later_shares_pay_only_what_is_left()
        {
            var settings = SkywatchSettings.Defaults;
            var high = Factors(2, 1);
            var low = Factors(1, 1);

            // At 200%: Resolved (6) and Surveyed (18) were paid, 24 in all.
            double earned = Rewards.CampaignShare(DiscoveryState.Resolved, 2, GameModeKind.Career, settings, high) +
                            Rewards.CampaignShare(DiscoveryState.Surveyed, 2, GameModeKind.Career, settings, high);
            Assert.Equal(24, earned, 6);

            // Lowered to 100% (cap 30): the Characterized share is 18, but only 6 are left.
            var cap = Rewards.CampaignCap(2, settings, low);
            var share = Rewards.CampaignShare(DiscoveryState.Characterized, 2, GameModeKind.Career, settings, low);
            Assert.Equal(6, Rewards.Remaining(share, cap, earned), 6);

            // Lowered further to 25% (cap 7.5): the subject is already above its cap and pays nothing.
            var tiny = Factors(0.25, 1);
            Assert.Equal(0, Rewards.Remaining(
                Rewards.CampaignShare(DiscoveryState.Characterized, 2, GameModeKind.Career, settings, tiny),
                Rewards.CampaignCap(2, settings, tiny), earned));

            // Raised again to 300% (cap 90): the share is paid in full.
            var top = Factors(3, 1);
            var topShare = Rewards.CampaignShare(DiscoveryState.Characterized, 2, GameModeKind.Career, settings, top);
            Assert.Equal(topShare, Rewards.Remaining(topShare, Rewards.CampaignCap(2, settings, top), earned), 6);
        }
    }
}
