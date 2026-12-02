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
