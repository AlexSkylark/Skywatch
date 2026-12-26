using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Activities;
using Skywatch.Core.Data;
using Skywatch.Core.Survey;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class HeldScienceTests
    {
        private const string Iota = "skywatchCampaign@IotaInSpaceHigh";
        private const string Tellus = "skywatchCampaign@TellusInSpaceHigh";

        [Theory]
        [InlineData(false, false, ScienceRoute.Direct)]
        [InlineData(false, true, ScienceRoute.Direct)]
        [InlineData(true, true, ScienceRoute.Queue)]
        [InlineData(true, false, ScienceRoute.Hold)]
        public void New_science_is_never_added_around_a_queue_that_takes_it(bool takesScience, bool ready, ScienceRoute expected)
        {
            Assert.Equal(expected, ScienceRouting.ForAward(takesScience, ready));
        }

        [Theory]
        [InlineData(true, true, ScienceRoute.Queue)]
        [InlineData(true, false, ScienceRoute.Hold)]
        [InlineData(false, false, ScienceRoute.Direct)]
        public void Held_science_waits_for_the_queue_unless_the_game_lost_it(bool exists, bool ready, ScienceRoute expected)
        {
            Assert.Equal(expected, ScienceRouting.ForHeld(exists, ready));
        }

        [Fact]
        public void Amounts_of_one_subject_add_up_and_leave_in_order()
        {
            var held = new HeldScience();
            held.Add(Iota, 1.5);
            held.Add(Tellus, 4);
            held.Add(Iota, 4.5);

            Assert.Equal(2, held.Count);
            Assert.Equal(Iota, held.First.SubjectId);
            Assert.Equal(6, held.First.Science);
            held.RemoveFirst();
            Assert.Equal(Tellus, held.First.SubjectId);
            held.RemoveFirst();
            held.RemoveFirst();
            Assert.Null(held.First);
        }

        [Theory]
        [InlineData(null, 5)]
        [InlineData("", 5)]
        [InlineData(Iota, 0)]
        [InlineData(Iota, -1)]
        [InlineData(Iota, double.NaN)]
        [InlineData(Iota, double.PositiveInfinity)]
        public void Nothing_that_cannot_be_paid_is_held(string subject, double science)
        {
            var held = new HeldScience();
            held.Add(subject, science);
            Assert.Equal(0, held.Count);
        }

        [Fact]
        public void It_is_saved_with_the_observatory()
        {
            var state = new ObservatoryState(1);
            state.HeldScience.Add(Iota, 12.3);
            state.HeldScience.Add(Tellus, 0.1);
            var warnings = new List<string>();

            var loaded = ObservatoryState.Load(state.Export(), 2, null, warnings);

            Assert.Empty(warnings);
            Assert.Equal(new[] { Iota, Tellus }, loaded.HeldScience.Awards.Select(a => a.SubjectId));
            Assert.Equal(new[] { 12.3, 0.1 }, loaded.HeldScience.Awards.Select(a => a.Science));
        }

        [Fact]
        public void A_save_with_nothing_held_has_no_node()
        {
            Assert.Empty(new ObservatoryState(1).Export().NodesNamed(HeldScience.NodeName));
        }

        [Fact]
        public void Corrupted_entries_are_skipped_with_a_warning()
        {
            var node = new DataNode(HeldScience.NodeName)
                .AddNode(new DataNode("AWARD").Add("subject", Iota).Add("science", "NaN"))
                .AddNode(new DataNode("AWARD").Add("science", "3"))
                .AddNode(new DataNode("AWARD").Add("subject", Tellus).Add("science", "3"));
            var held = new HeldScience();
            var warnings = new List<string>();

            held.Load(node, warnings);

            Assert.Equal(2, warnings.Count);
            Assert.Equal(Tellus, Assert.Single(held.Awards).SubjectId);
        }
    }
}
