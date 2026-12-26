using System;
using System.Collections.Generic;
using Skywatch.Compatibility.Mods.Astrogator;
using Skywatch.Compatibility.Mods.Bureaucracy;
using Skywatch.Compatibility.Mods.Parallax;
using Skywatch.Compatibility.Mods.Principia;

namespace Skywatch.Compatibility
{
    /// <summary>
    /// Applies the integrations with other mods, once, after Skywatch's own patches, and keeps their states for the
    /// Debug tools. It knows the integrations only as a list: what each mod needs lives in its own folder.
    /// </summary>
    internal static class CompatRegistry
    {
        private static bool _applied;

        /// <summary>Every integration, in the order they are applied.</summary>
        public static IList<Integration> Integrations { get; } = new List<Integration>
        {
            new AstrogatorIntegration(),
            new PrincipiaIntegration(),
            new BureaucracyIntegration(),
            new ParallaxIntegration(),
        };

        /// <summary>True if any integration that patches its mod is applied (without one, nothing is published for other mods).</summary>
        public static bool AnyActive
        {
            get
            {
                foreach (var integration in Integrations)
                {
                    if (integration.IsApplied && integration.HasPatches) return true;
                }
                return false;
            }
        }

        public static Integration Find(string modName)
        {
            foreach (var integration in Integrations)
            {
                if (string.Equals(integration.ModName, modName, StringComparison.OrdinalIgnoreCase)) return integration;
            }
            return null;
        }

        public static void ApplyAll()
        {
            if (_applied) return;
            _applied = true;

            var names = new List<string>();
            try
            {
                foreach (var loaded in AssemblyLoader.loadedAssemblies)
                {
                    if (loaded == null || loaded.assembly == null) continue;
                    names.Add(loaded.assembly.GetName().Name);
                    // A KSPAssembly attribute can rename an assembly for the game; both names count.
                    if (!string.IsNullOrEmpty(loaded.name)) names.Add(loaded.name);
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "CompatRegistry.ApplyAll (assembly names)");
            }

            var forcedOff = ForcedOff();
            foreach (var integration in Integrations)
            {
                try
                {
                    integration.Apply(names, forcedOff.Contains(integration.ModName));
                }
                catch (Exception e)
                {
                    Log.Exception(e, "Compatibility." + integration.ModName);
                }
            }
        }

        /// <summary>
        /// Debug builds: <c>-skywatch-compat-off=Name,Name</c> keeps those integrations off for the session, to test what
        /// a mod does without its integration. Release builds never read it.
        /// </summary>
        private static HashSet<string> ForcedOff()
        {
            var off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
#if DEBUG
            const string prefix = "-skywatch-compat-off=";
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (!arg.StartsWith(prefix, StringComparison.Ordinal)) continue;
                foreach (var name in arg.Substring(prefix.Length).Split(','))
                {
                    if (name.Length > 0) off.Add(name.Trim());
                }
            }
#endif
            return off;
        }
    }
}
