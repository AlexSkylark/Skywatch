using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Discovery;
using Skywatch.Core.Data;

namespace Skywatch.Core.Survey
{
    /// <summary>The flavour sentence sets of reports. Each has <see cref="ReportRules.VariantCount"/> variants.</summary>
    public enum VariantSet
    {
        SeenNearLimit = 0,
        SeenClear = 1,
        SeenVeryBright = 2,
        OrbitMoon = 3,
        OrbitPlanet = 4,
        ObserveNearLimit = 5,
        ObserveClear = 6,
        ObserveVeryBright = 7,
        StudyMoon = 8,
        StudyPlanet = 9,

        /// <summary>A star of a pair found before its partner: it swings around an unseen point.</summary>
        BinaryUnseen = 10,

        /// <summary>A star of a pair whose partners are known: they circle a common centre.</summary>
        BinaryKnown = 11,
    }

    /// <summary>The choices of an Observe or Study report.</summary>
    public sealed class BodyReportVariants
    {
        public BodyReportVariants(VariantSet? set, int index, int closing)
        {
            Set = set;
            Index = index;
            Closing = closing;
        }

        /// <summary>The set of the flavour sentence; null when the sentence is fixed (a studied star).</summary>
        public VariantSet? Set { get; }

        public int Index { get; }
        public int Closing { get; }
    }

    /// <summary>The two sentences chosen for one body line (or the one of a star of a pair).</summary>
    public sealed class LineVariants
    {
        public LineVariants(VariantSet seen, int seenIndex, VariantSet orbit, int orbitIndex)
        {
            Seen = seen;
            SeenIndex = seenIndex;
            Orbit = orbit;
            OrbitIndex = orbitIndex;
        }

        /// <summary>The variant of a star line that carries a binary sign: "&lt;Name&gt;, a star: &lt;variant&gt;".</summary>
        public LineVariants(VariantSet binary, int binaryIndex)
        {
            Seen = binary;
            SeenIndex = binaryIndex;
            Orbit = binary;
            OrbitIndex = binaryIndex;
            IsBinary = true;
        }

        /// <summary>True for a star line with a binary sign: only <see cref="Seen"/>/<see cref="SeenIndex"/> are used.</summary>
        public bool IsBinary { get; }

        public VariantSet Seen { get; }
        public int SeenIndex { get; }
        public VariantSet Orbit { get; }
        public int OrbitIndex { get; }
    }

    /// <summary>All choices of one report.</summary>
    public sealed class ReportVariants
    {
        public ReportVariants(IList<LineVariants> lines, int closing)
        {
            Lines = lines;
            Closing = closing;
        }

        /// <summary>One entry per report line, in order; null for a star (its sentence is fixed).</summary>
        public IList<LineVariants> Lines { get; }

        public int Closing { get; }
    }

    /// <summary>
    /// The rules behind a report's text: line order, how each body was seen, and which variant of each sentence set is
    /// used. Deterministic from what the report saves; the sentences themselves live in the KSP layer. In every set the
    /// plain variants come first, then the Kerbal ones.
    /// </summary>
    public static class ReportRules
    {
        public const int PlainVariants = 3;
        public const int KerbalVariants = 2;
        public const int VariantCount = PlainVariants + KerbalVariants;

        private const double VeryBrightBelow = -5;
        private const double NearLimitMargin = 1;

        public static bool IsKerbal(int index) => index >= PlainVariants;

        public static bool IsVeryBright(double magnitude) => magnitude < VeryBrightBelow;

        /// <summary>
        /// Report order: the confirmation order (brightest first), except that a confirmed parent moves ahead of its own
        /// confirmed moon. Bodies unrelated to each other keep their relative order.
        /// </summary>
        public static IList<ConfirmedTarget> Order(IList<ConfirmedTarget> confirmed, BodyHierarchy hierarchy)
        {
            var result = new List<ConfirmedTarget>();
            if (confirmed == null) return result;

            var byId = new Dictionary<string, ConfirmedTarget>(StringComparer.Ordinal);
            foreach (var c in confirmed) byId[c.Id] = c;

            var added = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in confirmed)
            {
                if (hierarchy != null)
                {
                    var ancestors = hierarchy.GetAncestors(c.Id);
                    // Ancestors are listed nearest first; add the outermost one first.
                    for (var i = ancestors.Count - 1; i >= 0; i--)
                    {
                        if (byId.TryGetValue(ancestors[i], out var ancestor) && added.Add(ancestor.Id)) result.Add(ancestor);
                    }
                }
                if (added.Add(c.Id)) result.Add(c);
            }
            return result;
        }

