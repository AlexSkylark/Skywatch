using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-observe-study, tests 1-8, 10 and 17, with an invented system.</summary>
    public class ActivityRulesTests
    {
        private static readonly SkywatchSettings Settings = SkywatchSettings.Defaults;
        private const string Ksc = "ksc-observatory";

        // Ciro (root) > Rhode (home) > Pico; Ciro > Vesta > Luma; Ciro > Ember (a second star) > Cinder.
        private static readonly BodyHierarchy Hierarchy = new BodyHierarchy(new[]
        {
            new BodyDescriptor("Ciro", null, false, true),
            new BodyDescriptor("Rhode", "Ciro", true, false),
            new BodyDescriptor("Pico", "Rhode", false, false),
            new BodyDescriptor("Vesta", "Ciro", false, false),
            new BodyDescriptor("Luma", "Vesta", false, false),
            new BodyDescriptor("Ember", "Ciro", false, false, isStar: true),
            new BodyDescriptor("Cinder", "Ember", false, false),
        });

        private static DiscoveryLedger Ledger(DiscoveryState pico = DiscoveryState.Resolved,
            DiscoveryState vesta = DiscoveryState.Resolved, DiscoveryState luma = DiscoveryState.Resolved,
            DiscoveryState ember = DiscoveryState.Resolved, DiscoveryState cinder = DiscoveryState.Resolved)
        {
            var ledger = new DiscoveryLedger();
            ledger.Register("Ciro", DiscoveryState.Characterized);
            ledger.Register("Rhode", DiscoveryState.Characterized);
            ledger.Register("Pico", pico);
            ledger.Register("Vesta", vesta);
            ledger.Register("Luma", luma);
            ledger.Register("Ember", ember);
            ledger.Register("Cinder", cinder);
            return ledger;
        }

        private static ActionRequest Request(string body, BodyAction action = BodyAction.Observe, double? magnitude = -2,
            double reach = 1, GameModeKind mode = GameModeKind.Career, double funds = 100000) =>
            new ActionRequest
            {
                BodyName = body,
                Action = action,
                Mode = mode,
                Magnitude = magnitude,
                Reach = reach,
                Funds = funds,
            };

        private static ActionCheck Check(DiscoveryLedger ledger, ActionRequest request) =>
            ActivityRules.Check(ledger, Hierarchy, request, Settings);

        [Fact]
        public void Reasons_come_in_the_order_of_the_rules()
        {
            var ledger = Ledger(vesta: DiscoveryState.Resolved, luma: DiscoveryState.Resolved);
            var request = Request("Luma", magnitude: 9, funds: 0);
            request.Mode = GameModeKind.Sandbox;
            request.ObservatoryAvailable = false;
            request.Busy = true;

            Assert.Equal(ActionBlock.DiscoveryOff, Check(ledger, request).Block);
            request.Mode = GameModeKind.Career;
            Assert.Equal(ActionBlock.Unavailable, Check(ledger, request).Block);
            request.ObservatoryAvailable = true;
            Assert.Equal(ActionBlock.ParentFirst, Check(ledger, request).Block);
            ledger.ForceSet("Vesta", DiscoveryState.Surveyed);
            Assert.Equal(ActionBlock.Busy, Check(ledger, request).Block);
            request.Busy = false;
            Assert.Equal(ActionBlock.TooFaint, Check(ledger, request).Block);
            request.Magnitude = 0;
            Assert.Equal(ActionBlock.NotEnoughFunds, Check(ledger, request).Block);
            request.Funds = 1000;
            Assert.True(Check(ledger, request).Allowed);
        }

        [Theory]
        [InlineData(GameModeKind.Sandbox)]
        [InlineData(GameModeKind.Other)]
        public void Modes_without_discovery_have_no_actions(GameModeKind mode)
        {
            Assert.Equal(ActionBlock.DiscoveryOff, Check(Ledger(), Request("Vesta", mode: mode)).Block);
        }

        [Fact]
        public void Root_home_world_and_characterized_bodies_have_no_action()
        {
            var ledger = Ledger(vesta: DiscoveryState.Characterized);
            var home = Request("Rhode");
            home.IsHomeWorld = true;

            Assert.Equal(ActionBlock.NoAction, Check(ledger, Request("Ciro")).Block);
            Assert.Equal(ActionBlock.NoAction, Check(ledger, home).Block);
            Assert.Equal(ActionBlock.NoAction, Check(ledger, Request("Vesta")).Block);
            Assert.Equal(ActionBlock.NoAction, Check(ledger, Request("Vesta", BodyAction.Study)).Block);
        }

        [Fact]
        public void A_body_held_back_by_its_parent_names_the_parents_step()
        {
            var ledger = Ledger(vesta: DiscoveryState.Resolved, luma: DiscoveryState.Surveyed);

            var check = Check(ledger, Request("Luma"));

            Assert.Equal(ActionBlock.ParentFirst, check.Block);
            Assert.Equal("Vesta", check.ParentName);
        }

        [Fact]
        public void Stars_can_be_observed_without_a_magnitude()
        {
            var request = Request("Ember", magnitude: null);
            request.IsStar = true;

            var check = Check(Ledger(), request);

            Assert.True(check.Allowed);
            Assert.Null(check.Margin);
        }

        [Theory]
        [InlineData(BodyAction.Observe, DiscoveryState.Resolved, DiscoveryState.Resolved, false)]
        [InlineData(BodyAction.Observe, DiscoveryState.Surveyed, DiscoveryState.Resolved, true)]
        [InlineData(BodyAction.Study, DiscoveryState.Surveyed, DiscoveryState.Surveyed, false)]
        [InlineData(BodyAction.Study, DiscoveryState.Characterized, DiscoveryState.Surveyed, true)]
        public void A_moon_waits_for_its_planet(BodyAction action, DiscoveryState planet, DiscoveryState moon, bool allowed)
        {
            var check = Check(Ledger(vesta: planet, luma: moon), Request("Luma", action));

            Assert.Equal(allowed ? ActionBlock.None : ActionBlock.ParentFirst, check.Block);
            if (!allowed) Assert.Equal("Vesta", check.ParentName);
        }

        [Fact]
        public void A_star_parent_always_passes()
        {
            var request = Request("Cinder", BodyAction.Study);
            request.ParentIsStar = true;

            var ledger = Ledger(ember: DiscoveryState.Surveyed, cinder: DiscoveryState.Surveyed);

            Assert.True(Check(ledger, request).Allowed);
        }

        [Fact]
        public void Reach_is_a_hard_limit_at_the_start()
        {
            Assert.Equal(ActionBlock.TooFaint, Check(Ledger(), Request("Vesta", magnitude: 1.01)).Block);
            var atLimit = Check(Ledger(), Request("Vesta", magnitude: 1));
            Assert.True(atLimit.Allowed);
            Assert.Equal(0, atLimit.Margin);
            Assert.Equal(ActionBlock.TooFaint, Check(Ledger(), Request("Vesta", magnitude: null)).Block);
        }

        [Theory]
        [InlineData(0.0, 2.5)]
        [InlineData(1.0, 1.75)]
        [InlineData(2.0, 1.0)]
        [InlineData(5.0, 1.0)]
        [InlineData(null, 1.0)] // a star
        public void Margin_factor_falls_linearly_to_one(double? margin, double expected)
        {
            Assert.Equal(expected, ActivityRules.MarginFactor(margin, Settings), 10);
        }

        [Fact]
        public void Margin_factor_never_rises_with_the_margin()
        {
            var previous = double.MaxValue;
            for (var m = 0.0; m <= 4; m += 0.1)
            {
                var factor = ActivityRules.MarginFactor(m, Settings);
                Assert.True(factor <= previous);
                previous = factor;
            }
        }

        [Fact]
        public void Observe_takes_base_days_times_factor_divided_by_speed()
        {
            Assert.Equal(6, ActivityRules.ObserveDays(8, 1, Settings));
            Assert.Equal(15, ActivityRules.ObserveDays(0, 1, Settings));
            var group = new[]
            {
                new SurveyInstrument("a", new ObservationCapability(1, 1, 1, ObservationTypes.All)),
                new SurveyInstrument("b", new ObservationCapability(1, 2, 1, ObservationTypes.All)),
            };
            Assert.Equal(2, ActivityRules.ObserveDays(8, InstrumentGroup.TotalSpeed(group), Settings));
        }

        [Theory]
        [InlineData(1000.0, 30.0)]
        [InlineData(4000.0, 60.0)]
        [InlineData(10.0, 10.0)] // minimum
        public void Study_grows_with_the_square_root_of_the_period(double period, double days)
        {
            Assert.Equal(days, ActivityRules.StudyDays(period, 1000, null, 1, Settings, out var fallback), 10);
            Assert.False(fallback);
        }

        [Fact]
        public void Study_applies_the_minimum_before_the_factor_and_the_cap_before_speed()
        {
            Assert.Equal(25, ActivityRules.StudyDays(10, 1000, 0, 1, Settings, out _), 10); // 10 × 2.5

            var capped = SkywatchSettings.Load(
                new[] { new KeyValuePair<string, string>("studyMaxDays", "40") }, new List<string>());
            Assert.Equal(20, ActivityRules.StudyDays(4000, 1000, null, 2, capped, out _), 10);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-5.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void An_unusable_period_counts_as_the_home_year(double period)
        {
            Assert.Equal(30, ActivityRules.StudyDays(period, 1000, null, 1, Settings, out var fallback), 10);
            Assert.True(fallback);
        }

        [Fact]
        public void One_activity_per_instrument_across_kinds_and_per_target()
        {
            var ksc = new[] { new SurveyInstrument(Ksc, new ObservationCapability(1, 1, 1, ObservationTypes.All)) };
            var other = new[] { new SurveyInstrument("scope", new ObservationCapability(1, 1, 1, ObservationTypes.All)) };
            var state = new ObservatoryState(1);

            var survey = state.Start(ActivityKinds.SurveySurroundings, "Rhode", ksc, 0, 4, 100);
            Assert.Null(state.StartOnBody(ActivityKinds.Observe, "Vesta", ksc, 0, 100, 0, 1));
            Assert.Null(state.StartOnBody(ActivityKinds.Study, "Vesta", ksc, 0, 100, 0, 1));
            state.Remove(survey);

            Assert.NotNull(state.StartOnBody(ActivityKinds.Study, "Vesta", ksc, 0, 100, 0, 1));
            Assert.Null(state.Start(ActivityKinds.SurveySurroundings, "Rhode", ksc, 0, 4, 100));
            Assert.Null(state.StartOnBody(ActivityKinds.Observe, "Vesta", other, 0, 100, 0, 1));
        }

        [Fact]
        public void An_activity_is_stopped_when_its_target_leaves_the_source_stage()
        {
            var ledger = Ledger(vesta: DiscoveryState.Resolved);
            var state = new ObservatoryState(1);
            var ksc = new[] { new SurveyInstrument(Ksc, new ObservationCapability(1, 1, 1, ObservationTypes.All)) };
            var observe = state.StartOnBody(ActivityKinds.Observe, "Vesta", ksc, 0, 100, 0, 1);

            Assert.False(ActivityRules.IsStopped(observe, ledger));
            ledger.ForceSet("Vesta", DiscoveryState.Characterized);
            Assert.True(ActivityRules.IsStopped(observe, ledger));
            ledger.ForceSet("Vesta", DiscoveryState.Unknown);
            Assert.True(ActivityRules.IsStopped(observe, ledger));
        }

        [Fact]
        public void Costs_are_paid_in_career_only()
        {
            Assert.Equal(1000, ActivityRules.Cost(BodyAction.Observe, GameModeKind.Career, Settings, 1, GameOptions.Defaults));
            Assert.Equal(2000, ActivityRules.Cost(BodyAction.Study, GameModeKind.Career, Settings, 1, GameOptions.Defaults));
            Assert.Equal(0, ActivityRules.Cost(BodyAction.Study, GameModeKind.Science, Settings, 1, GameOptions.Defaults));
        }

        [Fact]
        public void Observe_and_study_pay_their_shares_without_reputation()
        {
            var surveyed = Rewards.ForStage(DiscoveryState.Surveyed, 2, GameModeKind.Career, 1, 1, Settings, GameOptions.Defaults);
            var characterized = Rewards.ForStage(DiscoveryState.Characterized, 2, GameModeKind.Science, 0.5, 1, Settings, GameOptions.Defaults);

            Assert.Equal(9, surveyed.Science);
            Assert.Equal(0, surveyed.Reputation);
            Assert.Equal(9, characterized.Science); // 15 × 2 × 60% × 0.5
            Assert.Equal(0, characterized.Reputation);
        }

        [Theory]
        [InlineData(18.0, 18.0, 0.0, 18.0)]
        [InlineData(18.0, 18.0, 18.0, 0.0)]
        [InlineData(18.0, 18.0, 17.999999, 0.0)]
        [InlineData(18.0, 18.0, 10.0, 8.0)]
        [InlineData(18.0, 12.0, 0.0, 12.0)] // an older, smaller cap stays
        [InlineData(18.0, 18.0, 30.0, 0.0)]
        public void A_study_pays_at_most_what_is_left(double amount, double cap, double earned, double expected)
        {
            Assert.Equal(expected, Rewards.Remaining(amount, cap, earned), 6);
        }

        [Fact]
        public void The_difficulty_multiplier_is_applied_once_to_the_credited_science()
        {
            Assert.Equal(9, Rewards.Credited(18, 0.5));
            Assert.Equal(0, Rewards.Credited(18, 0));
            Assert.Equal(18, Rewards.Credited(18, double.NaN));
        }

        /// <summary>Credits the three stages in order, as the game keeps the subject (single precision).</summary>
        private static float Fill(double? raw, double multiplier, out double paid)
        {
            var cap = (float)Rewards.CampaignCap(raw, Settings, GameOptions.Defaults);
            float earned = 0;
            paid = 0;
            foreach (var stage in new[] { DiscoveryState.Resolved, DiscoveryState.Surveyed, DiscoveryState.Characterized })
            {
                var share = Rewards.CampaignShare(stage, raw, GameModeKind.Career, Settings, GameOptions.Defaults);
                var pay = Rewards.Remaining(share, cap, earned);
                earned += (float)pay;
                paid += Rewards.Credited(pay, multiplier);
            }
            return earned;
        }

        [Theory]
        [InlineData(1.0)]
        [InlineData(1.5)] // shares of 2.25, 6.75 and 13.5: rounding each would overflow the cap
        [InlineData(2.5)]
        [InlineData(2.7)]
        [InlineData(7.0)]
        [InlineData(13.37)]
        [InlineData(null)]
        public void The_three_shares_fill_the_campaign_exactly(double? raw)
        {
            var cap = Rewards.CampaignCap(raw, Settings, GameOptions.Defaults);

            var earned = Fill(raw, 1, out _);

            Assert.Equal(cap, earned, 3);
            Assert.Equal(0, Rewards.Remaining(
                Rewards.CampaignShare(DiscoveryState.Resolved, raw, GameModeKind.Career, Settings, GameOptions.Defaults), (float)cap, earned));
        }

        [Fact]
        public void The_campaign_is_ten_thirty_and_sixty_percent_before_the_multiplier()
        {
            Assert.Equal(30, Rewards.CampaignCap(2, Settings, GameOptions.Defaults));
            Assert.Equal(3, Rewards.CampaignShare(DiscoveryState.Resolved, 2, GameModeKind.Career, Settings, GameOptions.Defaults), 10);
            Assert.Equal(9, Rewards.CampaignShare(DiscoveryState.Surveyed, 2, GameModeKind.Science, Settings, GameOptions.Defaults), 10);
            Assert.Equal(18, Rewards.CampaignShare(DiscoveryState.Characterized, 2, GameModeKind.Career, Settings, GameOptions.Defaults), 10);
            Assert.Equal(0, Rewards.CampaignShare(DiscoveryState.Surveyed, 2, GameModeKind.Sandbox, Settings, GameOptions.Defaults));

            Fill(2, 0.5, out var paid);
            Assert.Equal(15, paid, 10); // 1.5 + 4.5 + 9
        }

        [Fact]
        public void The_player_gets_the_same_rounded_science_as_the_stage_reward()
        {
            foreach (var stage in new[] { DiscoveryState.Resolved, DiscoveryState.Surveyed, DiscoveryState.Characterized })
            {
                var share = Rewards.CampaignShare(stage, 2.5, GameModeKind.Career, Settings, GameOptions.Defaults);
                Assert.Equal(Rewards.ForStage(stage, 2.5, GameModeKind.Career, 0.9, 1, Settings, GameOptions.Defaults).Science,
                    Rewards.Credited(share, 0.9));
            }
        }

        [Theory]
        [InlineData(DiscoveryState.Unknown, 0.0)]
        [InlineData(DiscoveryState.Resolved, 3.0)]
        [InlineData(DiscoveryState.Surveyed, 12.0)]
        [InlineData(DiscoveryState.Characterized, 30.0)]
        public void The_ceiling_follows_the_stages_reached(DiscoveryState reached, double expected)
        {
            Assert.Equal(expected, Rewards.CampaignCeiling(reached, 2, Settings, GameOptions.Defaults), 10);
        }

        [Fact]
        public void New_settings_have_defaults_and_reject_invalid_values()
        {
            Assert.Equal(6, Settings.ObserveBaseDays);
            Assert.Equal(30, Settings.StudyBaseDays);
            Assert.Equal(10, Settings.StudyMinDays);
            Assert.Equal(0, Settings.StudyMaxDays);
            Assert.Equal(2.5, Settings.MarginFactorAtLimit);
            Assert.Equal(2, Settings.MarginFactorFullFrom);
            Assert.Equal(1000, Settings.ObserveCost);
            Assert.Equal(2000, Settings.StudyCost);

            var warnings = new List<string>();
            var loaded = SkywatchSettings.Load(new[]
            {
                new KeyValuePair<string, string>("marginFactorFullFrom", "0"),
                new KeyValuePair<string, string>("marginFactorAtLimit", "0.5"),
                new KeyValuePair<string, string>("observeBaseDays", "x"),
                new KeyValuePair<string, string>("studyCost", "-1"),
            }, warnings);

            Assert.Equal(4, warnings.Count);
            Assert.Equal(2, loaded.MarginFactorFullFrom);
            Assert.Equal(2.5, loaded.MarginFactorAtLimit);
            Assert.Equal(6, loaded.ObserveBaseDays);
            Assert.Equal(2000, loaded.StudyCost);
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, true)]
        [InlineData(3, true)]
        public void An_activity_is_dropped_on_its_second_failed_evaluation(int failed, bool dropped)
        {
            Assert.Equal(dropped, ActivityRules.DropsAfterFailure(failed));
        }

        [Fact]
        public void A_survey_lasts_its_base_days_over_the_groups_total_speed()
        {
            var one = new[] { new SurveyInstrument("a", new ObservationCapability(10, 2, 1, ObservationTypes.WideFieldSurvey)) };
            var two = new[]
            {
                one[0], new SurveyInstrument("b", new ObservationCapability(8, 3, 1, ObservationTypes.WideFieldSurvey)),
            };

            Assert.Equal(30 * 21600 / 2.0, SurveyStartRules.DurationSeconds(one, 30, 21600));
            Assert.Equal(30 * 21600 / 5.0, SurveyStartRules.DurationSeconds(two, 30, 21600));
        }
    }
}
