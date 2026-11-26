using System;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Engine-agnostic description of a celestial body. The KSP layer builds these from
    /// CelestialBody so the rules in Core never depend on stock body names (planet packs!).
    /// </summary>
    public sealed class BodyDescriptor
    {
        public BodyDescriptor(string name, string parentName, bool isHomeWorld, bool isRoot)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Body name is required.", nameof(name));
            Name = name;
            ParentName = parentName;
            IsHomeWorld = isHomeWorld;
            IsRoot = isRoot;
        }

        /// <summary>Unique body name (KSP: CelestialBody.bodyName).</summary>
        public string Name { get; }

        /// <summary>Name of the body this one orbits; null for the root star.</summary>
        public string ParentName { get; }

        /// <summary>True for the player's home world (Kerbin in stock, anything in a planet pack).</summary>
        public bool IsHomeWorld { get; }

        /// <summary>True for the root of the system (the Sun in stock).</summary>
        public bool IsRoot { get; }

        public override string ToString() => Name;
    }
}
