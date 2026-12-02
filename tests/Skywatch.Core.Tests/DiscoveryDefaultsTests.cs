using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// Uses both stock and invented names on purpose: the rules must work for planet packs.
    /// </summary>
    public class DiscoveryDefaultsTests
    {
        // Stock radii and semi-major axes (metres).
        private static List<BodyDescriptor> StockHome() => new List<BodyDescriptor>
        {
            new BodyDescriptor("Sun", null, isHomeWorld: false, isRoot: true, radius: 261600000),
            new BodyDescriptor("Kerbin", "Sun", isHomeWorld: true, isRoot: false, radius: 600000, semiMajorAxis: 13599840256),
            new BodyDescriptor("Mun", "Kerbin", isHomeWorld: false, isRoot: false, radius: 200000, semiMajorAxis: 12000000),
            new BodyDescriptor("Minmus", "Kerbin", isHomeWorld: false, isRoot: false, radius: 60000, semiMajorAxis: 47000000),
            new BodyDescriptor("Duna", "Sun", isHomeWorld: false, isRoot: false, radius: 320000, semiMajorAxis: 20726155264),
            new BodyDescriptor("Ike", "Duna", isHomeWorld: false, isRoot: false, radius: 130000, semiMajorAxis: 3200000),
        };

        private static DiscoveryState StateOf(IList<KeyValuePair<BodyDescriptor, DiscoveryState>> states, string name) =>
            states.Single(s => s.Key.Name == name).Value;

        [Theory]
        [InlineData("Kerbin", "Sun")]
        [InlineData("Rhode", "Ciro")] // a planet-pack style system
        public void Home_world_starts_Characterized(string home, string star)
        {
            var body = new BodyDescriptor(home, star, isHomeWorld: true, isRoot: false);
            Assert.Equal(DiscoveryState.Characterized, DiscoveryDefaults.InitialState(body, home, GameModeKind.Career, null, GameOptions.Defaults));
        }

        [Fact]
        public void Root_star_starts_Characterized()
        {
            var star = new BodyDescriptor("Ciro", null, isHomeWorld: false, isRoot: true);
            Assert.Equal(DiscoveryState.Characterized, DiscoveryDefaults.InitialState(star, "Rhode", GameModeKind.Career, null, GameOptions.Defaults));
        }

        [Fact]
        public void Stock_system_starts_with_Mun_Characterized_and_Minmus_Unknown()
        {
            var states = DiscoveryDefaults.InitialStates(StockHome(), "Kerbin", GameModeKind.Career, GameOptions.Defaults);

            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Sun"));
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Kerbin"));
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Mun"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Minmus"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Duna"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Ike"));
        }

        [Fact]
        public void Apparent_size_wins_over_radius()
        {
            // Big but far away vs small but close: the close one looks larger from the home world.
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Vasto", "Rhode", false, false, radius: 900000, semiMajorAxis: 300000000), // 0.003
                new BodyDescriptor("Pico", "Rhode", false, false, radius: 50000, semiMajorAxis: 5000000),     // 0.01
            };

            Assert.Equal("Pico", DiscoveryDefaults.MostProminentHomeMoon(bodies, "Rhode"));
            var states = DiscoveryDefaults.InitialStates(bodies, "Rhode", GameModeKind.Science, GameOptions.Defaults);
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Pico"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Vasto"));
        }

        [Fact]
        public void Home_world_without_moons_has_no_prominent_moon()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Gael", "Ciro", false, false),
                new BodyDescriptor("Iota", "Gael", false, false, radius: 100000, semiMajorAxis: 1000000),
            };

            Assert.Null(DiscoveryDefaults.MostProminentHomeMoon(bodies, "Rhode"));
            var states = DiscoveryDefaults.InitialStates(bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults);
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Rhode"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Gael"));
            Assert.Equal(DiscoveryState.Unknown, StateOf(states, "Iota"));
        }

        [Fact]
        public void A_single_moon_starts_Characterized_even_without_orbit_data()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Luma", "Rhode", false, false),
            };

            var states = DiscoveryDefaults.InitialStates(bodies, "Rhode", GameModeKind.Career, GameOptions.Defaults);
            Assert.Equal(DiscoveryState.Characterized, StateOf(states, "Luma"));
        }

        [Fact]
        public void Tie_goes_to_the_first_moon_in_body_order()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Alfa", "Rhode", false, false, radius: 100000, semiMajorAxis: 10000000),
                new BodyDescriptor("Beta", "Rhode", false, false, radius: 100000, semiMajorAxis: 10000000),
            };

            Assert.Equal("Alfa", DiscoveryDefaults.MostProminentHomeMoon(bodies, "Rhode"));
            bodies.Reverse();
            Assert.Equal("Beta", DiscoveryDefaults.MostProminentHomeMoon(bodies, "Rhode"));
        }

        [Fact]
        public void Moon_without_orbit_data_never_beats_one_with_data()
        {
            var bodies = new List<BodyDescriptor>
            {
                new BodyDescriptor("Ciro", null, false, true),
                new BodyDescriptor("Rhode", "Ciro", true, false),
                new BodyDescriptor("Fantasma", "Rhode", false, false),
                new BodyDescriptor("Real", "Rhode", false, false, radius: 1000, semiMajorAxis: 100000000),
            };

            Assert.Equal("Real", DiscoveryDefaults.MostProminentHomeMoon(bodies, "Rhode"));
        }

        [Theory]
        [InlineData(0, 1000)]
        [InlineData(1000, 0)]
        [InlineData(-5, 1000)]
        [InlineData(double.NaN, 1000)]
        [InlineData(1000, double.PositiveInfinity)]
        public void Invalid_orbit_data_gives_zero_apparent_size(double radius, double sma)
        {
            var moon = new BodyDescriptor("Luma", "Rhode", false, false, radius, sma);
            Assert.Equal(0, DiscoveryDefaults.ApparentSize(moon));
        }

        [Theory]
        [InlineData("Duna", "Sun")]
        [InlineData("Ike", "Duna")]
        [InlineData("Sarnus", "Sun")]
        public void Everything_else_starts_Unknown(string name, string parent)
        {
            var body = new BodyDescriptor(name, parent, isHomeWorld: false, isRoot: false);
            Assert.Equal(DiscoveryState.Unknown, DiscoveryDefaults.InitialState(body, "Kerbin", GameModeKind.Career, "Mun", GameOptions.Defaults));
        }

        [Theory]
        [InlineData(GameModeKind.Career)]
        [InlineData(GameModeKind.Science)]
        public void Career_and_Science_hide_bodies(GameModeKind mode)
        {
            var body = new BodyDescriptor("Sarnus", "Sun", isHomeWorld: false, isRoot: false);
            Assert.True(DiscoveryDefaults.HidesBodies(mode, GameOptions.Defaults));
            Assert.Equal(DiscoveryState.Unknown, DiscoveryDefaults.InitialState(body, "Kerbin", mode, "Mun", GameOptions.Defaults));
        }

        [Theory]
        [InlineData(GameModeKind.Sandbox)]
        [InlineData(GameModeKind.Other)]
        public void Sandbox_and_other_modes_start_everything_Characterized(GameModeKind mode)
        {
            Assert.False(DiscoveryDefaults.HidesBodies(mode, GameOptions.Defaults));
            var states = DiscoveryDefaults.InitialStates(StockHome(), "Kerbin", mode, GameOptions.Defaults);
            Assert.All(states, s => Assert.Equal(DiscoveryState.Characterized, s.Value));
        }
    }
}
