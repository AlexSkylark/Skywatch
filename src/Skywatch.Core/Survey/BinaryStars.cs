using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Survey
{
    /// <summary>What a report or the details say about a star that shares a point with others.</summary>
    public enum BinarySign
    {
        /// <summary>The star is not in a star point (or alone in one): the fixed star line stands.</summary>
        None = 0,

        /// <summary>
        /// Some partner is still Unknown: the star swings around an unseen point, as Sirius did before its companion
        /// was seen. Never a count, a name, a position or a magnitude of an unknown star.
        /// </summary>
        Unseen = 1,

        /// <summary>Every partner is visible Resolved or above: they circle a common centre.</summary>
        Known = 2,
    }

    /// <summary>
    /// Binary and multiple stars (docs/specs/v0.1-points.md, "Binary and multiple stars"). The partners of a star of a
    /// star point are the other stars of the same point; with nested star points, the stars of the outermost one.
    /// </summary>
    public static class BinaryStars
    {
        /// <summary>The other stars of the point the star belongs to, in body order; empty if it has none.</summary>
        public static IList<string> PartnersOf(SeenSystem system, string star)
        {
            var partners = new List<string>();
            if (system == null) return partners;
            foreach (var member in system.StarGroup(star))
            {
                if (member != star) partners.Add(member);
            }
            return partners;
        }

        /// <summary>
        /// <see cref="BinarySign.Unseen"/> when some partner is visible Unknown, <see cref="BinarySign.Known"/> when
        /// every partner is visible Resolved or above, <see cref="BinarySign.None"/> for a star with no partners.
        /// </summary>
        public static BinarySign SignOf(DiscoveryLedger ledger, SeenSystem system, string star)
        {
            if (ledger == null || system == null) return BinarySign.None;
            var partners = PartnersOf(system, star);
            if (partners.Count == 0) return BinarySign.None;
            foreach (var partner in partners)
            {
                if (PointRules.StateOf(ledger, system, partner) < DiscoveryState.Resolved) return BinarySign.Unseen;
            }
            return BinarySign.Known;
        }

        /// <summary>
        /// The lines of a report with the sign of every star that has partners. Call it once the whole survey's
        /// confirmations are applied, so two stars confirmed together both read <see cref="BinarySign.Known"/>; the sign
        /// is then saved in the line and never recomputed.
        /// </summary>
        public static IList<ReportLine> WithSigns(IList<ReportLine> lines, DiscoveryLedger ledger, SeenSystem system)
        {
            var result = new List<ReportLine>();
            if (lines == null) return result;
            foreach (var line in lines)
            {
                var sign = line.Magnitude.HasValue ? BinarySign.None : SignOf(ledger, system, line.BodyName);
                result.Add(sign == BinarySign.None
                    ? line
                    : new ReportLine(line.BodyName, line.ParentName, line.Magnitude, line.Margin, line.ParentIsStar, sign));
            }
            return result;
        }
    }
}
