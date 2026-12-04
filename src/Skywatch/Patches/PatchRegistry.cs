using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Skywatch.Patches
{
    /// <summary>
    /// Applies every Harmony patch in the assembly once and logs, for each target method, whether the
    /// patch is installed. In a released build that log line is how a bug report shows a failed patch.
    /// </summary>
    internal static class PatchRegistry
    {
        public const string HarmonyId = "Skywatch";

        private static readonly HashSet<string> ReportedErrors = new HashSet<string>();
        private static bool _applied;

        /// <summary>The methods Skywatch patches (also used by the self-tests to confirm a patch is installed).</summary>
        public static MethodBase[] Targets => new MethodBase[]
        {
            OrbitRendererDrawOrbitPatch.Target(),
            OrbitRendererCanDrawAnyIconsPatch.Target(),
            PlanetariumCameraSetTargetPatch.Target(),
            PlanetariumCameraSetTargetBodyPatch.Target(),
            SpaceTrackingOnCBIconClickedPatch.Target(),
            FlightGlobalsSetVesselTargetPatch.Target(),
            SetAsTargetCheckAvailablePatch.Target(),
            FocusObjectCheckAvailablePatch.Target(),
            OrbitTargeterSetMenuModePatch.Target(),
            MapContextMenuConstructorPatch.Target(),
            ContractGeneratePatch.Target(),
            KscFacilityContextMenuValuesPatch.Target(),
            KscFacilityContextMenuPreviewPatch.Target(),
            ArchiveRowsPatch.Target(),
            ArchiveSubjectsPatch.Target(),
        };

        public static void ApplyAll()
        {
            if (_applied) return;
            _applied = true;
            try
            {
                new Harmony(HarmonyId).PatchAll(typeof(PatchRegistry).Assembly);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Harmony PatchAll");
            }

            foreach (var target in Targets)
            {
                if (target == null)
                    Log.Error("Patch target not found in this KSP version; that part of Skywatch is off.");
                else if (IsInstalled(target))
                    Log.Info($"Patched {Describe(target)}");
                else
                    Log.Error($"Patch not installed: {Describe(target)}; that part of Skywatch is off.");
            }

            // Targets in optional mods: absent is normal.
            var configured = ConfiguredContractInitializePatch.Target();
            if (configured == null && !ConfiguredContractInitializePatch.TypePresent)
                Log.Info("Contract Configurator not installed; its contract generation is not patched.");
            else if (configured == null)
                Log.Error("Contract Configurator found, but ConfiguredContract.Initialize(ContractType) is missing or ambiguous; offers are withdrawn after they appear.");
            else if (IsInstalled(configured))
                Log.Info($"Patched {Describe(configured)}");
            else
                Log.Error($"Patch not installed: {Describe(configured)}; hidden-body offers are withdrawn after they appear.");
        }

        /// <summary>"PlanetariumCamera.SetTarget(CelestialBody)".</summary>
        private static string Describe(MethodBase method)
        {
            var parameters = method.GetParameters();
            var names = new string[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
                names[i] = parameters[i].ParameterType.Name;
            var type = method.DeclaringType != null ? method.DeclaringType.Name : "?";
            return $"{type}.{method.Name}({string.Join(", ", names)})";
        }

        /// <summary>True if a Skywatch prefix or postfix is installed on <paramref name="method"/>.</summary>
        public static bool IsInstalled(MethodBase method)
        {
            if (method == null) return false;
            var info = Harmony.GetPatchInfo(method);
            if (info == null) return false;
            foreach (var patch in info.Prefixes)
            {
                if (patch.owner == HarmonyId) return true;
            }
            foreach (var patch in info.Postfixes)
            {
                if (patch.owner == HarmonyId) return true;
            }
            return false;
        }

        /// <summary>
        /// Logs an exception thrown inside a patch, once per patch: patches run every frame and must
        /// never flood the log. The caller then lets the game's own logic run (fail-open).
        /// </summary>
        public static void ReportError(string patchName, Exception e)
        {
            if (ReportedErrors.Add(patchName)) Log.Exception(e, patchName + " (further errors from this patch are not logged)");
        }
    }
}
