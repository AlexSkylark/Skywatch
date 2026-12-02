using System.Collections.Generic;
using System.Linq;
using Skywatch.Core.Catalog;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>The cases of docs/specs/v0.1-archive-visibility.md, with invented systems.</summary>
    public class ArchiveVisibilityTests
    {
        // Ciro (star) -> Gael (planet) -> Iota (moon) -> Speck (moon of a moon)
        //             -> Thalia (planet) -> Rhode (home world, a moon) -> nothing
        private static readonly List<BodyDescriptor> System_ = new List<BodyDescriptor>
        {
            new BodyDescriptor("Ciro", null, false, true),
            new BodyDescriptor("Gael", "Ciro", false, false),
            new BodyDescriptor("Iota", "Gael", false, false),
            new BodyDescriptor("Speck", "Iota", false, false),
            new BodyDescriptor("Thalia", "Ciro", false, false),
            new BodyDescriptor("Rhode", "Thalia", true, false),
        };

        private static readonly string[] Names = System_.Select(b => b.Name).ToArray();
        private static readonly BodyHierarchy Hierarchy = new BodyHierarchy(System_);

        private static DiscoveryLedger Ledger(DiscoveryState state)
        {
            var ledger = new DiscoveryLedger();
            foreach (var name in Names) ledger.Register(name, state);
            return ledger;
        }

        /// <summary>Rows as the archive builds them: nested under the parent of the hierarchy.</summary>
        private static List<ArchiveRow> Rows(params string[] names) =>
            names.Select(name => new ArchiveRow(name, global::System.Array.IndexOf(names, Hierarchy.GetParent(name))))
                .ToList();

        private static ArchiveView Evaluate(DiscoveryLedger ledger, IList<ArchiveRow> rows, IList<string> subjects,
            GameModeKind mode = GameModeKind.Career) =>
            ArchiveVisibility.Evaluate(rows, subjects, ledger, Hierarchy, mode, GameOptions.Defaults);

        private static string[] Listed(IList<ArchiveRow> rows, ArchiveView view) =>
            rows.Where((r, i) => view.RowListed[i]).Select(r => r.BodyName).ToArray();

        [Theory]
        [InlineData(GameModeKind.Sandbox)]
        [InlineData(GameModeKind.Other)]
        public void Modes_without_discovery_show_everything(GameModeKind mode)
        {
            var rows = Rows(Names);
            var view = Evaluate(Ledger(DiscoveryState.Unknown), rows, new[] { "Gael", null, "Nowhere" }, mode);

            Assert.Equal(Names, Listed(rows, view));
            Assert.All(view.RowRealIcon, Assert.True);
            Assert.All(view.SubjectShown, Assert.True);
            Assert.Empty(view.UnmappedSubjects);
            Assert.Empty(view.NotInHierarchy);
        }

        [Theory]
        [InlineData(GameModeKind.Career)]
        [InlineData(GameModeKind.Science)]
        public void Modes_with_discovery_hide_unknown_bodies(GameModeKind mode)
        {
            var view = ArchiveVisibility.Evaluate(Rows("Ciro"), new[] { "Gael" }, Ledger(DiscoveryState.Unknown),
                Hierarchy, mode, GameOptions.Defaults);

            Assert.False(view.RowListed[0]);
            Assert.False(view.SubjectShown[0]);
        }

        [Theory]
        [InlineData(DiscoveryState.Unknown, false, false)]
        [InlineData(DiscoveryState.Resolved, true, false)]
        [InlineData(DiscoveryState.Surveyed, true, true)]
        [InlineData(DiscoveryState.Characterized, true, true)]
        public void A_body_is_listed_from_resolved_and_seen_from_surveyed(DiscoveryState state, bool listed, bool realIcon)
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Gael", state);

            var body = ArchiveVisibility.Judge("Gael", ledger, Hierarchy, GameModeKind.Career, GameOptions.Defaults);

            Assert.Equal(listed, body.Listed);
            if (listed) Assert.Equal(realIcon, body.RealIcon);
        }

        [Fact]
        public void A_moon_never_shows_above_its_planet()
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Unknown);
            var rows = Rows(Names);

            var view = Evaluate(ledger, rows, new[] { "Iota", "Speck" });

            Assert.Equal(new[] { "Ciro", "Thalia", "Rhode" }, Listed(rows, view));
            Assert.Equal(new[] { false, false }, view.SubjectShown);

            ledger.ForceSet("Gael", DiscoveryState.Resolved);
            view = Evaluate(ledger, rows, new[] { "Iota", "Speck" });

            Assert.Equal(Names, Listed(rows, view));
            Assert.Equal(new[] { true, true }, view.SubjectShown);
            // The moon shows at its planet's visible state: not seen yet.
            Assert.False(view.RowRealIcon[2]);
        }

        [Fact]
        public void Every_listed_body_has_its_ancestors_listed()
        {
            var rows = Rows(Names);
            var states = new[] { DiscoveryState.Unknown, DiscoveryState.Resolved, DiscoveryState.Characterized };
            var combinations = (int)global::System.Math.Pow(states.Length, Names.Length);
            for (var combination = 0; combination < combinations; combination++)
            {
                var ledger = new DiscoveryLedger();
                var rest = combination;
                foreach (var name in Names)
                {
                    ledger.Register(name, states[rest % states.Length]);
                    rest /= states.Length;
                }

                var view = Evaluate(ledger, rows, null);

                for (var i = 0; i < rows.Count; i++)
                {
                    if (!view.RowListed[i]) continue;
                    var listed = Listed(rows, view);
                    Assert.All(Hierarchy.GetAncestors(rows[i].BodyName), a => Assert.Contains(a, listed));
                }
            }
        }

        [Fact]
        public void The_star_and_a_home_world_that_is_a_moon_are_listed_in_a_new_game()
        {
            var ledger = new DiscoveryLedger();
            DiscoverySetup.Initialize(ledger, Hierarchy, System_, "Rhode", GameModeKind.Career, GameOptions.Defaults, overwrite: false,
                bodiesWithVessels: new string[0]);
            var rows = Rows(Names);

            var listed = Listed(rows, Evaluate(ledger, rows, null));

            Assert.Contains("Ciro", listed);
            Assert.Contains("Rhode", listed);
            Assert.DoesNotContain("Gael", listed);
        }

        [Fact]
        public void Subjects_follow_their_body_and_unknown_cases_are_shown_and_flagged()
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Unknown);

            var view = Evaluate(ledger, null, new[] { "Thalia", "Gael", "Nowhere", null });

            Assert.Equal(new[] { true, false, true, true }, view.SubjectShown);
            Assert.Equal(new[] { "Nowhere" }, view.NotInHierarchy);
            Assert.Equal(new[] { 3 }, view.UnmappedSubjects);
        }

        [Fact]
        public void A_row_outside_the_hierarchy_is_left_as_given_and_flagged()
        {
            var rows = new List<ArchiveRow> { new ArchiveRow("Ciro", -1), new ArchiveRow("Barycentre", 0) };

            var view = Evaluate(Ledger(DiscoveryState.Characterized), rows, new[] { "Barycentre" });

            Assert.Equal(new[] { true, true }, view.RowListed);
            Assert.True(view.RowRealIcon[1]);
            Assert.Equal(new[] { "Barycentre" }, view.NotInHierarchy); // once, though row and subject name it
        }

        [Fact]
        public void A_row_under_a_removed_row_goes_with_it()
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Unknown);
            var rows = new List<ArchiveRow>
            {
                new ArchiveRow("Ciro", -1), new ArchiveRow("Gael", 0), new ArchiveRow("Barycentre", 1),
                new ArchiveRow("Thalia", 0),
            };

            var view = Evaluate(ledger, rows, null);

            Assert.Equal(new[] { "Ciro", "Thalia" }, Listed(rows, view));
        }

        [Fact]
        public void Removing_rows_keeps_the_order_of_the_others()
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Unknown);
            var rows = Rows("Thalia", "Gael", "Ciro", "Rhode");

            Assert.Equal(new[] { "Thalia", "Ciro", "Rhode" }, Listed(rows, Evaluate(ledger, rows, null)));
        }

        [Fact]
        public void The_order_of_subjects_does_not_change_the_decisions()
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Iota", DiscoveryState.Unknown);
            var subjects = new[] { "Gael", "Iota", "Speck", "Thalia" };

            var forward = Evaluate(ledger, null, subjects);
            var backward = Evaluate(ledger, null, subjects.Reverse().ToArray());

            Assert.Equal(forward.SubjectShown, backward.SubjectShown.Reverse());
        }

        [Fact]
        public void Lowering_a_body_hides_its_campaign_until_it_is_resolved_again()
        {
            var ledger = Ledger(DiscoveryState.Characterized);
            ledger.ForceSet("Gael", DiscoveryState.Resolved);
            var subjects = new[] { "Gael" };
            Assert.True(Evaluate(ledger, null, subjects).SubjectShown[0]);

            ledger.ForceSet("Gael", DiscoveryState.Unknown);
            Assert.False(Evaluate(ledger, null, subjects).SubjectShown[0]);

            ledger.ForceSet("Gael", DiscoveryState.Resolved);
            Assert.True(Evaluate(ledger, null, subjects).SubjectShown[0]);
        }

        private static KeyValuePair<string, string> Match(string id, string body) =>
            new KeyValuePair<string, string>(id, body);

        [Fact]
        public void The_games_reading_of_a_subject_wins()
        {
            Assert.Equal("Gael", ArchiveVisibility.SubjectBody("Gael", new[] { Match("Thalia", "Thalia") }));
        }

        [Fact]
        public void Without_it_the_longest_name_in_the_id_wins()
        {
            // "@Gael" also matches an id about "Gaelita".
            var matches = new[] { Match("Gael", "Gael"), Match("Gaelita", "Gaelita") };

            Assert.Equal("Gaelita", ArchiveVisibility.SubjectBody("", matches));
            Assert.Equal("Gaelita", ArchiveVisibility.SubjectBody(null, matches.Reverse()));
        }

        [Fact]
        public void A_renamed_body_is_returned_under_its_body_name()
        {
            Assert.Equal("Slate", ArchiveVisibility.SubjectBody(null, new[] { Match("Thatmo", "Slate") }));
        }

        [Fact]
        public void Without_any_candidate_the_subject_has_no_body()
        {
            Assert.Null(ArchiveVisibility.SubjectBody(null, new KeyValuePair<string, string>[0]));
        }
    }
}
