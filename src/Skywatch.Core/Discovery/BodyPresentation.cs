using System;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// What the player is allowed to see and do with a body in a given visible state: the
    /// "Visibility rules" table of docs/roadmap.md, spelled out per element
    /// (docs/specs/v0.01-hide-bodies.md). The KSP layer applies these flags and the in-game
    /// self-tests compare what they observe against them, so the table lives only here.
    /// </summary>
    public readonly struct BodyPresentation : IEquatable<BodyPresentation>
    {
        private static readonly BodyPresentation UnknownPresentation =
            new BodyPresentation(false, false, false, false, false);

        private static readonly BodyPresentation ResolvedPresentation =
            new BodyPresentation(false, true, true, false, false);

        private static readonly BodyPresentation SurveyedPresentation =
            new BodyPresentation(true, true, true, true, false);

        private static readonly BodyPresentation CharacterizedPresentation =
            new BodyPresentation(true, true, true, true, true);

        public BodyPresentation(bool showBody, bool showOrbit, bool showName, bool focusable, bool targetable)
        {
            ShowBody = showBody;
            ShowOrbit = showOrbit;
            ShowName = showName;
            Focusable = focusable;
            Targetable = targetable;
        }

        /// <summary>The scaled-space body mesh (Tracking Station, map view and the flight camera).</summary>
        public bool ShowBody { get; }

        /// <summary>The orbit line in Tracking Station and map view.</summary>
        public bool ShowOrbit { get; }

        /// <summary>The name label / map node of the body.</summary>
        public bool ShowName { get; }

        /// <summary>The map camera may focus the body (click, Tab cycling, context menu).</summary>
        public bool Focusable { get; }

        /// <summary>The body may be set as the active vessel's target.</summary>
        public bool Targetable { get; }

        /// <summary>True if every element is shown and allowed, i.e. Skywatch hides nothing.</summary>
        public bool IsFull => ShowBody && ShowOrbit && ShowName && Focusable && Targetable;

        /// <summary>Presentation for a visible state (always pass the visible state, never the raw ledger state).</summary>
        public static BodyPresentation For(DiscoveryState visibleState)
        {
            switch (visibleState)
            {
                case DiscoveryState.Resolved: return ResolvedPresentation;
                case DiscoveryState.Surveyed: return SurveyedPresentation;
                case DiscoveryState.Characterized: return CharacterizedPresentation;
                default: return UnknownPresentation;
            }
        }

        public bool Equals(BodyPresentation other) =>
            ShowBody == other.ShowBody && ShowOrbit == other.ShowOrbit && ShowName == other.ShowName &&
            Focusable == other.Focusable && Targetable == other.Targetable;

        public override bool Equals(object obj) => obj is BodyPresentation other && Equals(other);

        public override int GetHashCode() =>
            (ShowBody ? 1 : 0) | (ShowOrbit ? 2 : 0) | (ShowName ? 4 : 0) | (Focusable ? 8 : 0) | (Targetable ? 16 : 0);

        public static bool operator ==(BodyPresentation a, BodyPresentation b) => a.Equals(b);

        public static bool operator !=(BodyPresentation a, BodyPresentation b) => !a.Equals(b);

        /// <summary>For logs, e.g. "body=no orbit=yes name=yes focus=no target=no".</summary>
        public override string ToString() =>
            $"body={YesNo(ShowBody)} orbit={YesNo(ShowOrbit)} name={YesNo(ShowName)} " +
            $"focus={YesNo(Focusable)} target={YesNo(Targetable)}";

        private static string YesNo(bool value) => value ? "yes" : "no";
    }
}
