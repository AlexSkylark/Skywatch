using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Observation;

namespace Skywatch.Core.Survey
{
    /// <summary>Kinds of activity. Slice 1 has only the survey of the surroundings; slices 2-3 add more.</summary>
    public static class ActivityKinds
    {
        public const string SurveySurroundings = "survey-surroundings";
    }

    /// <summary>
    /// One running activity. It keeps what it started with (instruments and their capability snapshot, kind, region,
    /// start and end time, seed), so changing the level during an activity does not affect it.
    /// </summary>
    public sealed class Activity
    {
        public Activity(long number, string kind, string region, IList<SurveyInstrument> instruments,
            double startUT, double endUT, ulong seed)
        {
            Number = number;
            Kind = kind;
            Region = region;
            Instruments = instruments ?? new List<SurveyInstrument>();
            StartUT = startUT;
            EndUT = endUT;
            Seed = seed;
        }

        public long Number { get; }
        public string Kind { get; }

        /// <summary>The surveyed region (slice 1: the planet heading the surroundings).</summary>
        public string Region { get; }

        public IList<SurveyInstrument> Instruments { get; }
        public double StartUT { get; }
        public double EndUT { get; }
        public ulong Seed { get; }

        /// <summary>Failed evaluations so far (one retry in the next scene, then the activity is dropped).</summary>
        public int FailedAttempts { get; set; }

        /// <summary>Id of the stock alarm created for the end; 0 if none.</summary>
        public uint AlarmId { get; set; }

        public bool Uses(string instrumentId)
        {
            foreach (var i in Instruments)
            {
                if (i.Id == instrumentId) return true;
            }
            return false;
        }

        public bool IsDue(double now) => now >= EndUT;
    }

    /// <summary>One confirmed body in a report: only what Resolved reveals (name, what it orbits, magnitude).</summary>
    public sealed class ReportLine
    {
        public ReportLine(string bodyName, string parentName, double? magnitude, double? margin = null,
            bool parentIsStar = false)
        {
            BodyName = bodyName;
            ParentName = parentName;
            Magnitude = magnitude;
            Margin = margin;
            ParentIsStar = parentIsStar;
        }

        public string BodyName { get; }
        public string ParentName { get; }
        public double? Magnitude { get; }

        /// <summary>Reach − magnitude at discovery; null for stars and in older saves.</summary>
        public double? Margin { get; }

        public bool ParentIsStar { get; }
    }

    public enum ReportOutcome
    {
        NothingNew = 0,
        Discovery = 1,
        FirstDiscovery = 2,
        Cancelled = 3,
    }

    /// <summary>
    /// Structured report of a completed activity; the KSP layer turns it into text. It carries no profile field
    /// (size, atmosphere, surface): "nothing beyond the stage".
    /// </summary>
    public sealed class SurveyReport
    {
        public SurveyReport(double ut, string kind, string region, IList<string> instrumentIds, IList<ReportLine> lines,
            int moreDetected, bool faintSignals, double reach, ReportOutcome outcome, double science, double reputation,
            double durationSeconds = 0, ulong? seed = null)
        {
            UT = ut;
            Kind = kind;
            Region = region;
            InstrumentIds = instrumentIds ?? new List<string>();
            Lines = lines ?? new List<ReportLine>();
            MoreDetected = moreDetected;
            FaintSignals = faintSignals;
            Reach = reach;
            Outcome = outcome;
            Science = science;
            Reputation = reputation;
            DurationSeconds = durationSeconds;
            Seed = seed;
        }

        public double UT { get; }

        /// <summary>Time between the start and the end of the activity; 0 if unknown (older saves).</summary>
        public double DurationSeconds { get; }

        /// <summary>The activity seed (chooses the text variants); null in older saves.</summary>
        public ulong? Seed { get; }

        public string Kind { get; }
        public string Region { get; }
        public IList<string> InstrumentIds { get; }
        public IList<ReportLine> Lines { get; }
        public int MoreDetected { get; }
        public bool FaintSignals { get; }
        public double Reach { get; }
        public ReportOutcome Outcome { get; }
        public double Science { get; }

        /// <summary>Reputation actually added (stock applies its own curve).</summary>
        public double Reputation { get; }
    }

    /// <summary>
    /// Everything the Observatory saves next to the ledger: game seed, activity counter, level, running activities and
    /// the observation log (last <see cref="LogCapacity"/> reports). Corrupted entries are skipped with warnings.
    /// </summary>
    public sealed class ObservatoryState
    {
        public const string NodeName = "OBSERVATORY";
        public const int LogCapacity = 10;

        private readonly List<Activity> _activities = new List<Activity>();
        private readonly List<SurveyReport> _log = new List<SurveyReport>();

        public ObservatoryState(ulong gameSeed)
        {
            GameSeed = gameSeed;
        }

        public ulong GameSeed { get; private set; }
        public long NextActivityNumber { get; private set; } = 1;
        public int Level { get; set; } = 1;

