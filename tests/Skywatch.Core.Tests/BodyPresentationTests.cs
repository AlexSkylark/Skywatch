using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>One test per state: the visibility table of docs/specs/v0.01-hide-bodies.md.</summary>
    public class BodyPresentationTests
    {
        [Fact]
        public void Unknown_shows_nothing()
        {
            var p = BodyPresentation.For(DiscoveryState.Unknown);
            Assert.False(p.ShowBody);
            Assert.False(p.ShowOrbit);
            Assert.False(p.ShowName);
            Assert.False(p.Focusable);
            Assert.False(p.Targetable);
        }

        [Fact]
        public void Resolved_shows_orbit_and_name_only()
        {
            var p = BodyPresentation.For(DiscoveryState.Resolved);
            Assert.False(p.ShowBody);
            Assert.True(p.ShowOrbit);
            Assert.True(p.ShowName);
            Assert.False(p.Focusable);
            Assert.False(p.Targetable);
        }

        [Fact]
        public void Surveyed_shows_everything_but_is_not_targetable()
        {
            var p = BodyPresentation.For(DiscoveryState.Surveyed);
            Assert.True(p.ShowBody);
            Assert.True(p.ShowOrbit);
            Assert.True(p.ShowName);
            Assert.True(p.Focusable);
            Assert.False(p.Targetable);
            Assert.False(p.IsFull);
        }

        [Fact]
        public void Characterized_is_full()
        {
            var p = BodyPresentation.For(DiscoveryState.Characterized);
            Assert.True(p.IsFull);
        }

        [Fact]
        public void Out_of_range_state_is_treated_as_Unknown()
        {
            Assert.Equal(BodyPresentation.For(DiscoveryState.Unknown), BodyPresentation.For((DiscoveryState)42));
        }

        [Fact]
        public void Each_step_only_adds_elements()
        {
            // A higher state never shows less than a lower one; the moon checks rely on this.
            var states = new[]
            {
                DiscoveryState.Unknown, DiscoveryState.Resolved, DiscoveryState.Surveyed, DiscoveryState.Characterized,
            };
            for (var i = 1; i < states.Length; i++)
            {
                var lower = BodyPresentation.For(states[i - 1]);
                var higher = BodyPresentation.For(states[i]);
                Assert.True(!lower.ShowBody || higher.ShowBody);
                Assert.True(!lower.ShowOrbit || higher.ShowOrbit);
                Assert.True(!lower.ShowName || higher.ShowName);
                Assert.True(!lower.Focusable || higher.Focusable);
                Assert.True(!lower.Targetable || higher.Targetable);
            }
        }

        [Fact]
        public void ToString_lists_every_element()
        {
            Assert.Equal("body=no orbit=yes name=yes focus=no target=no",
                BodyPresentation.For(DiscoveryState.Resolved).ToString());
        }
    }
}
