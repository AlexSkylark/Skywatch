using System;
using System.Collections.Generic;
using Skywatch.Building;
using UnityEngine;

namespace Skywatch.Compatibility.Mods.Parallax
{
    /// <summary>
    /// Parallax Continued (1.1.0 and later) draws the KSC's ground with its own shader. It changes the shared materials,
    /// which the Observatory's grass wears too, but sets the terrain's colour on each renderer it finds when a scene starts
    /// or a stock building changes level; without that colour the grass is white. This integration hands it the
    /// Observatory's grass through the entry it has for other mods' structures. It patches nothing.
    /// </summary>
    internal sealed class ParallaxIntegration : Integration
    {
        private Action<Component> _queue;

        public override string ModName => "ParallaxContinued";

        protected override string[] AssemblyNames => new[] { ModName };

        public override bool HasPatches => false;

        protected override void Resolve()
        {
            Part(ModName, () =>
            {
                var ground = Reflect.Type("Parallax.Structures.StructureGroundTerrain");
                var queue = Reflect.Method(ground, "QueueRenderers", new[] { typeof(Component) });
                _queue = (Action<Component>)Delegate.CreateDelegate(typeof(Action<Component>), queue);
                return new List<PatchSpec>();
            });
        }

        protected override void OnApplied() => ObservatoryGrass.Dressed = Hand;

        private void Hand(MeshRenderer renderer)
        {
            try
            {
                _queue(renderer);
            }
            catch (Exception e)
            {
                // Fail-open: the grass stays as without the integration.
                Patches.PatchRegistry.ReportError(nameof(ParallaxIntegration), e);
            }
        }
    }
}
