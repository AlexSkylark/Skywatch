using System;
using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Activities;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Core.Data;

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
}
