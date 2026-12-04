using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Activities;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;

namespace Skywatch.Core.Survey
{
    /// <summary>Kinds of activity; saved as these strings.</summary>
    public static class ActivityKinds
    {
        public const string SurveySurroundings = "survey-surroundings";
        public const string Observe = "observe";
        public const string Study = "study";
        public const string SurveySector = "survey-sector";

        public static bool IsKnown(string kind) => IsSurvey(kind) || kind == Observe || kind == Study;

        public static bool IsSurvey(string kind) => kind == SurveySurroundings || kind == SurveySector;

        /// <summary>True for the kinds aimed at one body.</summary>
        public static bool TryGetAction(string kind, out BodyAction action)
        {
            action = kind == Study ? BodyAction.Study : BodyAction.Observe;
            return kind == Observe || kind == Study;
        }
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

        /// <summary>The surveyed region: the planet heading the surroundings, or the sector number.</summary>
        public string Region { get; }

        public IList<SurveyInstrument> Instruments { get; }

        /// <summary>The body observed or studied; null for surveys.</summary>
        public string TargetBody { get; set; }

        /// <summary>The target's magnitude when the activity started; null for stars and surveys.</summary>
        public double? Magnitude { get; set; }

        /// <summary>Reach − magnitude when the activity started; null for stars and surveys.</summary>
        public double? Margin { get; set; }

        public double StartUT { get; }
        public double EndUT { get; }
        public ulong Seed { get; }

        /// <summary>Failed evaluations so far (one retry in the next scene, then the activity is dropped).</summary>
        public int FailedAttempts { get; set; }

        /// <summary>Id of the stock alarm created for the end; 0 if none.</summary>
        public uint AlarmId { get; set; }

        /// <summary>
        /// Funds charged when it started, kept to refund them if a rule cancels the activity; 0 when it was free or
        /// started before the cost was recorded.
        /// </summary>
        public double Cost { get; set; }

        public bool Uses(string instrumentId)
        {
            foreach (var i in Instruments)
            {
                if (i.Id == instrumentId) return true;
            }
            return false;
        }

        public bool IsDue(double now) => now >= EndUT;

        /// <summary>The same activity over another interval (debug tools finishing it early).</summary>
        public Activity WithTimes(double startUT, double endUT) =>
            new Activity(Number, Kind, Region, Instruments, startUT, endUT, Seed)
            {
                TargetBody = TargetBody,
                Magnitude = Magnitude,
                Margin = Margin,
                AlarmId = AlarmId,
                FailedAttempts = FailedAttempts,
                Cost = Cost,
            };
    }

    /// <summary>One confirmed body in a report: only what Resolved reveals (name, what it orbits, magnitude).</summary>
    public sealed class ReportLine
    {
        public ReportLine(string bodyName, string parentName, double? magnitude, double? margin = null,
            bool parentIsStar = false, BinarySign binary = BinarySign.None)
        {
            BodyName = bodyName;
            ParentName = parentName;
            Magnitude = magnitude;
            Margin = margin;
            ParentIsStar = parentIsStar;
            Binary = binary;
        }

        public string BodyName { get; }
        public string ParentName { get; }
        public double? Magnitude { get; }

        /// <summary>Reach − magnitude at discovery; null for stars and in older saves.</summary>
        public double? Margin { get; }

        public bool ParentIsStar { get; }

        /// <summary>
        /// What the line says of a star that shares a point with others, decided when the survey completed and never
        /// recomputed. None for every other body and for reports saved before binary stars.
        /// </summary>
        public BinarySign Binary { get; }
    }

    public enum ReportOutcome
    {
        NothingNew = 0,
        Discovery = 1,
        FirstDiscovery = 2,
        Cancelled = 3,

        /// <summary>A completed Observe or Study.</summary>
        Completed = 4,

        /// <summary>An Observe or Study whose target moved on by other means: no result, no reward.</summary>
        Stopped = 5,
    }

