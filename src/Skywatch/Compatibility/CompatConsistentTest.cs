#if DEBUG
using System.Collections.Generic;
using HarmonyLib;
using Skywatch.Core.Diagnostics;
using Skywatch.Dev.SelfTests;

namespace Skywatch.Compatibility
{
    /// <summary>
    /// Every integration is in the state its mod calls for: a mod that is not installed has none of its patches, an
    /// active one has all of them installed under its own Harmony id (none if it only calls the mod), an inactive one has
    /// none. Read from Harmony's own records of who patched what.
    /// </summary>
    internal sealed class CompatConsistentTest : ISelfTest
    {
        public string Id => "compat-integrations-consistent";

        public bool CanRun(GameScenes scene) => true;

        public SelfTestResult Run()
        {
            var problems = new List<string>();
            var patched = new List<System.Reflection.MethodBase>(Harmony.GetAllPatchedMethods());
            foreach (var integration in CompatRegistry.Integrations)
            {
                var owned = new List<string>();
                foreach (var method in patched)
                {
                    if (integration.OwnsPatchOn(method)) owned.Add(method.DeclaringType?.Name + "." + method.Name);
                }

                switch (integration.State)
                {
                    case IntegrationState.NotInstalled:
                    case IntegrationState.Inactive:
                        if (owned.Count > 0) problems.Add($"{integration.ModName} is {integration.State} but has patches: {string.Join(", ", owned)}");
                        break;
                    case IntegrationState.Active:
                    case IntegrationState.Partial:
                        if (integration.UsesPatches && integration.Targets.Count == 0)
                            problems.Add($"{integration.ModName} is active with no patch");
                        foreach (var target in integration.Targets)
                        {
                            if (!integration.OwnsPatchOn(target))
                                problems.Add($"{integration.ModName}: no patch installed on {target.DeclaringType?.Name}.{target.Name}");
                        }
                        break;
                    default:
                        problems.Add($"{integration.ModName} was never applied");
                        break;
                }
            }
            return SelfTestResult.FailIfAny(Id, "integrations out of step", problems);
        }
    }
}
#endif
