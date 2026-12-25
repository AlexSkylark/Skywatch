using System.Collections.Generic;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// The bank of grass around the Observatory's base plate. The land falls about four metres away from the Tracking
    /// Station here; the bank carries the plate down to it, as the stock buildings' grounds do. It is not part of the
    /// building, so it is neither highlighted nor clicked.
    /// </summary>
    internal static class ObservatoryGround
    {
        private const string ObjectName = "SkywatchObservatoryGround";
        private const int SceneryLayer = 15;

        /// <summary>Height of the bank's upper edge (inside the plate's sloped rim) and lower edge (under the terrain).</summary>
        private const float Top = -0.1f, Bottom = -8f;

        /// <summary>How far the bank reaches out from the plate, in metres.</summary>
        private const float Reach = 26f;

        /// <summary>The plate's outline in the building's frame (x east, z north), clockwise seen from above.</summary>
        private static readonly Vector2[] Plate =
        {
            new Vector2(0f, ObservatoryModels.HalfLength),
            new Vector2(ObservatoryModels.HalfWidth, ObservatoryModels.HalfSide),
            new Vector2(ObservatoryModels.HalfWidth, -ObservatoryModels.HalfSide),
            new Vector2(0f, -ObservatoryModels.HalfLength),
            new Vector2(-ObservatoryModels.HalfWidth, -ObservatoryModels.HalfSide),
            new Vector2(-ObservatoryModels.HalfWidth, ObservatoryModels.HalfSide),
        };

        public static GameObject Create(Transform parent)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var n = Plate.Length;
            for (var ring = 0; ring < 2; ring++)
            {
                foreach (var corner in Plate)
                {
                    var p = corner;
                    if (ring == 1) p += p.normalized * Reach;
                    vertices.Add(new Vector3(p.x, ring == 0 ? Top : Bottom, p.y));
                }
            }
            for (var i = 0; i < n; i++)
            {
                var j = (i + 1) % n;
                triangles.AddRange(new[] { i, n + j, j, i, n + i, n + j });
            }
            var mesh = new Mesh { name = ObjectName };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            ObservatoryGrass.Map(mesh, 1f);
            // Lit as level ground, like the skirts of the stock grounds: it blends into the terrain, and a terrain shader
            // does not take it for a cliff.
            var normals = new Vector3[vertices.Count];
            for (var i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();

            var ground = new GameObject(ObjectName) { layer = SceneryLayer };
            ground.transform.SetParent(parent, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            ground.AddComponent<MeshRenderer>().sharedMaterial = PlainGrass();
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            return ground;
        }

        public static void Destroy(GameObject ground)
        {
            if (ground == null) return;
            UnityEngine.Object.Destroy(ground.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.Destroy(ground);
        }

        private static Material _plainGrass;

        /// <summary>A plain green, for the case that the KSC's own ground material is not found.</summary>
        private static Material PlainGrass()
        {
            if (_plainGrass == null)
                _plainGrass = new Material(Shader.Find("KSP/Diffuse"))
                {
                    name = ObjectName,
                    color = new Color(0.36f, 0.47f, 0.2f),
                    hideFlags = HideFlags.HideAndDontSave,
                };
            return _plainGrass;
        }
    }
}
