using System;
using System.Collections.Generic;

namespace Skywatch.Compatibility.Mods.Principia
{
    /// <summary>
    /// Principia replaces the stock orbit lines with its own plots and lists every celestial in its reference frame
    /// selectors. Two independent parts: <see cref="PrincipiaTrajectories"/> (the plotted orbits) and
    /// <see cref="PrincipiaFrameSelector"/> (the frame selectors' rows).
    /// </summary>
    internal sealed class PrincipiaIntegration : Integration
    {
        private const string Namespace = "principia.ksp_plugin_adapter.";

        public override string ModName => "Principia";

        // The file is ksp_plugin_adapter.dll and the project names its assembly principia.ksp_plugin_adapter: either
        // can be what the game lists.
        protected override string[] AssemblyNames => new[] { "ksp_plugin_adapter", "principia.ksp_plugin_adapter" };

        protected override void Resolve()
        {
            Part("trajectories", () =>
            {
                var adapter = Reflect.Type(Namespace + "PrincipiaPluginAdapter");
                var method = Reflect.Method(adapter, "show_celestial_trajectory", new[] { typeof(CelestialBody) });
                PrincipiaTrajectories.Method = method;
                return new List<PatchSpec>
                {
                    new PatchSpec(method, postfix: Reflect.Own(typeof(PrincipiaTrajectories), "Postfix")),
                };
            });

            Part("frame selector", () =>
            {
                var generic = Reflect.Type(Namespace + "ReferenceFrameSelector`1");
                var specs = new List<PatchSpec>();
                var closedTypes = new List<Type>();
                foreach (var parameters in new[] { "PlottingFrameParameters", "NavigationFrameParameters" })
                {
                    var closed = generic.MakeGenericType(Reflect.Type(Namespace + parameters));
                    closedTypes.Add(closed);
                    foreach (var name in PrincipiaFrameSelector.RowMethods)
                    {
                        var method = Reflect.Method(closed, name.Key, name.Value);
                        specs.Add(new PatchSpec(method, prefix: Reflect.Own(typeof(PrincipiaFrameSelector), name.Key)));
                    }
                }
                PrincipiaFrameSelector.Bind(closedTypes);
                return specs;
            });
        }
    }
}
