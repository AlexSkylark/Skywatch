#if DEBUG
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class PresentationCheckTests
    {
        private static ObservedPresentation All(bool value) => new ObservedPresentation
        {
            ShowBody = value, ShowOrbit = value, ShowName = value, Focusable = value, Targetable = value,
        };

        [Fact]
        public void Matching_observation_has_no_mismatches()
        {
            Assert.Empty(PresentationCheck.Mismatches(BodyPresentation.For(DiscoveryState.Unknown), All(false)));
            Assert.Empty(PresentationCheck.Mismatches(BodyPresentation.For(DiscoveryState.Characterized), All(true)));
        }

        [Fact]
        public void Lists_every_wrong_element_in_table_order()
        {
            var problems = PresentationCheck.Mismatches(BodyPresentation.For(DiscoveryState.Resolved), All(true));
            Assert.Equal(new[] { "body shown", "focus allowed", "target allowed" }, problems);
        }

        [Fact]
        public void Reports_hidden_elements_that_should_show()
        {
            var problems = PresentationCheck.Mismatches(BodyPresentation.For(DiscoveryState.Surveyed), All(false));
            Assert.Equal(new[] { "body hidden", "orbit hidden", "name hidden", "focus blocked" }, problems);
        }

        [Fact]
        public void Unobserved_elements_are_skipped()
        {
            var observed = new ObservedPresentation { ShowOrbit = false };
            Assert.Empty(PresentationCheck.Mismatches(BodyPresentation.For(DiscoveryState.Unknown), observed));
            Assert.Empty(PresentationCheck.Mismatches(BodyPresentation.For(DiscoveryState.Surveyed),
                new ObservedPresentation()));
        }

        [Fact]
        public void Child_above_parent_is_reported_per_element()
        {
            var parent = new ObservedPresentation { ShowBody = false, ShowOrbit = true, ShowName = false };
            var child = new ObservedPresentation { ShowBody = true, ShowOrbit = true, ShowName = null };

            Assert.Equal(new[] { "body" }, PresentationCheck.AboveParent(child, parent));
        }

        [Fact]
        public void Child_at_or_below_parent_passes()
        {
            Assert.Empty(PresentationCheck.AboveParent(All(false), All(true)));
            Assert.Empty(PresentationCheck.AboveParent(All(true), All(true)));
        }

        [Fact]
        public void Describe_formats_a_fail_detail()
        {
            Assert.Equal("Iota (orbit shown, name shown)",
                PresentationCheck.Describe("Iota", new[] { "orbit shown", "name shown" }));
            Assert.Equal("Iota", PresentationCheck.Describe("Iota", new string[0]));
        }
    }
}
#endif
