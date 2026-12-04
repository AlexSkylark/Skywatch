using System;
using System.Collections.Generic;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Data;

namespace Skywatch.Core.Survey
{
    /// <summary>
    /// Something a survey can find (spec v0.1-survey-surroundings, "Shaped for later versions"). In v0.1 the only kind
    /// is the celestial body (built by <see cref="BodyTargets"/>); v0.4 adds deep-sky anomalies under the same rules.
    /// </summary>
    public sealed class SurveyTarget
    {
        private readonly Dictionary<string, double?> _magnitudes = new Dictionary<string, double?>(StringComparer.Ordinal);

        public SurveyTarget(string id, string kind, int order, bool eligible, bool alwaysWithinReach = false, double bonus = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Target id is required.", nameof(id));
            Id = id;
            Kind = kind ?? "";
            Order = order;
            Eligible = eligible;
            AlwaysWithinReach = alwaysWithinReach;
            Bonus = bonus;
        }

        public string Id { get; }
        public string Kind { get; }

        /// <summary>Input order (for bodies: FlightGlobals.Bodies order); breaks brightness ties.</summary>
        public int Order { get; }

        /// <summary>Whether the target may be found at all now (for bodies: the candidate rules).</summary>
        public bool Eligible { get; }

        /// <summary>Stars: no magnitude, always within reach.</summary>
        public bool AlwaysWithinReach { get; }

        /// <summary>Margin bonus on the chance (moon of a Characterized planet); never lifts a target above the reach.</summary>
        public double Bonus { get; }

        /// <summary>Sets the magnitude seen by one instrument (null: unknown or invalid, never within reach).</summary>
        public SurveyTarget WithMagnitude(string instrumentId, double? magnitude)
        {
            _magnitudes[instrumentId] = magnitude;
            return this;
        }

        public double? MagnitudeFor(string instrumentId) =>
            _magnitudes.TryGetValue(instrumentId, out var m) ? m : null;
    }

    /// <summary>A region a survey covers: answers "is this target in me?" (at the evaluation time).</summary>
    public interface ISurveyRegion
    {
        string Name { get; }
        bool Contains(SurveyTarget target);
    }

    /// <summary>A region defined by the ids it contains (the surroundings of a planetary system, invented kinds in tests).</summary>
    public sealed class TargetSetRegion : ISurveyRegion
    {
        private readonly HashSet<string> _ids;

        public TargetSetRegion(string name, IEnumerable<string> ids)
        {
            Name = name;
            _ids = new HashSet<string>(ids ?? new string[0], StringComparer.Ordinal);
        }

        public string Name { get; }
        public bool Contains(SurveyTarget target) => target != null && _ids.Contains(target.Id);
    }

    /// <summary>An instrument as an activity uses it: its id and the capability snapshot taken at the start.</summary>
    public sealed class SurveyInstrument
    {
        public SurveyInstrument(string id, ObservationCapability capability)
        {
            Id = id;
            Capability = capability;
        }

        public string Id { get; }
        public ObservationCapability Capability { get; }
    }

    /// <summary>Group rules: speeds add up; reach and capacity are the best member's, never summed.</summary>
    public static class InstrumentGroup
    {
        public static double TotalSpeed(IEnumerable<SurveyInstrument> group)
        {
            double sum = 0;
            foreach (var i in group) sum += i.Capability.Speed;
            return sum;
        }

        public static double BestReach(IList<SurveyInstrument> group)
        {
            var best = double.NegativeInfinity;
            foreach (var i in group) best = Math.Max(best, i.Capability.Reach);
            return best;
        }

        public static int BestCapacity(IEnumerable<SurveyInstrument> group)
        {
            var best = 0;
            foreach (var i in group) best = Math.Max(best, i.Capability.ConfirmationCapacity);
            return best;
        }
    }

    /// <summary>A confirmed target with the magnitude at discovery (null for stars).</summary>
    public sealed class ConfirmedTarget
    {
        public ConfirmedTarget(string id, double? magnitude, double? margin = null)
        {
            Id = id;
            Magnitude = magnitude;
            Margin = margin;
        }

