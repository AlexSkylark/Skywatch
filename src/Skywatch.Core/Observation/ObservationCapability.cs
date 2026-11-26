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
    }

    /// <summary>
    /// What an observing instrument can do. Design constraint (docs/roadmap.md):
    /// "telescope is an abstraction, not a part" - any part, building or other mod's part
    /// can provide this, so nothing here refers to a specific part.
    /// </summary>
    public readonly struct ObservationCapability
    {
        public ObservationCapability(double apertureMeters, double maxRangeMeters, ObservationTypes types)
        {
            if (apertureMeters < 0) throw new ArgumentOutOfRangeException(nameof(apertureMeters));
            if (maxRangeMeters < 0) throw new ArgumentOutOfRangeException(nameof(maxRangeMeters));
            ApertureMeters = apertureMeters;
            MaxRangeMeters = maxRangeMeters;
            Types = types;
        }

        public double ApertureMeters { get; }
        public double MaxRangeMeters { get; }
        public ObservationTypes Types { get; }

        public bool Supports(ObservationTypes type) => type != ObservationTypes.None && (Types & type) == type;

        public override string ToString() =>
            $"aperture={ApertureMeters}m range={MaxRangeMeters}m types={Types}";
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
    }
}
