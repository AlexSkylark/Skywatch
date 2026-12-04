using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Compatibility;
using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-compat-layer, Core tests 1 to 7 (detection and what other mods may list).</summary>
    public class CompatibilityTests
    {
        private static BodyDescriptor B(string name, string parent, bool root = false) =>
            new BodyDescriptor(name, parent, isHomeWorld: false, isRoot: root);

        private static HashSet<string> Set(params string[] names) => new HashSet<string>(names);

        // ----- 1. detection

        [Fact]
        public void A_mod_is_found_by_an_exact_assembly_name_in_any_casing()
        {
            Assert.True(CompatibleMods.IsLoaded(new[] { "Other", "FOOMOD" }, "FooMod"));
            Assert.True(CompatibleMods.IsLoaded(new[] { "foo_adapter" }, "FooMod", "Foo_Adapter"));
        }

        [Fact]
        public void A_name_that_only_contains_it_is_not_found()
        {
            Assert.False(CompatibleMods.IsLoaded(new[] { "FooModX", "XFooMod", "Foo" }, "FooMod"));
        }

        [Fact]
        public void No_list_finds_nothing()
        {
            Assert.False(CompatibleMods.IsLoaded(null, "FooMod"));
            Assert.False(CompatibleMods.IsLoaded(new string[0], "FooMod"));
            Assert.False(CompatibleMods.IsLoaded(new[] { "FooMod" }));
            Assert.False(CompatibleMods.IsLoaded(new[] { "FooMod" }, (string[])null));
        }

        // ----- 2 and 3. unknown to other mods

        [Fact]
        public void Only_unknown_is_unknown_to_other_mods()
        {
            Assert.True(OtherModsView.IsUnknown(BodyPresentation.For(DiscoveryState.Unknown)));
            Assert.False(OtherModsView.IsUnknown(BodyPresentation.For(DiscoveryState.Resolved)));
            Assert.False(OtherModsView.IsUnknown(BodyPresentation.For(DiscoveryState.Surveyed)));
            Assert.False(OtherModsView.IsUnknown(BodyPresentation.For(DiscoveryState.Characterized)));
        }

        [Fact]
        public void The_unknown_set_is_exactly_the_unknown_ones()
        {
            var presentations = new Dictionary<string, BodyPresentation>
            {
                ["Ora"] = BodyPresentation.For(DiscoveryState.Unknown),
                ["Pell"] = BodyPresentation.For(DiscoveryState.Resolved),
                ["Quo"] = BodyPresentation.For(DiscoveryState.Unknown),
            };

            Assert.Equal(new[] { "Ora", "Quo" }, OtherModsView.UnknownBodies(presentations).OrderBy(n => n));
            Assert.Empty(OtherModsView.UnknownBodies(new Dictionary<string, BodyPresentation>()));
            Assert.Empty(OtherModsView.UnknownBodies<string>(null));
        }

        // ----- 4 to 7. frame selector cut

        [Fact]
        public void A_parent_with_one_unknown_and_one_known_child_loses_only_the_unknown_one()
        {
            var cut = OtherModsView.FrameSelectorCut(
                new[] { B("Ciro", null, root: true), B("Gael", "Ciro"), B("A", "Gael"), B("B", "Gael") }, Set("A"));

            Assert.Equal(new[] { "A" }, cut);
        }

        [Fact]
        public void An_unknown_planet_with_a_known_moon_stays()
        {
            var cut = OtherModsView.FrameSelectorCut(
                new[] { B("Ciro", null, root: true), B("Ora", "Ciro"), B("Moon", "Ora"), B("Pell", "Ciro") },
                Set("Ora"));

            Assert.Empty(cut);
        }

        [Fact]
        public void An_unknown_planet_whose_moons_are_all_unknown_goes_with_them()
        {
            var cut = OtherModsView.FrameSelectorCut(
                new[] { B("Ciro", null, root: true), B("Ora", "Ciro"), B("M1", "Ora"), B("M2", "Ora") },
                Set("Ora", "M1", "M2"));

            Assert.Equal(new[] { "M1", "M2", "Ora" }, cut.OrderBy(n => n));
        }

        [Fact]
        public void Three_levels_deep_keep_the_whole_chain_to_a_known_body()
        {
            var cut = OtherModsView.FrameSelectorCut(
                new[] { B("Ciro", null, root: true), B("Ora", "Ciro"), B("Mid", "Ora"), B("Tiny", "Mid") },
                Set("Ora", "Mid"));

            Assert.Empty(cut);
        }

        [Fact]
        public void Nothing_is_cut_when_every_body_is_known_and_the_root_is_never_cut()
        {
            var bodies = new[] { B("Ciro", null, root: true), B("Gael", "Ciro") };

            Assert.Empty(OtherModsView.FrameSelectorCut(bodies, Set()));
            Assert.Empty(OtherModsView.FrameSelectorCut(bodies, Set("Ciro")));
            Assert.Empty(OtherModsView.FrameSelectorCut(null, Set("Gael")));
        }
    }
}
