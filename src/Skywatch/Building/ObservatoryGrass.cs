using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// The KSC's own grass on the Observatory's lawn and on the bank around it. The renderers share the very material of
    /// the ground next door (the Tracking Station's), so a mod that changes the KSC's grass changes ours with it, also
    /// while the scene runs.
    /// </summary>
    internal static class ObservatoryGrass
    {
        /// <summary>Metres of ground one repeat of the stock grass texture covers (the stock sites: about 4.4).</summary>
        private const float Tile = 4.4f;

        /// <summary>The stock ground material draws roads from a mask in the second UVs; this spot of it is only grass.</summary>
        private static readonly Vector2 GrassOnly = new Vector2(0.02f, 0.02f);

        private static MeshRenderer _source;

        /// <summary>
        /// Told of a renderer each time it is given the KSC's ground material, with the renderer the material came from,
        /// or null. Set by the integration of a mod that draws that material with values of its own per renderer, only
        /// while the integration is active.
        /// </summary>
        public static Action<Renderer, Renderer> GroundAssigned { get; set; }

        /// <summary>The UVs the ground material needs, for a flat (or nearly flat) mesh.</summary>
        /// <param name="scale">Metres at the KSC per unit of the mesh.</param>
        public static void Map(Mesh mesh, float scale)
        {
            var vertices = mesh.vertices;
            var uvs = new Vector2[vertices.Length];
            var maskUvs = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                uvs[i] = new Vector2(vertices[i].x, vertices[i].z) * (scale / Tile);
                maskUvs[i] = GrassOnly;
            }
            mesh.uv = uvs;
            mesh.uv2 = maskUvs;
        }

        /// <summary>Gives the renderers the material the KSC's ground has now; they keep theirs if there is none.</summary>
        public static void Apply(List<MeshRenderer> renderers)
        {
            if (_source == null || !_source.gameObject.activeInHierarchy)
            {
                var found = Find();
                if (found != null) _source = found;
            }
            var material = _source != null ? _source.sharedMaterial : null;
            if (material == null) return;
            foreach (var renderer in renderers)
            {
                if (renderer == null || renderer.sharedMaterial == material) continue;
                renderer.sharedMaterial = material;
                GroundAssigned?.Invoke(renderer, _source);
            }
        }

        /// <summary>The ground of the Tracking Station; of another building if it has none.</summary>
        private static MeshRenderer Find()
        {
            var station = Ground(PSystemSetup.Instance.GetSpaceCenterFacility("TrackingStation"));
            if (station != null) return station;
            foreach (var facility in PSystemSetup.Instance.SpaceCenterFacilities)
            {
                var ground = Ground(facility);
                if (ground != null) return ground;
            }
            return null;
        }

        private static MeshRenderer Ground(PSystemSetup.SpaceCenterFacility facility)
        {
            if (facility == null || facility.facilityTransform == null) return null;
            foreach (var renderer in facility.facilityTransform.GetComponentsInChildren<MeshRenderer>())
                if (renderer.name.IndexOf("ground", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    renderer.sharedMaterial != null)
                    return renderer;
            return null;
        }
    }
}
