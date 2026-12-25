using System;
using System.Collections.Generic;
using Skywatch.Building;
using UnityEngine;

namespace Skywatch.Compatibility.Mods.Parallax
{
    /// <summary>
    /// Parallax Continued draws the KSC's ground material with its own terrain shader. The tint of that shader is not in
    /// the material: Parallax sets it on every ground renderer it knows, which are those it finds when a scene starts or
    /// a stock building changes level. The Observatory is built after that, so its lawn wore the material without a tint
    /// and was white. This integration hands the lawn to <c>StructureGroundTerrain.QueueRenderers</c>, the method Parallax
    /// itself uses for ground that arrives late. Parallax then also puts the tint back after the game's mouse-over
    /// highlight clears it.
    /// </summary>
    internal sealed class ParallaxIntegration : Integration
    {
        private static Action<Component> _queueRenderers;

        public override string ModName => "Parallax";

        protected override string[] AssemblyNames => new[] { "ParallaxContinued" };

        public override bool UsesPatches => false;

        protected override void Resolve()
        {
            Part(ModName, () =>
            {
                var ground = Reflect.Type("Parallax.Structures.StructureGroundTerrain");
                var queue = Reflect.Method(ground, "QueueRenderers", new[] { typeof(Component) });
                _queueRenderers = (Action<Component>)Delegate.CreateDelegate(typeof(Action<Component>), queue);
                return new List<PatchSpec>();
            });
        }

        protected override void OnApplied() => ObservatoryGrass.GroundAssigned = Register;

        private static void Register(Renderer renderer)
        {
            try
            {
                _queueRenderers(renderer);
            }
            catch (Exception e)
            {
                // The lawn stays untinted; the building must not fail for it.
                Patches.PatchRegistry.ReportError(nameof(ParallaxIntegration) + "." + nameof(Register), e);
            }
        }
    }
}
