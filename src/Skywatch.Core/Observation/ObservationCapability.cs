using System;

namespace Skywatch.Core.Observation
{
    /// <summary>Kinds of observation a provider can perform.</summary>
    [Flags]
    public enum ObservationTypes
    {
        None = 0,
        WideFieldSurvey = 1 << 0,
        NarrowFieldStudy = 1 << 1,
        SpectralAnalysis = 1 << 2,

        /// <summary>Surveys the sky sectors, not only the surroundings.</summary>
        SectorSurvey = 1 << 3,

        All = WideFieldSurvey | NarrowFieldStudy | SpectralAnalysis | SectorSurvey,
    }

    /// <summary>
    /// What an observing instrument can do. Design constraint (docs/roadmap.md):
    /// "telescope is an abstraction, not a part" - any part, building or other mod's part
    /// can provide this, so nothing here refers to a specific part.
    /// </summary>
    public readonly struct ObservationCapability
    {
        public ObservationCapability(double reach, double speed, int confirmationCapacity, ObservationTypes types,
            double apertureMeters = 0)
        {
            if (double.IsNaN(reach) || double.IsInfinity(reach)) throw new ArgumentOutOfRangeException(nameof(reach));
            if (!(speed > 0) || double.IsInfinity(speed)) throw new ArgumentOutOfRangeException(nameof(speed));
            if (confirmationCapacity < 1) throw new ArgumentOutOfRangeException(nameof(confirmationCapacity));
            if (apertureMeters < 0) throw new ArgumentOutOfRangeException(nameof(apertureMeters));
            Reach = reach;
            Speed = speed;
            ConfirmationCapacity = confirmationCapacity;
            Types = types;
            ApertureMeters = apertureMeters;
        }

        /// <summary>Limiting magnitude: a target fainter than this (higher magnitude) is never confirmed.</summary>
        public double Reach { get; }

        /// <summary>Multiplier on base durations (&gt; 0).</summary>
        public double Speed { get; }

        /// <summary>How many targets one survey can confirm (≥ 1).</summary>
        public int ConfirmationCapacity { get; }

        public ObservationTypes Types { get; }

        /// <summary>Information only in v0.1; v0.2 telescopes derive their reach from it.</summary>
        public double ApertureMeters { get; }

        public bool Supports(ObservationTypes type) => type != ObservationTypes.None && (Types & type) == type;

        public override string ToString() =>
            $"reach={Reach} speed={Speed} capacity={ConfirmationCapacity} types={Types} aperture={ApertureMeters}m";
    }

    /// <summary>
    /// Anything that can observe the sky: the KSC Observatory, a Skywatch telescope part,
    /// or (later, via ModuleManager patch) a CactEye optic.
    /// </summary>
    public interface IObservationProvider
    {
        string ProviderId { get; }
        bool IsOperational { get; }
        ObservationCapability Capability { get; }

        /// <summary>
        /// The body the instrument observes from (it observes from that body's centre). The KSP layer turns it into
        /// distances at a given time; Core only compares names and distances.
        /// </summary>
        string ObserverBodyName { get; }
    }
}
