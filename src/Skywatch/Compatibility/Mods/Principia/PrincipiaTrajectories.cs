using System;

namespace Skywatch.Compatibility.Mods.Principia
{
    /// <summary>
    /// Patches <c>PrincipiaPluginAdapter.show_celestial_trajectory(CelestialBody)</c> (postfix). Principia switches the
    /// stock orbit lines off and plots each body's trajectory itself, so Skywatch's veto on the stock line does not
    /// reach it. The answer turns from true to false while Skywatch hides the body's orbit; Principia asks about a
    /// body's moons separately, so each is decided on its own. It runs every frame the map is open: it only reads the
    /// presentation cache.
    /// </summary>
    internal static class PrincipiaTrajectories
    {
        /// <summary>The patched method, for the Debug self-test.</summary>
        public static System.Reflection.MethodInfo Method { get; set; }

        private static void Postfix(ref bool __result, CelestialBody celestial)
        {
            try
            {
                if (__result && Visibility.PresentationCache.HidesOrbit(celestial)) __result = false;
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(PrincipiaTrajectories), e);
            }
        }
    }
}
