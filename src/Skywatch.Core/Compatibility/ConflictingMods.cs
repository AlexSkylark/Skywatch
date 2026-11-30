using System;
using System.Collections.Generic;

namespace Skywatch.Core.Compatibility
{
    /// <summary>Mods Skywatch cannot run alongside.</summary>
    public static class ConflictingMods
    {
        public const string ResearchBodiesAssembly = "ResearchBodies";

        /// <summary>
        /// True if an assembly is named exactly ResearchBodies (any casing). Names that only contain it belong to
        /// other mods.
        /// </summary>
        public static bool HasResearchBodies(IEnumerable<string> assemblyNames)
        {
            if (assemblyNames == null) return false;
            foreach (var name in assemblyNames)
            {
                if (string.Equals(name, ResearchBodiesAssembly, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
