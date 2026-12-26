using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Activities;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Data;

namespace Skywatch.Core.Survey
{
    /// <summary>The save format of <see cref="ObservatoryState"/>: export, load and the helpers that read each saved entry.</summary>
    public sealed partial class ObservatoryState
    {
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
            node.AddNode(HeldScience.Export());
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
            foreach (var held in node.NodesNamed(HeldScience.NodeName)) state.HeldScience.Load(held, warnings);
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
