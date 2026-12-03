using System.Collections.Generic;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-ksc-building, tests 1 to 3.</summary>
    public class ObservatoryLevelsTests
    {
        internal static DataNode Node(string reach = "2", string speed = "1.1", string capacity = "2",
            string surveyCost = "10", string funds = "50", string science = "5")
        {
            var node = new DataNode("LEVEL");
            Add(node, "reach", reach);
            Add(node, "speed", speed);
            Add(node, "capacity", capacity);
            Add(node, "surveyCost", surveyCost);
            Add(node, "upgradeFunds", funds);
            Add(node, "upgradeScience", science);
            return node;
        }

        private static void Add(DataNode node, string key, string value)
        {
            if (value != null) node.Add(key, value);
        }

        internal static SkywatchSettings Load(IList<DataNode> nodes, List<string> warnings = null) =>
            SkywatchSettings.Load(null, warnings ?? new List<string>(), nodes);

        [Fact]
        public void No_nodes_give_the_three_defaults()
        {
            var warnings = new List<string>();
            var s = Load(new List<DataNode>(), warnings);

            Assert.Empty(warnings);
            Assert.Equal(3, s.LevelCount);
            Assert.Equal(new[] { 1.0, 6.0, 13.0 }, new[] { s.Level(1).Reach, s.Level(2).Reach, s.Level(3).Reach });
            Assert.Equal(new[] { 0.0, 75000.0, 300000.0 },
                new[] { s.Level(1).UpgradeFunds, s.Level(2).UpgradeFunds, s.Level(3).UpgradeFunds });
            Assert.Equal(new[] { 0.0, 100.0, 250.0 },
                new[] { s.Level(1).UpgradeScience, s.Level(2).UpgradeScience, s.Level(3).UpgradeScience });
        }

        [Theory]
        [InlineData("speed", "0")]
        [InlineData("speed", null)]
        [InlineData("capacity", "1.5")]
        [InlineData("upgradeFunds", "-1")]
        public void A_bad_value_in_a_default_level_falls_back_with_a_warning(string key, string value)
        {
            var second = new DataNode("LEVEL");
            foreach (var pair in Node().Values)
            {
                if (pair.Key != key) second.Add(pair.Key, pair.Value);
            }
            if (value != null) second.Add(key, value);
            var warnings = new List<string>();

            var s = Load(new[] { Node(), second, Node() }, warnings);

            Assert.Contains(key, Assert.Single(warnings));
            Assert.Equal(3, s.LevelCount);
            var d = SkywatchSettings.Defaults.Level(2);
            var level = s.Level(2);
            Assert.Equal(key == "speed" ? d.Speed : 1.1, level.Speed);
            Assert.Equal(2, level.Capacity);
            Assert.Equal(key == "upgradeFunds" ? d.UpgradeFunds : 50, level.UpgradeFunds);
        }

        [Fact]
        public void A_complete_fourth_node_adds_a_level()
        {
            var warnings = new List<string>();
            var s = Load(new[] { Node(), Node(), Node(), Node(reach: "12") }, warnings);

            Assert.Empty(warnings);
            Assert.Equal(4, s.LevelCount);
            Assert.Equal(12, s.Level(4).Reach);
        }

        [Theory]
        [InlineData("model", "Pack/Models/dome")]
        [InlineData("modelScale", "1.4")]
        public void The_model_keys_are_no_longer_settings(string key, string value)
        {
            var second = Node();
            second.Add(key, value);
            var warnings = new List<string>();

            var s = Load(new[] { Node(), second, Node() }, warnings);

            var warning = Assert.Single(warnings);
            Assert.Contains("unknown key", warning);
            Assert.Contains(key, warning);
            Assert.Equal(3, s.LevelCount);
            Assert.Equal(1.1, s.Level(2).Speed);
        }

        [Fact]
        public void An_incomplete_fourth_node_is_dropped_with_the_later_ones()
        {
            var warnings = new List<string>();
            var s = Load(new[] { Node(), Node(), Node(), Node(science: null), Node() }, warnings);

            Assert.Equal(3, s.LevelCount);
            Assert.Contains(warnings, w => w.Contains("upgradeScience"));
            Assert.Contains(warnings, w => w.Contains("LEVEL 4"));
        }

        [Fact]
        public void Fewer_nodes_than_defaults_give_a_shorter_list()
        {
            Assert.Equal(2, Load(new[] { Node(), Node() }).LevelCount);
        }

        [Fact]
        public void The_first_level_has_no_price()
        {
            var warnings = new List<string>();
            var s = Load(new[] { Node(funds: "999", science: "abc") }, warnings);

            Assert.Empty(warnings);
            Assert.Equal(0, s.Level(1).UpgradeFunds);
            Assert.Equal(0, s.Level(1).UpgradeScience);
        }

        [Fact]
        public void Old_level_keys_are_ignored_and_point_to_level_nodes()
        {
            var warnings = new List<string>();
            var s = SkywatchSettings.Load(new[] { new KeyValuePair<string, string>("level1Reach", "7") }, warnings);

            Assert.Contains("LEVEL", Assert.Single(warnings));
            Assert.Equal(1, s.Level(1).Reach);
        }
    }
}
