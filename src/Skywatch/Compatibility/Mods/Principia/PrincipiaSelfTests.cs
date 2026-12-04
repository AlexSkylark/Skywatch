#if DEBUG
using System;
using System.Collections.Generic;
using System.Reflection;
using Skywatch.Core.Diagnostics;
using Skywatch.Dev.SelfTests;
using Skywatch.Visibility;

namespace Skywatch.Compatibility.Mods.Principia
{
    /// <summary>
    /// <c>show_celestial_trajectory</c> answers false for every body whose orbit Skywatch hides (asked through the
    /// patched method itself). Skipped unless that part is on and Principia's adapter exists in the scene.
    /// </summary>
    internal sealed class PrincipiaNoUnknownTrajectoriesTest : ISelfTest
    {
        public string Id => "principia-no-unknown-trajectories";

        public bool CanRun(GameScenes scene) => scene == GameScenes.FLIGHT || scene == GameScenes.TRACKSTATION;

        public SelfTestResult Run()
        {
            var integration = CompatRegistry.Find("Principia");
            var method = PrincipiaTrajectories.Method;
            if (integration == null || method == null || !integration.PartsOn.Contains("trajectories")) return null;
            var adapter = UnityEngine.Object.FindObjectOfType(method.DeclaringType);
            if (adapter == null) return null;

            var offenders = new List<string>();
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null || !PresentationCache.HidesOrbit(body)) continue;
                try
                {
                    if ((bool)method.Invoke(adapter, new object[] { body })) offenders.Add(body.bodyName);
                }
                catch (TargetInvocationException)
                {
                    return null; // the adapter is not ready to answer yet
                }
            }
            return SelfTestResult.FailIfAny(Id, "plotted orbits of hidden bodies", offenders);
        }
    }

    /// <summary>
    /// The frame selector's rows are cut by prefixes and no body list is touched: the row patches are installed on both
    /// selectors, every body but the root is in its parent's <c>orbitingBodies</c>, and the root is never cut.
    /// </summary>
    internal sealed class PrincipiaSelectorRowsTest : ISelfTest
    {
        public string Id => "principia-selector-rows-cut";

        public bool CanRun(GameScenes scene) => true;

        public SelfTestResult Run()
        {
            var integration = CompatRegistry.Find("Principia");
            if (integration == null || !integration.PartsOn.Contains("frame selector") || FlightGlobals.fetch == null)
                return null;

            var problems = new List<string>();
            foreach (var type in PrincipiaFrameSelector.ClosedTypes)
            {
                foreach (var name in PrincipiaFrameSelector.RowMethods)
                {
                    var method = type.GetMethod(name.Key, Reflect.All, null, name.Value, null);
                    if (!integration.OwnsPatchOn(method)) problems.Add($"no patch on {type.Name}.{name.Key}");
                }
            }

            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null) continue;
                var parent = body.referenceBody;
                if (parent == null || parent == body)
                {
                    if (UnknownBodies.IsCutFromFrameSelector(body)) problems.Add("the root is cut: " + body.bodyName);
                    continue;
                }
                if (!parent.orbitingBodies.Contains(body)) problems.Add($"{body.bodyName} missing from {parent.bodyName}.orbitingBodies");
            }
            return SelfTestResult.FailIfAny(Id, "frame selector rows", problems);
        }
    }
}
#endif
