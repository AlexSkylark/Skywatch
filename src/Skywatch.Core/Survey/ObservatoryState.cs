using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Data;

namespace Skywatch.Core.Survey
{
    /// <summary>
    /// Everything the Observatory saves next to the ledger: game seed, activity counter, level, running activities and
    /// the observation log (last <see cref="LogCapacity"/> reports). Corrupted entries are skipped with warnings.
    /// </summary>
    public sealed partial class ObservatoryState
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

        /// <summary>Science waiting for the game's research queue; empty in a game without one.</summary>
        public HeldScience HeldScience { get; } = new HeldScience();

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
            return NewActivity(kind, region, instruments, now,
                now + SurveyStartRules.DurationSeconds(instruments, baseDays, daySeconds));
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
    }
}