        /// <summary>True once any survey has confirmed a body in this game (for the "first discovery" closing line).</summary>
        public bool AnyDiscovery { get; private set; }

        public IList<Activity> Activities => _activities;

        /// <summary>Newest first.</summary>
        public IList<SurveyReport> Log => _log;

        /// <summary>The activity using this instrument, or null: one activity at a time per instrument.</summary>
        public Activity ActivityOf(string instrumentId)
        {
            foreach (var a in _activities)
            {
                if (a.Uses(instrumentId)) return a;
            }
            return null;
        }

        /// <summary>
        /// Starts an activity: duration = base days × day length ÷ total speed. Returns null if any instrument is busy.
        /// </summary>
        public Activity Start(string kind, string region, IList<SurveyInstrument> instruments, double now,
            double baseDays, double daySeconds)
        {
            if (instruments == null || instruments.Count == 0) return null;
            foreach (var i in instruments)
            {
                if (ActivityOf(i.Id) != null) return null;
            }
            var number = NextActivityNumber++;
            var duration = baseDays * daySeconds / InstrumentGroup.TotalSpeed(instruments);
            var activity = new Activity(number, kind, region, instruments, now, now + duration,
                StableHash.ActivitySeed(GameSeed, number));
            _activities.Add(activity);
            return activity;
        }

        /// <summary>Removes the activity; true only the first time (an activity completes exactly once).</summary>
        public bool Remove(Activity activity) => activity != null && _activities.Remove(activity);

        public void AddReport(SurveyReport report)
        {
            if (report == null) return;
            if (report.Lines.Count > 0) AnyDiscovery = true;
            _log.Insert(0, report);
            while (_log.Count > LogCapacity) _log.RemoveAt(_log.Count - 1);
        }

        // ---------------- Save format ----------------

        public DataNode Export()
        {
            var node = new DataNode(NodeName)
                .Add("gameSeed", GameSeed.ToString(CultureInfo.InvariantCulture))
                .Add("nextActivity", NextActivityNumber.ToString(CultureInfo.InvariantCulture))
                .Add("level", Level.ToString(CultureInfo.InvariantCulture))
                .Add("anyDiscovery", AnyDiscovery ? "True" : "False");

            foreach (var a in _activities)
            {
                var an = new DataNode("ACTIVITY")
                    .Add("number", a.Number.ToString(CultureInfo.InvariantCulture))
                    .Add("kind", a.Kind)
                    .Add("region", a.Region)
                    .Add("startUT", D(a.StartUT))
                    .Add("endUT", D(a.EndUT))
                    .Add("seed", a.Seed.ToString(CultureInfo.InvariantCulture))
                    .Add("failedAttempts", a.FailedAttempts.ToString(CultureInfo.InvariantCulture))
                    .Add("alarmId", a.AlarmId.ToString(CultureInfo.InvariantCulture));
                foreach (var i in a.Instruments)
                {
                    an.AddNode(new DataNode("INSTRUMENT")
                        .Add("id", i.Id)
                        .Add("reach", D(i.Capability.Reach))
                        .Add("speed", D(i.Capability.Speed))
                        .Add("capacity", i.Capability.ConfirmationCapacity.ToString(CultureInfo.InvariantCulture)));
                }
                node.AddNode(an);
            }

            foreach (var r in _log)
            {
                var rn = new DataNode("REPORT")
                    .Add("ut", D(r.UT))
                    .Add("kind", r.Kind)
                    .Add("region", r.Region)
                    .Add("instruments", string.Join(",", r.InstrumentIds))
                    .Add("more", r.MoreDetected.ToString(CultureInfo.InvariantCulture))
                    .Add("faint", r.FaintSignals ? "True" : "False")
                    .Add("reach", D(r.Reach))
                    .Add("outcome", r.Outcome.ToString())
                    .Add("science", D(r.Science))
                    .Add("reputation", D(r.Reputation))
                    .Add("duration", D(r.DurationSeconds))
                    .Add("seed", r.Seed.HasValue ? r.Seed.Value.ToString(CultureInfo.InvariantCulture) : "");
                foreach (var l in r.Lines)
                {
                    rn.AddNode(new DataNode("LINE")
                        .Add("body", l.BodyName)
                        .Add("parent", l.ParentName)
                        .Add("magnitude", l.Magnitude.HasValue ? D(l.Magnitude.Value) : "")
                        .Add("margin", l.Margin.HasValue ? D(l.Margin.Value) : "")
                        .Add("parentIsStar", l.ParentIsStar ? "True" : "False"));
                }
                node.AddNode(rn);
            }
            return node;
        }

