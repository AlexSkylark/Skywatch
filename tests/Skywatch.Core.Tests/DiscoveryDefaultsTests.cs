using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// Uses both stock and invented names on purpose: the rules must work for planet packs.
    /// </summary>
    public class DiscoveryDefaultsTests
    {
        [Theory]
        [InlineData("Kerbin", "Sun")]
        [InlineData("Rhode", "Ciro")] // a planet-pack style system
        public void Home_world_starts_Characterized(string home, string star)
        {
            var body = new BodyDescriptor(home, star, isHomeWorld: true, isRoot: false);
            Assert.Equal(DiscoveryState.Characterized, DiscoveryDefaults.InitialState(body, home));
        }

        [Fact]
        public void Root_star_starts_Characterized()
        {
            var star = new BodyDescriptor("Ciro", null, isHomeWorld: false, isRoot: true);
            Assert.Equal(DiscoveryState.Characterized, DiscoveryDefaults.InitialState(star, "Rhode"));
        }

        [Fact]
        public void Moons_of_home_world_start_Characterized()
        {
            var moon = new BodyDescriptor("Mun", "Kerbin", isHomeWorld: false, isRoot: false);
            Assert.Equal(DiscoveryState.Characterized, DiscoveryDefaults.InitialState(moon, "Kerbin"));
        }

        [Theory]
        [InlineData("Duna", "Sun")]
        [InlineData("Ike", "Duna")]
        [InlineData("Sarnus", "Sun")]
        public void Everything_else_starts_Unknown(string name, string parent)
        {
            var body = new BodyDescriptor(name, parent, isHomeWorld: false, isRoot: false);
            Assert.Equal(DiscoveryState.Unknown, DiscoveryDefaults.InitialState(body, "Kerbin"));
        }

        [Theory]
        [InlineData(GameModeKind.Career)]
        [InlineData(GameModeKind.Science)]
        public void Career_and_Science_hide_bodies(GameModeKind mode)
        {
            var body = new BodyDescriptor("Sarnus", "Sun", isHomeWorld: false, isRoot: false);
            Assert.True(DiscoveryDefaults.HidesBodies(mode));
            Assert.Equal(DiscoveryState.Unknown, DiscoveryDefaults.InitialState(body, "Kerbin", mode));
        }

        [Theory]
        [InlineData(GameModeKind.Sandbox)]
        [InlineData(GameModeKind.Other)]
        public void Sandbox_and_other_modes_start_everything_Characterized(GameModeKind mode)
        {
            var body = new BodyDescriptor("Iota", "Gael", isHomeWorld: false, isRoot: false);
            Assert.False(DiscoveryDefaults.HidesBodies(mode));
            Assert.Equal(DiscoveryState.Characterized, DiscoveryDefaults.InitialState(body, "Rhode", mode));
        }
    }
}