    /// <summary>
    /// Structured report of an activity; the KSP layer turns it into text. Nothing beyond the stage: only an Observe
    /// report carries a profile (size, atmosphere, surface), as it was observed.
    /// </summary>
    public sealed class ActivityReport
    {
        public ActivityReport(double ut, string kind, string region, IList<string> instrumentIds, IList<ReportLine> lines,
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

        /// <summary>The body of an Observe or Study report; null for surveys.</summary>
        public string TargetBody { get; private set; }

        public bool TargetIsStar { get; private set; }
        public string TargetParent { get; private set; }
        public bool ParentIsStar { get; private set; }

        /// <summary>The target's magnitude when the activity started.</summary>
        public double? Magnitude { get; private set; }

        /// <summary>Reach − magnitude when the activity started.</summary>
        public double? Margin { get; private set; }

        /// <summary>Observe reports only: the profile as it was observed.</summary>
        public BodyProfile Profile { get; private set; }

        /// <summary>
        /// Study reports only: the report says that missions to the body can now be planned. Decided when the study
        /// ends and saved, so the report reads the same if the setting changes later.
        /// </summary>
        public bool AnnouncesMissions { get; internal set; }

        /// <summary>
        /// Observe reports only: what was seen around the body, decided when the observation ended and saved.
        /// </summary>
        public CompanionSign Companions { get; private set; }

        /// <summary>Report of a completed Observe or Study. The profile is kept only for Observe.</summary>
        public static ActivityReport ForBody(Activity activity, bool targetIsStar, string parent, bool parentIsStar,
            double science, BodyProfile profile, bool announcesMissions = false,
            CompanionSign companions = CompanionSign.NotRecorded)
        {
            if (activity == null) throw new ArgumentNullException(nameof(activity));
            var report = new ActivityReport(activity.EndUT, activity.Kind, activity.Region, Ids(activity), null, 0, false,
                InstrumentGroup.BestReach(activity.Instruments), ReportOutcome.Completed, science, 0,
                activity.EndUT - activity.StartUT, activity.Seed);
            report.SetTarget(activity.TargetBody, targetIsStar, parent, parentIsStar, activity.Magnitude,
                activity.Margin, activity.Kind == ActivityKinds.Observe ? profile : null);
            report.AnnouncesMissions = announcesMissions && activity.Kind == ActivityKinds.Study;
            if (activity.Kind == ActivityKinds.Observe) report.Companions = companions;
            return report;
        }

        /// <summary>The short log entry of a stopped Observe or Study.</summary>
        public static ActivityReport Stopped(Activity activity, double ut)
        {
            if (activity == null) throw new ArgumentNullException(nameof(activity));
            var report = new ActivityReport(ut, activity.Kind, activity.Region, Ids(activity), null, 0, false,
                InstrumentGroup.BestReach(activity.Instruments), ReportOutcome.Stopped, 0, 0, 0, activity.Seed);
            report.SetTarget(activity.TargetBody, false, null, false, null, null, null);
            return report;
        }

        private static IList<string> Ids(Activity activity)
        {
            var ids = new List<string>();
            foreach (var i in activity.Instruments) ids.Add(i.Id);
            return ids;
        }

        internal void SetCompanions(CompanionSign companions) => Companions = companions;

        internal void SetTarget(string target, bool targetIsStar, string parent, bool parentIsStar,
            double? magnitude, double? margin, BodyProfile profile)
        {
            TargetBody = target;
            TargetIsStar = targetIsStar;
            TargetParent = parent;
            ParentIsStar = parentIsStar;
            Magnitude = magnitude;
            Margin = margin;
            Profile = profile;
        }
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
        private readonly List<ActivityReport> _log = new List<ActivityReport>();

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

        /// <summary>The last survey of each region.</summary>
        public RegionHistory History { get; } = new RegionHistory();

        /// <summary>Newest first.</summary>
        public IList<ActivityReport> Log => _log;

        /// <summary>The activity using this instrument, or null: one activity at a time per instrument.</summary>
        public Activity ActivityOf(string instrumentId)
        {
            foreach (var a in _activities)
            {
                if (a.Uses(instrumentId)) return a;
            }
            return null;
        }

        /// <summary>The activity aimed at this body, or null: a body is the target of at most one.</summary>
        public Activity ActivityTargeting(string bodyName)
        {
            foreach (var a in _activities)
            {
                if (bodyName != null && a.TargetBody == bodyName) return a;
            }
            return null;
        }

        /// <summary>
        /// Starts an Observe or Study lasting <paramref name="durationSeconds"/> (already divided by speed). Returns null
        /// if an instrument is busy or the body is already a target.
        /// </summary>
        public Activity StartOnBody(string kind, string targetBody, IList<SurveyInstrument> instruments, double now,
            double durationSeconds, double? magnitude, double? margin)
        {
            if (string.IsNullOrEmpty(targetBody) || ActivityTargeting(targetBody) != null || !AllFree(instruments))
                return null;
            var activity = NewActivity(kind, "", instruments, now, now + durationSeconds);
            activity.TargetBody = targetBody;
            activity.Magnitude = Finite(magnitude);
            activity.Margin = Finite(margin);
            return activity;
        }

        private bool AllFree(IList<SurveyInstrument> instruments)
        {
            if (instruments == null || instruments.Count == 0) return false;
            foreach (var i in instruments)
            {
                if (ActivityOf(i.Id) != null) return false;
            }
            return true;
        }

        private Activity NewActivity(string kind, string region, IList<SurveyInstrument> instruments, double start,
            double end)
        {
            var number = NextActivityNumber++;
            var activity = new Activity(number, kind, region, instruments, start, end,
                StableHash.ActivitySeed(GameSeed, number));
            _activities.Add(activity);
            return activity;
        }

        private static double? Finite(double? value) =>
            value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) ? value : null;

