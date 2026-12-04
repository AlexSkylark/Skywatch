using System;
using System.Collections.Generic;

namespace Skywatch.Core.Compatibility
{
    /// <summary>
    /// Finds whether a mod Skywatch adapts is loaded. The Core knows no mod by name: each integration of the KSP layer
    /// passes the assembly names its mod can be loaded under.
    /// </summary>
    public static class CompatibleMods
    {
        /// <summary>
        /// True if a loaded assembly is named exactly one of <paramref name="acceptedNames"/> (any casing). A name that
        /// only contains one of them (a different mod) does not count; a null or empty list finds nothing.
        /// </summary>
        public static bool IsLoaded(IEnumerable<string> loadedAssemblyNames, params string[] acceptedNames)
        {
            if (loadedAssemblyNames == null || acceptedNames == null) return false;
            foreach (var loaded in loadedAssemblyNames)
            {
                if (string.IsNullOrEmpty(loaded)) continue;
                foreach (var accepted in acceptedNames)
                {
                    if (string.Equals(loaded, accepted, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }
    }
}
