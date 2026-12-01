using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Sectors
{
    /// <summary>What a look at a body says about undiscovered moons. Never a count, a name or a position.</summary>
    public enum CompanionSign
    {
        /// <summary>Not decided (reports saved before sky sectors).</summary>
        NotRecorded = 0,

        /// <summary>No companions seen with this instrument.</summary>
        None = 1,

        /// <summary>Something beyond reach by at most the faint-signal window.</summary>
        Traces = 2,

        /// <summary>An undiscovered moon within reach, now or at the body's next closest approach.</summary>
        Companions = 3,
    }

    /// <summary>Magnitudes the rule asks for; it only ever asks about the body's undiscovered children.</summary>
    public sealed class CompanionRequest
    {
        public DiscoveryLedger Ledger { get; set; }
        public BodyHierarchy Hierarchy { get; set; }
        public HomeSystem System { get; set; }
        public string HomeWorld { get; set; }
        public ICollection<string> BodiesWithVessels { get; set; }

        /// <summary>Magnitude seen from the instrument now; null if unusable.</summary>
        public Func<string, string, double?> MagnitudeNow { get; set; }

        /// <summary>
        /// Magnitude of the second argument (a child) at the first argument's (its parent's) next closest approach;
        /// null without a prediction.
        /// </summary>
        public Func<string, string, double?> MagnitudeAtBest { get; set; }

        public double Reach { get; set; }
        public double Window { get; set; }
    }

    /// <summary>The faint-companions rule (docs/specs/v0.1-sky-sectors.md, "Faint companions").</summary>
    public static class FaintCompanions
    {
        public static CompanionSign Evaluate(string body, CompanionRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (body == null || request.Hierarchy.GetParent(body) == null) return CompanionSign.None;
            if (DiscoveryVisibility.VisibleState(request.Ledger, request.Hierarchy, body) < DiscoveryState.Surveyed)
                return CompanionSign.None;

            var traces = false;
            foreach (var descriptor in request.System.Bodies)
            {
                var child = descriptor.Name;
                if (request.Hierarchy.GetParent(child) != body || !IsUndiscovered(child, descriptor, request)) continue;
                if (request.System.IsStar(child)) return CompanionSign.Companions;

                var best = Brighter(request.MagnitudeNow?.Invoke(body, child), request.MagnitudeAtBest?.Invoke(body, child));
                if (!best.HasValue) continue;
                if (best.Value <= request.Reach) return CompanionSign.Companions;
                if (best.Value - request.Reach <= request.Window) traces = true;
            }
            return traces ? CompanionSign.Traces : CompanionSign.None;
        }

        /// <summary>The sign of every body of a list (the catalog).</summary>
        public static IDictionary<string, CompanionSign> Signs(IEnumerable<string> bodies, CompanionRequest request)
        {
            var result = new Dictionary<string, CompanionSign>(StringComparer.Ordinal);
            foreach (var body in bodies) result[body] = Evaluate(body, request);
            return result;
        }

        /// <summary>The bodies of a list (the catalog) that have faint companions.</summary>
        public static ISet<string> Marked(IEnumerable<string> bodies, CompanionRequest request) => Marked(Signs(bodies, request));

        public static ISet<string> Marked(IDictionary<string, CompanionSign> signs)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in signs)
            {
                if (pair.Value == CompanionSign.Companions) result.Add(pair.Key);
            }
            return result;
        }

        /// <summary>
        /// What there is to say about a whole system (the home planet's surroundings): the strongest sign of any of its
        /// bodies, since one survey covers all of them, moons of moons included.
        /// </summary>
        public static CompanionSign Surroundings(IDictionary<string, CompanionSign> signs, IEnumerable<string> system)
        {
            var strongest = CompanionSign.None;
            foreach (var body in system)
            {
                // Declared in order of strength.
                if (signs.TryGetValue(body, out var sign) && sign > strongest) strongest = sign;
            }
            return strongest;
        }

        /// <summary>A survey candidate except for the reach.</summary>
        private static bool IsUndiscovered(string child, BodyDescriptor descriptor, CompanionRequest request) =>
            request.Ledger.IsRegistered(child) &&
            request.Ledger.Get(child) == DiscoveryState.Unknown &&
            !descriptor.IsRoot &&
            child != request.HomeWorld &&
            !(request.BodiesWithVessels != null && request.BodiesWithVessels.Contains(child));

        /// <summary>The lower magnitude of the two that exist.</summary>
        private static double? Brighter(double? a, double? b)
        {
            if (!a.HasValue) return b;
            if (!b.HasValue) return a;
            return Math.Min(a.Value, b.Value);
        }
    }
}