        /// <summary>
        /// Starts an activity: duration = base days × day length ÷ total speed. Returns null if any instrument is busy.
        /// </summary>
        public Activity Start(string kind, string region, IList<SurveyInstrument> instruments, double now,
            double baseDays, double daySeconds)
        {
            if (!AllFree(instruments)) return null;
            var duration = baseDays * daySeconds / InstrumentGroup.TotalSpeed(instruments);
            return NewActivity(kind, region, instruments, now, now + duration);
        }

        /// <summary>Removes the activity; true only the first time (an activity completes exactly once).</summary>
        public bool Remove(Activity activity) => activity != null && _activities.Remove(activity);

        public void AddReport(ActivityReport report)
        {
            if (report == null) return;
            if (report.Lines.Count > 0) AnyDiscovery = true;
            History.Record(report);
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
                if (a.Cost > 0) an.Add("cost", D(a.Cost));
                if (a.TargetBody != null)
                {
                    an.Add("target", a.TargetBody)
                        .Add("magnitude", Optional(a.Magnitude))
                        .Add("margin", Optional(a.Margin));
                }
                foreach (var i in a.Instruments)
                {
                    an.AddNode(new DataNode("INSTRUMENT")
                        .Add("id", i.Id)
                        .Add("reach", D(i.Capability.Reach))
                        .Add("speed", D(i.Capability.Speed))
                        .Add("capacity", i.Capability.ConfirmationCapacity.ToString(CultureInfo.InvariantCulture))
                        .Add("sectors", Flag(i.Capability.Supports(ObservationTypes.SectorSurvey))));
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
                if (r.TargetBody != null)
                {
                    rn.Add("target", r.TargetBody)
                        .Add("targetIsStar", Flag(r.TargetIsStar))
                        .Add("parent", r.TargetParent)
                        .Add("parentIsStar", Flag(r.ParentIsStar))
                        .Add("magnitude", Optional(r.Magnitude))
                        .Add("margin", Optional(r.Margin));
                    if (r.AnnouncesMissions) rn.Add("announcesMissions", Flag(true));
                    if (r.Companions != CompanionSign.NotRecorded) rn.Add("companions", r.Companions.ToString());
                }
                if (r.Profile != null) rn.AddNode(ExportProfile(r.Profile));
                foreach (var l in r.Lines)
                {
                    var line = new DataNode("LINE")
                        .Add("body", l.BodyName)
                        .Add("parent", l.ParentName)
                        .Add("magnitude", l.Magnitude.HasValue ? D(l.Magnitude.Value) : "")
                        .Add("margin", l.Margin.HasValue ? D(l.Margin.Value) : "")
                        .Add("parentIsStar", l.ParentIsStar ? "True" : "False");
                    if (l.Binary != BinarySign.None) line.Add("binary", l.Binary.ToString());
                    rn.AddNode(line);
                }
                node.AddNode(rn);
            }
            node.AddNode(History.Export());
            return node;
        }

        /// <summary>
        /// Loads saved data. <paramref name="node"/> may be null (a v0.01 save): level 1, no activity, the given new seed.
        /// <paramref name="knownInstruments"/> lists instrument ids that exist; an activity naming another is dropped.
        /// <paramref name="knownBodies"/> does the same for the target of an Observe or Study (null: not checked).
        /// </summary>
        public static ObservatoryState Load(DataNode node, ulong newSeed, ICollection<string> knownInstruments,
            IList<string> warnings, ICollection<string> knownBodies = null, int levelCount = int.MaxValue)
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
                if (level < 1)
                {
                    warnings.Add($"Observatory: invalid level '{level}'; using 1.");
                }
                else
                {
                    // A level above the list (a patch removed levels) stays saved, so restoring the patch restores it.
                    state.Level = level;
                    if (level > levelCount)
                        warnings.Add($"Observatory: level {level} is above the {levelCount} configured; working at {levelCount}.");
                }
            }
            state.AnyDiscovery = node.Get("anyDiscovery") == "True";

