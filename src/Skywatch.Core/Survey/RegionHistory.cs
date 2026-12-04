using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Discovery;
using Skywatch.Core.Sectors;
using Skywatch.Core.Data;

namespace Skywatch.Core.Survey
{
    /// <summary>The last completed survey of one region. Information only: no rule reads it.</summary>
    public sealed class RegionRecord
    {
        public RegionRecord(string key, double ut, double reach, IList<string> confirmed, bool faintTraces,
            int moreDetected, int surveys)
        {
            Key = key;
            UT = ut;
            Reach = reach;
            Confirmed = confirmed ?? new List<string>();
            FaintTraces = faintTraces;
            MoreDetected = moreDetected;
            Surveys = surveys;
        }

        public string Key { get; }

        /// <summary>The end time of the survey.</summary>
        public double UT { get; }

        public double Reach { get; }

        /// <summary>Bodies confirmed, in report order.</summary>
        public IList<string> Confirmed { get; }

        public bool NothingNew => Confirmed.Count == 0;
        public bool FaintTraces { get; }
        public int MoreDetected { get; }

        /// <summary>Surveys ever completed in this region.</summary>
        public int Surveys { get; }

        /// <summary>The survey left something worth following ("~" on the strip).</summary>
        public bool HasHint => FaintTraces || MoreDetected > 0;
    }

    /// <summary>What a region's details show; only names the player knows.</summary>
    public sealed class HistoryLine
    {
        public HistoryLine(int daysAgo, double reach, IList<string> names, bool nothingNew, bool faintTraces,
            bool moreDetected, int surveys)
        {
            DaysAgo = daysAgo;
            Reach = reach;
            Names = names;
            NothingNew = nothingNew;
            FaintTraces = faintTraces;
            MoreDetected = moreDetected;
            Surveys = surveys;
        }

        /// <summary>Whole game days; 0 is "today".</summary>
        public int DaysAgo { get; }

        public double Reach { get; }
        public IList<string> Names { get; }
        public bool NothingNew { get; }
        public bool FaintTraces { get; }
        public bool MoreDetected { get; }

        /// <summary>Shown only when above 1.</summary>
        public int Surveys { get; }
    }

    /// <summary>One record per region the Observatory has surveyed.</summary>
    public sealed class RegionHistory
    {
        public const string NodeName = "HISTORY";
        private const string RegionNodeName = "REGION";

        private readonly SortedDictionary<string, RegionRecord> _records =
            new SortedDictionary<string, RegionRecord>(StringComparer.Ordinal);

        public int Count => _records.Count;

        public IEnumerable<RegionRecord> Records => _records.Values;

        public RegionRecord Get(string key) =>
            key != null && _records.TryGetValue(key, out var record) ? record : null;

        public void Clear() => _records.Clear();

        /// <summary>The region a completed survey report belongs to; null for other reports.</summary>
        public static string KeyOf(ActivityReport report)
        {
            if (report == null || report.Outcome == ReportOutcome.Cancelled || report.Outcome == ReportOutcome.Stopped)
                return null;
            if (report.Kind == ActivityKinds.SurveySurroundings) return SectorKeys.Surroundings;
            if (report.Kind != ActivityKinds.SurveySector) return null;
            var sector = SectorKeys.ParseRegion(report.Region);
            return sector.HasValue ? SectorKeys.History(sector.Value) : null;
        }

        /// <summary>Records a completed survey; does nothing for other reports.</summary>
        public void Record(ActivityReport report)
        {
            var key = KeyOf(report);
            if (key == null) return;
            var names = new List<string>();
            foreach (var line in report.Lines) names.Add(line.BodyName);
            var before = Get(key);
            _records[key] = new RegionRecord(key, report.UT, report.Reach, names, report.FaintSignals,
                report.MoreDetected, (before?.Surveys ?? 0) + 1);
        }

        /// <summary>The line of a region now, or null if it was never surveyed.</summary>
        public HistoryLine Line(string key, DiscoveryLedger ledger, BodyHierarchy hierarchy, double now, double daySeconds) =>
            Line(key, now, daySeconds, name => DiscoveryVisibility.VisibleState(ledger, hierarchy, name));

        /// <summary>The same on the seen system: a name of an old report that is a point shows by its derived state.</summary>
        public HistoryLine Line(string key, DiscoveryLedger ledger, SeenSystem system, double now, double daySeconds) =>
            Line(key, now, daySeconds, name => PointRules.StateOf(ledger, system, name));

        private HistoryLine Line(string key, double now, double daySeconds, Func<string, DiscoveryState> stateOf)
        {
            var record = Get(key);
            if (record == null) return null;
            var days = daySeconds > 0 ? Math.Floor((now - record.UT) / daySeconds) : 0;
            var names = new List<string>();
            foreach (var name in record.Confirmed)
            {
                if (stateOf(name) >= DiscoveryState.Resolved) names.Add(name);
            }
            return new HistoryLine((int)Math.Max(0, Math.Min(int.MaxValue, days)), record.Reach, names, record.NothingNew,
                record.FaintTraces, record.MoreDetected > 0, record.Surveys);
        }

        /// <summary>Null when no region was ever surveyed.</summary>
        public DataNode Export()
        {
            if (_records.Count == 0) return null;
            var node = new DataNode(NodeName);
            foreach (var r in _records.Values)
            {
                var region = new DataNode(RegionNodeName)
                    .Add("id", r.Key)
                    .Add("ut", r.UT.ToString("R", CultureInfo.InvariantCulture))
                    .Add("reach", r.Reach.ToString("R", CultureInfo.InvariantCulture))
                    .Add("faint", r.FaintTraces ? "True" : "False")
                    .Add("more", r.MoreDetected.ToString(CultureInfo.InvariantCulture))
                    .Add("surveys", r.Surveys.ToString(CultureInfo.InvariantCulture));
                foreach (var name in r.Confirmed) region.Add("body", name);
                node.AddNode(region);
            }
            return node;
        }

        /// <summary>Loads one HISTORY node into this history; bad entries are skipped with warnings.</summary>
        public void Load(DataNode node, IList<string> warnings)
        {
            _records.Clear();
            if (node == null) return;
            foreach (var region in node.NodesNamed(RegionNodeName))
            {
                var key = region.Get("id");
                if (!SectorKeys.IsHistoryKey(key))
                {
                    warnings.Add($"Observatory: history of unknown region '{key}' dropped.");
                    continue;
                }
                if (!TryNumber(region.Get("ut"), out var ut) || !TryNumber(region.Get("reach"), out var reach) ||
                    !int.TryParse(region.Get("surveys"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var surveys) ||
                    surveys < 1)
                {
                    warnings.Add($"Observatory: corrupted history of region '{key}' skipped.");
                    continue;
                }
                int.TryParse(region.Get("more"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var more);
                var names = new List<string>();
                foreach (var pair in region.Values)
                {
                    if (pair.Key == "body" && !string.IsNullOrEmpty(pair.Value)) names.Add(pair.Value);
                }
                _records[key] = new RegionRecord(key, ut, reach, names, region.Get("faint") == "True",
                    Math.Max(0, more), surveys);
            }
        }

        private static bool TryNumber(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