        /// <summary>
        /// How a body with a magnitude was seen. <paramref name="margin"/> is the stored one; without it (older reports)
        /// reach − magnitude is used, and without that either, the clear band.
        /// </summary>
        public static VariantSet Band(double? magnitude, double? margin, double? reach)
        {
            if (magnitude.HasValue && IsVeryBright(magnitude.Value)) return VariantSet.SeenVeryBright;
            var m = margin ?? (magnitude.HasValue && reach.HasValue ? reach.Value - magnitude.Value : (double?)null);
            return m.HasValue && m.Value < NearLimitMargin ? VariantSet.SeenNearLimit : VariantSet.SeenClear;
        }

        /// <summary>The report's variant seed: the activity's, or one derived from the report time for older reports.</summary>
        public static ulong Seed(ActivityReport report) =>
            report.Seed ?? StableHash.Fnv1a(report.UT.ToString("R", CultureInfo.InvariantCulture));

        public static ReportVariants Choose(ActivityReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            var seed = Seed(report);
            var uses = new int[Enum.GetValues(typeof(VariantSet)).Length, VariantCount];
            var kerbalLineUsed = false;
            var lines = new List<LineVariants>();

            foreach (var line in report.Lines)
            {
                if (!line.Magnitude.HasValue)
                {
                    if (line.Binary == BinarySign.None)
                    {
                        lines.Add(null);
                        continue;
                    }
                    // A star of a pair: its own sentence, counted among the body lines.
                    var set = line.Binary == BinarySign.Known ? VariantSet.BinaryKnown : VariantSet.BinaryUnseen;
                    var index = Pick(seed, line.BodyName, "binary", set, uses, !kerbalLineUsed);
                    kerbalLineUsed |= IsKerbal(index);
                    lines.Add(new LineVariants(set, index));
                    continue;
                }

                var seen = Band(line.Magnitude, line.Margin, report.Reach);
                var seenIndex = Pick(seed, line.BodyName, "seen", seen, uses, !kerbalLineUsed);
                var orbit = line.ParentIsStar ? VariantSet.OrbitPlanet : VariantSet.OrbitMoon;
                var orbitIndex = Pick(seed, line.BodyName, "orbit", orbit, uses, !kerbalLineUsed && !IsKerbal(seenIndex));
                kerbalLineUsed |= IsKerbal(seenIndex) || IsKerbal(orbitIndex);
                lines.Add(new LineVariants(seen, seenIndex, orbit, orbitIndex));
            }

            return new ReportVariants(lines, StableHash.Index(seed, "", "closing", VariantCount));
        }

        /// <summary>
        /// The sentences of an Observe or Study report: how it was observed (by band of the margin at the start; stars
        /// use the clear set) or what the study fixed (moon or planet), and the closing.
        /// </summary>
        public static BodyReportVariants ChooseForBody(ActivityReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            var seed = Seed(report);
            var closing = StableHash.Index(seed, "", "closing", VariantCount);

            if (report.Kind == ActivityKinds.Study)
            {
                if (report.TargetIsStar) return new BodyReportVariants(null, 0, closing);
                var role = report.ParentIsStar ? VariantSet.StudyPlanet : VariantSet.StudyMoon;
                return new BodyReportVariants(role,
                    StableHash.Index(seed, report.TargetBody, "fixed", VariantCount), closing);
            }

            VariantSet set;
            switch (Band(report.Magnitude, report.Margin, report.Reach))
            {
                case VariantSet.SeenNearLimit: set = VariantSet.ObserveNearLimit; break;
                case VariantSet.SeenVeryBright: set = VariantSet.ObserveVeryBright; break;
                default: set = VariantSet.ObserveClear; break;
            }
            return new BodyReportVariants(set, StableHash.Index(seed, report.TargetBody, "how", VariantCount), closing);
        }

        /// <summary>
        /// The hashed choice among the allowed variants; if used, the next unused one (wrapping); if none is left, the
        /// least used (ties: lowest index).
        /// </summary>
        private static int Pick(ulong seed, string bodyName, string part, VariantSet set, int[,] uses, bool allowKerbal)
        {
            var count = allowKerbal ? VariantCount : PlainVariants;
            var start = StableHash.Index(seed, bodyName, part, count);
            var s = (int)set;

            var chosen = -1;
            for (var k = 0; k < count && chosen < 0; k++)
            {
                var i = (start + k) % count;
                if (uses[s, i] == 0) chosen = i;
            }
            if (chosen < 0)
            {
                chosen = 0;
                for (var i = 1; i < count; i++)
                {
                    if (uses[s, i] < uses[s, chosen]) chosen = i;
                }
            }

            uses[s, chosen]++;
            return chosen;
        }
    }
}
