using System.Globalization;

namespace Skywatch.Core.Sectors
{
    /// <summary>How a sector is written in activities, reports and the region history.</summary>
    public static class SectorKeys
    {
        /// <summary>The history key of the home surroundings.</summary>
        public const string Surroundings = "surroundings";

        private const string SectorPrefix = "sector-";

        /// <summary>The region of a sector survey activity: the number.</summary>
        public static string Region(int sector) => sector.ToString(CultureInfo.InvariantCulture);

        public static int? ParseRegion(string region) =>
            int.TryParse(region, NumberStyles.None, CultureInfo.InvariantCulture, out var sector) &&
            SectorGrid.IsValid(sector) ? sector : (int?)null;

        public static string History(int sector) => SectorPrefix + Region(sector);

        public static bool IsHistoryKey(string key)
        {
            if (key == Surroundings) return true;
            return key != null && key.StartsWith(SectorPrefix, System.StringComparison.Ordinal) &&
                   ParseRegion(key.Substring(SectorPrefix.Length)).HasValue;
        }
    }
}
