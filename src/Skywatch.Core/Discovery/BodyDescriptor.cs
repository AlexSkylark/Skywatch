using System;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Engine-agnostic description of a celestial body. The KSP layer builds these from
    /// CelestialBody so the rules in Core never depend on stock body names (planet packs!).
    /// </summary>
    public sealed class BodyDescriptor
    {
        /// <param name="radius">Body radius in metres (KSP: CelestialBody.Radius); 0 if unknown.</param>
        /// <param name="semiMajorAxis">Semi-major axis of its orbit around the parent, in metres; 0 if unknown or root.</param>
        /// <param name="isStar">True if the game marks the body as a star (KSP: isStar or a star shader).</param>
        /// <param name="isPoint">True for a point the system does not draw (a planet pack's barycenter).</param>
        public BodyDescriptor(string name, string parentName, bool isHomeWorld, bool isRoot,
            double radius = 0, double semiMajorAxis = 0, bool isStar = false, bool isPoint = false)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Body name is required.", nameof(name));
            Name = name;
            ParentName = parentName;
            IsHomeWorld = isHomeWorld;
            IsRoot = isRoot;
            Radius = radius;
            SemiMajorAxis = semiMajorAxis;
            IsStar = isStar;
            IsPoint = isPoint;
        }

        /// <summary>Unique body name (KSP: CelestialBody.bodyName).</summary>
        public string Name { get; }

        /// <summary>Name of the body this one orbits; null for the root star.</summary>
        public string ParentName { get; }

        /// <summary>True for the player's home world (Kerbin in stock, anything in a planet pack).</summary>
        public bool IsHomeWorld { get; }

        /// <summary>True for the root of the system (the Sun in stock).</summary>
        public bool IsRoot { get; }

        /// <summary>Radius in metres; 0 if unknown.</summary>
        public double Radius { get; }

        /// <summary>Semi-major axis of the orbit around the parent, in metres; 0 if unknown.</summary>
        public double SemiMajorAxis { get; }

        /// <summary>True if the game marks the body as a star; a root counts as a star either way (see BodyRole).</summary>
        public bool IsStar { get; }

        /// <summary>True for a point the system does not draw (a barycenter): never a planet to find.</summary>
        public bool IsPoint { get; }

        public override string ToString() => Name;
    }
}
