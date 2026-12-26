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
    /// and was white. This integration does two things for each renderer of the lawn:
    /// <list type="bullet">
    /// <item>It copies the tint of the ground the material came from. That works in every scene.</item>
    /// <item>It hands the renderer to <c>StructureGroundTerrain.QueueRenderers</c>, the method Parallax itself uses for
    /// ground that arrives late, so Parallax puts the tint back after the game's mouse-over highlight clears it. This
    /// alone is not enough: Parallax ignores a renderer with no planet among its parents, and KSP Retooled takes the KSC
    /// out of its planet's hierarchy while a flight is near it.</item>
    /// </list>
    /// </summary>
    internal sealed class ParallaxIntegration : Integration
    {
        private static readonly int TerrainColor = Shader.PropertyToID("_TerrainColor");

        private static Action<Component> _queueRenderers;
        private static MaterialPropertyBlock _properties;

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

        private static void Register(Renderer renderer, Renderer source)
        {
            try
            {
                CopyTint(source, renderer);
                _queueRenderers(renderer);
            }
            catch (Exception e)
            {
                // The lawn stays untinted; the building must not fail for it.
                Patches.PatchRegistry.ReportError(nameof(ParallaxIntegration) + "." + nameof(Register), e);
            }
        }

        private static void CopyTint(Renderer source, Renderer renderer)
        {
            if (_properties == null) _properties = new MaterialPropertyBlock();
            source.GetPropertyBlock(_properties);
            var tint = _properties.GetColor(TerrainColor);
            // Not set yet on the source: a tint is never all zero.
            if (tint == default(Color)) return;
            // Only the tint: the source may be highlighted right now.
            renderer.GetPropertyBlock(_properties);
            _properties.SetColor(TerrainColor, tint);
            renderer.SetPropertyBlock(_properties);
        }
    }
}
