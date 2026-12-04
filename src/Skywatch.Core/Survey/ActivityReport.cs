using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Activities;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Data;

namespace Skywatch.Core.Survey
{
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
}