        /// <summary>
        /// Loads saved data. <paramref name="node"/> may be null (a v0.01 save): level 1, no activity, the given new seed.
        /// <paramref name="knownInstruments"/> lists instrument ids that exist; an activity naming another is dropped.
        /// </summary>
        public static ObservatoryState Load(DataNode node, ulong newSeed, ICollection<string> knownInstruments,
            IList<string> warnings)
        {
            if (warnings == null) throw new ArgumentNullException(nameof(warnings));
            if (node == null) return new ObservatoryState(newSeed);

            var state = new ObservatoryState(newSeed);
            if (ulong.TryParse(node.Get("gameSeed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed))
                state.GameSeed = seed;
            else
                warnings.Add("Observatory: missing or invalid game seed; a new one was created.");

            if (long.TryParse(node.Get("nextActivity"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var next) && next >= 1)
                state.NextActivityNumber = next;
            if (int.TryParse(node.Get("level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var level))
            {
                if (level >= 1 && level <= Settings.SkywatchSettings.LevelCount) state.Level = level;
                else warnings.Add($"Observatory: invalid level '{level}'; using 1.");
            }
            state.AnyDiscovery = node.Get("anyDiscovery") == "True";

            foreach (var an in node.NodesNamed("ACTIVITY"))
            {
                var activity = LoadActivity(an, warnings);
                if (activity == null) continue;
                var missing = false;
                foreach (var i in activity.Instruments)
                {
                    if (knownInstruments != null && !knownInstruments.Contains(i.Id))
                    {
                        warnings.Add($"Observatory: activity {activity.Number} uses unknown instrument '{i.Id}'; dropped.");
                        missing = true;
                        break;
                    }
                    if (state.ActivityOf(i.Id) != null)
                    {
                        warnings.Add($"Observatory: activity {activity.Number} reuses busy instrument '{i.Id}'; dropped.");
                        missing = true;
                        break;
                    }
                }
                if (missing) continue;
                state._activities.Add(activity);
                if (activity.Number >= state.NextActivityNumber) state.NextActivityNumber = activity.Number + 1;
            }

            foreach (var rn in node.NodesNamed("REPORT"))
            {
                var report = LoadReport(rn, warnings);
                if (report != null && state._log.Count < LogCapacity) state._log.Add(report);
            }
            return state;
        }

        private static Activity LoadActivity(DataNode an, IList<string> warnings)
        {
            if (!long.TryParse(an.Get("number"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ||
                !TryD(an.Get("startUT"), out var start) || !TryD(an.Get("endUT"), out var end) || end < start ||
                !ulong.TryParse(an.Get("seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed) ||
                string.IsNullOrEmpty(an.Get("kind")))
            {
                warnings.Add("Observatory: corrupted activity skipped.");
                return null;
            }

            var instruments = new List<SurveyInstrument>();
            foreach (var inn in an.NodesNamed("INSTRUMENT"))
            {
                var id = inn.Get("id");
                if (string.IsNullOrEmpty(id) || !TryD(inn.Get("reach"), out var reach) || !TryD(inn.Get("speed"), out var speed) ||
                    !(speed > 0) || !int.TryParse(inn.Get("capacity"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cap) || cap < 1)
                {
                    warnings.Add($"Observatory: activity {number} has a corrupted instrument; activity skipped.");
                    return null;
                }
                instruments.Add(new SurveyInstrument(id, new ObservationCapability(reach, speed, cap, ObservationTypes.WideFieldSurvey)));
            }
            if (instruments.Count == 0)
            {
                warnings.Add($"Observatory: activity {number} has no instrument; skipped.");
                return null;
            }

            var activity = new Activity(number, an.Get("kind"), an.Get("region"), instruments, start, end, seed);
            if (int.TryParse(an.Get("failedAttempts"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var failed))
                activity.FailedAttempts = Math.Max(0, failed);
            if (uint.TryParse(an.Get("alarmId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var alarm))
                activity.AlarmId = alarm;
            return activity;
        }

        private static SurveyReport LoadReport(DataNode rn, IList<string> warnings)
        {
            if (!TryD(rn.Get("ut"), out var ut))
            {
                warnings.Add("Observatory: corrupted report skipped.");
                return null;
            }
            var lines = new List<ReportLine>();
            foreach (var ln in rn.NodesNamed("LINE"))
            {
                var body = ln.Get("body");
                if (string.IsNullOrEmpty(body)) continue;
                double? magnitude = TryD(ln.Get("magnitude"), out var m) ? m : (double?)null;
                double? margin = TryD(ln.Get("margin"), out var mg) ? mg : (double?)null;
                lines.Add(new ReportLine(body, ln.Get("parent"), magnitude, margin, ln.Get("parentIsStar") == "True"));
            }
            int.TryParse(rn.Get("more"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var more);
            TryD(rn.Get("reach"), out var reach);
            TryD(rn.Get("science"), out var science);
            TryD(rn.Get("reputation"), out var reputation);
            TryD(rn.Get("duration"), out var duration);
            var seed = ulong.TryParse(rn.Get("seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)
                ? s : (ulong?)null;
            Enum.TryParse(rn.Get("outcome"), out ReportOutcome outcome);
            var ids = (rn.Get("instruments") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            return new SurveyReport(ut, rn.Get("kind"), rn.Get("region"), ids, lines, Math.Max(0, more),
                rn.Get("faint") == "True", reach, outcome, science, reputation, Math.Max(0, duration), seed);
        }

        private static string D(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryD(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