            foreach (var an in node.NodesNamed("ACTIVITY"))
            {
                var activity = LoadActivity(an, warnings);
                if (activity == null) continue;
                if (!ActivityKinds.IsKnown(activity.Kind))
                {
                    warnings.Add($"Observatory: activity {activity.Number} has unknown kind '{activity.Kind}'; dropped.");
                    continue;
                }
                if (ActivityKinds.TryGetAction(activity.Kind, out _))
                {
                    if (activity.TargetBody == null)
                    {
                        warnings.Add($"Observatory: activity {activity.Number} has no target; dropped.");
                        continue;
                    }
                    if (knownBodies != null && !knownBodies.Contains(activity.TargetBody))
                    {
                        warnings.Add($"Observatory: activity {activity.Number} targets '{activity.TargetBody}', which does not exist; dropped.");
                        continue;
                    }
                    if (state.ActivityTargeting(activity.TargetBody) != null)
                    {
                        warnings.Add($"Observatory: activity {activity.Number} repeats target '{activity.TargetBody}'; dropped.");
                        continue;
                    }
                }
                if (activity.Kind == ActivityKinds.SurveySector && !SectorKeys.ParseRegion(activity.Region).HasValue)
                {
                    warnings.Add($"Observatory: activity {activity.Number} surveys invalid sector '{activity.Region}'; dropped.");
                    continue;
                }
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
            foreach (var history in node.NodesNamed(RegionHistory.NodeName)) state.History.Load(history, warnings);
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
                // Saves older than sky sectors have no flag: their surveys never covered a sector.
                var types = inn.Get("sectors") == "True"
                    ? ObservationTypes.All
                    : ObservationTypes.All & ~ObservationTypes.SectorSurvey;
                instruments.Add(new SurveyInstrument(id, new ObservationCapability(reach, speed, cap, types)));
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
            if (TryD(an.Get("cost"), out var cost) && cost > 0) activity.Cost = cost;
            if (ActivityKinds.TryGetAction(activity.Kind, out _))
            {
                var target = an.Get("target");
                activity.TargetBody = string.IsNullOrEmpty(target) ? null : target;
                activity.Magnitude = TryD(an.Get("magnitude"), out var m) ? m : (double?)null;
                activity.Margin = TryD(an.Get("margin"), out var mg) ? mg : (double?)null;
            }
            return activity;
        }

        private static ActivityReport LoadReport(DataNode rn, IList<string> warnings)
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
                var binary = Enum.TryParse(ln.Get("binary"), out BinarySign sign) && Enum.IsDefined(typeof(BinarySign), sign)
                    ? sign : BinarySign.None;
                lines.Add(new ReportLine(body, ln.Get("parent"), magnitude, margin, ln.Get("parentIsStar") == "True",
                    binary));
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
            var report = new ActivityReport(ut, rn.Get("kind"), rn.Get("region"), ids, lines, Math.Max(0, more),
                rn.Get("faint") == "True", reach, outcome, science, reputation, Math.Max(0, duration), seed);

            if (ActivityKinds.TryGetAction(report.Kind, out _))
            {
                var target = rn.Get("target");
                if (string.IsNullOrEmpty(target))
                {
                    warnings.Add("Observatory: report without a target skipped.");
                    return null;
                }
                report.SetTarget(target, rn.Get("targetIsStar") == "True", rn.Get("parent"),
                    rn.Get("parentIsStar") == "True",
                    TryD(rn.Get("magnitude"), out var magnitudeAtStart) ? magnitudeAtStart : (double?)null,
                    TryD(rn.Get("margin"), out var marginAtStart) ? marginAtStart : (double?)null,
                    LoadProfile(rn));
                report.AnnouncesMissions = report.Kind == ActivityKinds.Study && rn.Get("announcesMissions") == "True";
                if (report.Kind == ActivityKinds.Observe && Enum.TryParse(rn.Get("companions"), out CompanionSign sign) &&
                    Enum.IsDefined(typeof(CompanionSign), sign))
                    report.SetCompanions(sign);
            }
            return report;
        }

        private static DataNode ExportProfile(BodyProfile p)
        {
            var node = new DataNode("PROFILE")
                .Add("star", Flag(p.IsStar))
                .Add("solid", Flag(p.HasSolidSurface))
                .Add("size", p.SizeDigit.HasValue ? p.SizeDigit.Value.ToString(CultureInfo.InvariantCulture) : "")
                .Add("atmosphere", Flag(p.Atmosphere))
                .Add("ocean", Flag(p.Ocean));
            if (p.Terrain != null)
            {
                node.Add("terrain", p.Terrain.Name)
                    .Add("share", p.Terrain.SharePercent.ToString(CultureInfo.InvariantCulture));
            }
            return node;
        }

        private static BodyProfile LoadProfile(DataNode report)
        {
            foreach (var node in report.NodesNamed("PROFILE"))
            {
                int? size = int.TryParse(node.Get("size"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var d)
                    ? d : (int?)null;
                var name = node.Get("terrain");
                Terrain terrain = null;
                if (!string.IsNullOrEmpty(name) &&
                    int.TryParse(node.Get("share"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var share))
                    terrain = new Terrain(name, share);
                return new BodyProfile(node.Get("star") == "True", node.Get("solid") == "True", size,
                    node.Get("atmosphere") == "True", node.Get("ocean") == "True", terrain);
            }
            return null;
        }

        private static string Flag(bool value) => value ? "True" : "False";

        private static string Optional(double? value) => value.HasValue ? D(value.Value) : "";

        private static string D(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryD(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
