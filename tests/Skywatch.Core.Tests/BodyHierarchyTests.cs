using Skywatch.Core.Discovery;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class BodyHierarchyTests
    {
        private static BodyDescriptor B(string name, string parent, bool root = false) =>
            new BodyDescriptor(name, parent, isHomeWorld: false, isRoot: root);

        [Fact]
        public void Ancestors_are_nearest_first()
        {
            var h = new BodyHierarchy(new[]
            {
                B("Ciro", null, root: true), B("Gael", "Ciro"), B("Iota", "Gael"), B("Tiny", "Iota"),
            });

            Assert.Empty(h.Warnings);
            Assert.Equal("Iota", h.GetParent("Tiny"));
            Assert.Equal(new[] { "Iota", "Gael", "Ciro" }, h.GetAncestors("Tiny"));
            Assert.Empty(h.GetAncestors("Ciro"));
        }

        [Fact]
        public void Missing_parent_becomes_root_with_warning()
        {
            var h = new BodyHierarchy(new[] { B("Sun", null, root: true), B("Orphan", "Ghost") });
            Assert.Null(h.GetParent("Orphan"));
            Assert.Single(h.Warnings);
        }

        [Fact]
        public void Cycle_is_cut_with_warning()
        {
            var h = new BodyHierarchy(new[] { B("A", "B"), B("B", "C"), B("C", "A") });
            Assert.NotEmpty(h.Warnings);
            // Every chain must terminate.
            Assert.True(h.GetAncestors("A").Count < 3);
            Assert.True(h.GetAncestors("B").Count < 3);
            Assert.True(h.GetAncestors("C").Count < 3);
        }

        [Fact]
        public void Root_flag_wins_over_parent_name()
        {
            var h = new BodyHierarchy(new[] { B("Sun", "Something", root: true) });
            Assert.Null(h.GetParent("Sun"));
            Assert.Empty(h.Warnings);
        }

        [Fact]
        public void Duplicate_keeps_first_with_warning()
        {
            var h = new BodyHierarchy(new[] { B("Sun", null, root: true), B("Duna", "Sun"), B("Duna", "Duna") });
            Assert.Equal("Sun", h.GetParent("Duna"));
            Assert.Single(h.Warnings);
        }

        [Fact]
        public void Unknown_body_has_no_parent()
        {
            var h = new BodyHierarchy(new[] { B("Sun", null, root: true) });
            Assert.Null(h.GetParent("Nowhere"));
            Assert.Empty(h.GetAncestors("Nowhere"));
            Assert.False(h.Contains("Nowhere"));
        }
    }
}
