using System.Text;

namespace Skywatch.Core.Survey
{
    /// <summary>
    /// FNV-1a 64-bit over UTF-8 bytes: the same value on .NET Framework (KSP's Mono), modern .NET and every run.
    /// Never use string.GetHashCode for anything saved or replayed: it differs between runtimes and runs.
    /// </summary>
    public static class StableHash
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static ulong Fnv1a(string text) => Mix(OffsetBasis, text);

        /// <summary>Seed of one activity, from the game seed and the activity number.</summary>
        public static ulong ActivitySeed(ulong gameSeed, long activityNumber)
        {
            var hash = MixUInt64(OffsetBasis, gameSeed);
            return MixUInt64(hash, unchecked((ulong)activityNumber));
        }

        /// <summary>A target's roll in [0, 1) for one activity: same seed and id, same roll, whatever the input order.</summary>
        public static double Roll(ulong activitySeed, string targetId)
        {
            var hash = Mix(MixUInt64(OffsetBasis, activitySeed), targetId ?? "");
            return (hash >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>
        /// A choice in [0, count) for one part of a report. Hashed apart from <see cref="Roll"/>, so a sentence never
        /// depends on how the detection roll came out.
        /// </summary>
        public static int Index(ulong activitySeed, string targetId, string part, int count)
        {
            var hash = Mix(MixUInt64(OffsetBasis, activitySeed), (targetId ?? "") + "|" + part);
            return (int)(hash % (ulong)count);
        }

        private static ulong Mix(ulong hash, string text)
        {
            if (string.IsNullOrEmpty(text)) return hash;
            foreach (var b in Encoding.UTF8.GetBytes(text))
            {
                hash ^= b;
                hash = unchecked(hash * Prime);
            }
            return hash;
        }

        private static ulong MixUInt64(ulong hash, ulong value)
        {
            for (var i = 0; i < 8; i++)
            {
                hash ^= (byte)(value >> (8 * i));
                hash = unchecked(hash * Prime);
            }
            return hash;
        }
    }
}