        public string Id { get; }
        public double? Magnitude { get; }

        /// <summary>Reach − magnitude of the best instrument of the group; null for stars.</summary>
        public double? Margin { get; }
    }

    /// <summary>What one survey found. The hint never names a target: only a count and a flag.</summary>
    public sealed class SurveyOutcome
    {
        public SurveyOutcome(IList<ConfirmedTarget> confirmed, int moreDetected, bool faintSignals, double reach)
        {
            Confirmed = confirmed;
            MoreDetected = moreDetected;
            FaintSignals = faintSignals;
            Reach = reach;
        }

        /// <summary>Brightest first (ties in input order), at most the group's capacity.</summary>
        public IList<ConfirmedTarget> Confirmed { get; }

        /// <summary>Detected but beyond the capacity.</summary>
        public int MoreDetected { get; }

        /// <summary>A target within reach failed its roll, or one was beyond reach by at most the faint-signal window.</summary>
        public bool FaintSignals { get; }

        /// <summary>The group's reach (for "nothing new brighter than magnitude N").</summary>
        public double Reach { get; }
    }

    /// <summary>
    /// Evaluates a survey: eligible targets in the region, within reach for at least one instrument (hard maximum),
    /// independent seeded rolls, brightest first up to the confirmation capacity, and the hint.
    /// </summary>
    public static class SurveyRules
    {
        private sealed class Detection
        {
            public SurveyTarget Target;
            public double? Magnitude;
            public double? Margin;
            public double SortKey;
        }

        public static SurveyOutcome Evaluate(IEnumerable<SurveyTarget> targets, ISurveyRegion region,
            IList<SurveyInstrument> instruments, ulong activitySeed, SkywatchSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (instruments == null || instruments.Count == 0)
                return new SurveyOutcome(new List<ConfirmedTarget>(), 0, false, double.NegativeInfinity);

            var detected = new List<Detection>();
            var faint = false;
            if (targets != null && region != null)
            {
                foreach (var target in targets)
                {
                    if (target == null || !target.Eligible || !region.Contains(target)) continue;

                    double margin;
                    double? magnitude = null;
                    if (target.AlwaysWithinReach)
                    {
                        margin = double.PositiveInfinity;
                    }
                    else
                    {
                        margin = double.NegativeInfinity;
                        foreach (var instrument in instruments)
                        {
                            var m = target.MagnitudeFor(instrument.Id);
                            if (!m.HasValue) continue;
                            var candidate = Magnitude.Margin(instrument.Capability.Reach, m.Value);
                            if (candidate > margin)
                            {
                                margin = candidate;
                                magnitude = m;
                            }
                        }
                        if (!magnitude.HasValue) continue; // no valid magnitude: not within reach, no signal
                    }

                    if (margin < 0)
                    {
                        if (margin >= -settings.FaintSignalWindow) faint = true;
                        continue;
                    }

                    var chance = target.AlwaysWithinReach
                        ? settings.ChanceCap
                        : Magnitude.SurveyChance(margin, target.Bonus, settings);
                    if (StableHash.Roll(activitySeed, target.Id) < chance)
                    {
                        detected.Add(new Detection
                        {
                            Target = target,
                            Magnitude = magnitude,
                            Margin = double.IsPositiveInfinity(margin) ? (double?)null : margin,
                            SortKey = magnitude ?? double.NegativeInfinity,
                        });
                    }
                    else
                    {
                        faint = true;
                    }
                }
            }

            detected.Sort((a, b) =>
            {
                var byBrightness = a.SortKey.CompareTo(b.SortKey);
                return byBrightness != 0 ? byBrightness : a.Target.Order.CompareTo(b.Target.Order);
            });

            var capacity = InstrumentGroup.BestCapacity(instruments);
            var confirmed = new List<ConfirmedTarget>();
            for (var i = 0; i < detected.Count && i < capacity; i++)
                confirmed.Add(new ConfirmedTarget(detected[i].Target.Id, detected[i].Magnitude, detected[i].Margin));

            return new SurveyOutcome(confirmed, detected.Count - confirmed.Count, faint, InstrumentGroup.BestReach(instruments));
        }
    }
}
