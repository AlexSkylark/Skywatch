using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Compatibility;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Levels;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-ksc-building, tests 4 to 12.</summary>
    public class LevelPurchaseTests
    {
        // Invented values: three levels, the second with the same speed as the first.
        private static readonly SkywatchSettings Settings = ObservatoryLevelsTests.Load(new[]
        {
            ObservatoryLevelsTests.Node(reach: "2", speed: "1", capacity: "1"),
            ObservatoryLevelsTests.Node(reach: "6", speed: "1", capacity: "4", funds: "500", science: "7"),
            ObservatoryLevelsTests.Node(reach: "11", speed: "3", capacity: "5", funds: "900", science: "13"),
        });

        private static PurchaseDecision Decide(GameModeKind mode, int level, double balance, double price) =>
            LevelPurchase.Decide(mode, level, Settings, GameOptions.Defaults, balance, price);

        [Theory]
        [InlineData(GameModeKind.Sandbox)]
        [InlineData(GameModeKind.Other)]
        public void Without_discovery_there_is_nothing_to_buy(GameModeKind mode)
        {
            var d = Decide(mode, 1, 1e9, 0);

            Assert.Equal(PurchaseBlock.DiscoveryOff, d.Block);
            Assert.Equal(PurchaseCurrency.None, d.Currency);
            Assert.Equal(3, d.Level);
            Assert.Equal(0, d.NextLevel);
        }

        [Theory]
        [InlineData(GameModeKind.Career)]
        [InlineData(GameModeKind.Science)]
        public void The_highest_level_is_reported_before_the_balance(GameModeKind mode)
        {
            var d = Decide(mode, 3, 0, 100);

            Assert.Equal(PurchaseBlock.HighestLevel, d.Block);
            Assert.Empty(d.Changes);
        }

        [Fact]
        public void A_short_balance_names_the_currency_and_still_describes_the_offer()
        {
            var funds = Decide(GameModeKind.Career, 1, 499.99, 500);
            var science = Decide(GameModeKind.Science, 1, 6, 7);

            Assert.Equal(PurchaseBlock.NotEnoughFunds, funds.Block);
            Assert.Equal(PurchaseBlock.NotEnoughScience, science.Block);
            Assert.Equal(2, funds.NextLevel);
            Assert.Equal(500, funds.Price);
            Assert.NotEmpty(funds.Changes);
        }

        [Fact]
        public void The_final_price_decides_and_an_equal_balance_is_enough()
        {
            Assert.True(Decide(GameModeKind.Career, 1, 450, 450).CanBuy); // the game lowered the price
            Assert.False(Decide(GameModeKind.Career, 1, 500, 550).CanBuy); // or raised it
        }

        [Fact]
        public void Only_the_next_level_is_offered_at_its_price_for_the_mode()
        {
            Assert.Equal(500, LevelPurchase.BasePrice(GameModeKind.Career, 1, Settings));
            Assert.Equal(13, LevelPurchase.BasePrice(GameModeKind.Science, 2, Settings));
            Assert.Equal(0, LevelPurchase.BasePrice(GameModeKind.Science, 3, Settings));
            Assert.Equal(0, LevelPurchase.BasePrice(GameModeKind.Sandbox, 1, Settings));
            Assert.Equal(2, Decide(GameModeKind.Career, 1, 1e9, 500).NextLevel);
        }

        [Fact]
        public void Changes_list_only_what_differs()
        {
            var first = Decide(GameModeKind.Career, 1, 1e9, 500).Changes;
            var second = Decide(GameModeKind.Career, 2, 1e9, 900).Changes;

            Assert.Equal(new[] { LevelFeature.Reach, LevelFeature.Capacity, LevelFeature.Sectors },
                first.Select(c => c.Feature));
            Assert.Equal(6, first[0].To);
            Assert.Equal(new[] { LevelFeature.Reach, LevelFeature.Capacity, LevelFeature.Speed },
                second.Select(c => c.Feature));
        }

        [Fact]
        public void A_purchase_is_saved_once_and_leaves_running_activities_as_they_were()
        {
            var state = new ObservatoryState(1);
            var capability = new ObservationCapability(2, 1, 1, ObservationTypes.All);
            state.Start(ActivityKinds.SurveySurroundings, "Rhode",
                new[] { new SurveyInstrument("scope", capability) }, 0, 4, 21600);
            var decision = Decide(GameModeKind.Career, state.Level, 1e9, 500);

            Assert.True(LevelPurchase.Apply(state, decision, Settings));
            Assert.False(LevelPurchase.Apply(state, decision, Settings));

            var loaded = ObservatoryState.Load(state.Export(), 9, new[] { "scope" }, new List<string>());
            Assert.Equal(2, loaded.Level);
            Assert.Equal(2, Assert.Single(loaded.Activities).Instruments[0].Capability.Reach);
        }

        [Fact]
        public void A_blocked_decision_changes_nothing()
        {
            var state = new ObservatoryState(1);

            Assert.False(LevelPurchase.Apply(state, Decide(GameModeKind.Career, 1, 0, 500), Settings));
            Assert.Equal(1, state.Level);
        }

        [Fact]
        public void A_saved_level_above_the_list_works_as_the_highest_and_is_not_lowered()
        {
            var warnings = new List<string>();
            var saved = new ObservatoryState(1) { Level = 5 }.Export();

            var state = ObservatoryState.Load(saved, 9, new string[0], warnings, levelCount: Settings.LevelCount);

            Assert.Single(warnings);
            Assert.Equal(5, state.Level);
            Assert.Equal("5", state.Export().Get("level"));
            Assert.Equal(11, Settings.Level(state.Level).Reach);
            Assert.Equal(3, LevelPurchase.EffectiveLevel(state.Level, Settings));
            Assert.Equal(PurchaseBlock.HighestLevel, Decide(GameModeKind.Career, state.Level, 1e9, 0).Block);
        }

        [Theory]
        [InlineData(GameModeKind.Career, 2)]
        [InlineData(GameModeKind.Science, 2)]
        [InlineData(GameModeKind.Sandbox, 3)]
        [InlineData(GameModeKind.Other, 3)]
        public void The_shown_level_depends_on_the_mode(GameModeKind mode, int expected)
        {
            Assert.Equal(expected, LevelPurchase.DisplayLevel(mode, 2, Settings, GameOptions.Defaults));
        }

        [Theory]
        [InlineData(ObservatoryScene.SpaceCenter, true, ToolbarButtonMode.Auto, false)]
        [InlineData(ObservatoryScene.SpaceCenter, false, ToolbarButtonMode.Auto, true)]
        [InlineData(ObservatoryScene.SpaceCenter, true, ToolbarButtonMode.Always, true)]
        [InlineData(ObservatoryScene.TrackingStation, true, ToolbarButtonMode.Auto, true)]
        [InlineData(ObservatoryScene.TrackingStation, false, ToolbarButtonMode.Always, true)]
        [InlineData(ObservatoryScene.Other, false, ToolbarButtonMode.Always, false)]
        public void The_toolbar_button_replaces_a_missing_building(ObservatoryScene scene, bool available,
            ToolbarButtonMode mode, bool expected)
        {
            Assert.Equal(expected, EntryPoints.ShowsToolbarButton(scene, available, mode));
        }

        [Theory]
        [InlineData("ResearchBodies", true)]
        [InlineData("researchbodies", true)]
        [InlineData("ResearchBodiesAddon", false)]
        [InlineData("Skywatch", false)]
        public void ResearchBodies_is_detected_by_its_exact_assembly_name(string name, bool expected)
        {
            Assert.Equal(expected, ConflictingMods.HasResearchBodies(new[] { "Assembly-CSharp", name }));
        }
    }
}

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-compat-layer, Core tests 8 to 11: the construction budget route, projects and completion.</summary>
    public class LevelConstructionTests
    {
        private static readonly SkywatchSettings Settings = ObservatoryLevelsTests.Load(new[]
        {
            ObservatoryLevelsTests.Node(reach: "2", speed: "1", capacity: "1"),
            ObservatoryLevelsTests.Node(reach: "6", speed: "1", capacity: "4", funds: "500", science: "7"),
            ObservatoryLevelsTests.Node(reach: "11", speed: "3", capacity: "5", funds: "900", science: "13"),
        });

        private static PurchaseDecision Decide(GameModeKind mode, int level, double balance, double price,
            PurchaseRoute route = PurchaseRoute.ConstructionBudget, ConstructionProject project = null) =>
            LevelPurchase.Decide(mode, level, Settings, GameOptions.Defaults, balance, price, route, project);

        // ----- 8

        [Fact]
        public void The_construction_budget_does_not_need_the_funds_now()
        {
            var d = Decide(GameModeKind.Career, 1, 0, 500);

            Assert.True(d.CanBuy);
            Assert.Equal(2, d.NextLevel);
            Assert.Equal(500, d.Price);
        }

        [Fact]
        public void The_direct_route_is_the_default_and_still_checks_the_funds()
        {
            Assert.Equal(PurchaseBlock.NotEnoughFunds,
                LevelPurchase.Decide(GameModeKind.Career, 1, Settings, GameOptions.Defaults, 0, 500).Block);
            Assert.Equal(PurchaseBlock.NotEnoughFunds, Decide(GameModeKind.Career, 1, 0, 500, PurchaseRoute.Direct).Block);
        }

        [Fact]
        public void The_budget_route_still_blocks_without_discovery_and_at_the_highest_level_in_that_order()
        {
            Assert.Equal(PurchaseBlock.DiscoveryOff, Decide(GameModeKind.Sandbox, 3, 1e9, 0).Block);
            Assert.Equal(PurchaseBlock.HighestLevel, Decide(GameModeKind.Career, 3, 0, 0).Block);
        }

        [Fact]
        public void Science_ignores_the_route()
        {
            Assert.Equal(PurchaseBlock.NotEnoughScience, Decide(GameModeKind.Science, 1, 6, 7).Block);
            Assert.True(Decide(GameModeKind.Science, 1, 7, 7).CanBuy);
        }

        // ----- 10

        [Theory]
        [InlineData(PurchaseRoute.Direct)]
        [InlineData(PurchaseRoute.ConstructionBudget)]
        public void An_open_project_blocks_both_routes_and_carries_its_level(PurchaseRoute route)
        {
            var d = Decide(GameModeKind.Career, 1, 1e9, 500, route, new ConstructionProject(2, false));

            Assert.Equal(PurchaseBlock.UnderConstruction, d.Block);
            Assert.False(d.CanBuy);
            Assert.Equal(2, d.BuildingLevel);
            Assert.Equal(1, d.Level);
        }

        [Fact]
        public void An_open_project_comes_after_discovery_off_and_before_the_highest_level()
        {
            var project = new ConstructionProject(3, false);

            Assert.Equal(PurchaseBlock.DiscoveryOff, Decide(GameModeKind.Sandbox, 1, 0, 0, project: project).Block);
            Assert.Equal(PurchaseBlock.UnderConstruction, Decide(GameModeKind.Career, 3, 0, 0, project: project).Block);
        }

        [Fact]
        public void No_project_means_no_building_level()
        {
            Assert.Equal(0, Decide(GameModeKind.Career, 1, 1e9, 500).BuildingLevel);
        }

        // ----- 11

        [Fact]
        public void A_request_confirms_when_there_is_no_project_and_the_level_can_be_bought()
        {
            Assert.Equal(RequestAction.Confirm, LevelPurchase.Request(Decide(GameModeKind.Career, 1, 0, 500), null));
        }

        [Fact]
        public void A_request_gives_the_reason_when_there_is_no_project_and_it_cannot_be_bought()
        {
            Assert.Equal(RequestAction.ShowReason, LevelPurchase.Request(Decide(GameModeKind.Career, 3, 0, 0), null));
            Assert.Equal(RequestAction.ShowReason, LevelPurchase.Request(null, null));
        }

        [Fact]
        public void A_request_with_a_project_prioritises_it_and_then_offers_to_cancel()
        {
            var plain = new ConstructionProject(2, false);
            var priority = new ConstructionProject(2, true);

            Assert.Equal(RequestAction.Prioritise, LevelPurchase.Request(Decide(GameModeKind.Career, 1, 0, 500, project: plain), plain));
            Assert.Equal(RequestAction.OfferCancel, LevelPurchase.Request(Decide(GameModeKind.Career, 1, 0, 500, project: priority), priority));
        }

        // ----- 9

        private static CompletionResult Complete(ObservatoryState state, int requested,
            GameModeKind mode = GameModeKind.Career) =>
            LevelPurchase.Complete(state, requested, mode, GameOptions.Defaults, Settings);

        [Fact]
        public void The_next_level_is_applied()
        {
            var state = new ObservatoryState(1);

            Assert.Equal(CompletionResult.Applied, Complete(state, 2));
            Assert.Equal(2, state.Level);
        }

        [Fact]
        public void A_level_already_reached_is_not_applied()
        {
            var state = new ObservatoryState(1) { Level = 2 };

            Assert.Equal(CompletionResult.AlreadyAtLevel, Complete(state, 2));
            Assert.Equal(CompletionResult.AlreadyAtLevel, Complete(state, 1));
            Assert.Equal(2, state.Level);
        }

        [Fact]
        public void A_level_beyond_the_next_or_the_list_is_not_applied()
        {
            var state = new ObservatoryState(1);

            Assert.Equal(CompletionResult.NotTheNextLevel, Complete(state, 3));
            Assert.Equal(CompletionResult.NotTheNextLevel, Complete(state, 4));
            Assert.Equal(1, state.Level);
        }

        [Theory]
        [InlineData(GameModeKind.Sandbox)]
        [InlineData(GameModeKind.Other)]
        public void Nothing_is_applied_without_discovery(GameModeKind mode)
        {
            var state = new ObservatoryState(1);

            Assert.Equal(CompletionResult.DiscoveryOff, Complete(state, 2, mode));
            Assert.Equal(1, state.Level);
        }

        [Fact]
        public void An_applied_completion_survives_a_save_and_the_same_one_raises_once()
        {
            var state = new ObservatoryState(1);

            Assert.Equal(CompletionResult.Applied, Complete(state, 2));
            Assert.Equal(CompletionResult.AlreadyAtLevel, Complete(state, 2));

            var loaded = ObservatoryState.Load(state.Export(), 9, new string[0], new List<string>(),
                levelCount: Settings.LevelCount);
            Assert.Equal(2, loaded.Level);
        }
    }
}
