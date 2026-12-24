using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// The building's models: Skywatch's own, one per level, never taken from the settings. They ship as .mu files in
    /// GameData/Skywatch/Observatory; a level past the third shows the third's. The origin of a model is the middle of its
    /// base plate at ground level; the plate is long in x, the domes stand at its +x end and the entrance is on its -z side.
    /// </summary>
    internal static class ObservatoryModels
    {
        private const string ModelName = "SkywatchObservatoryModel";
        private const string ModelUrl = "Skywatch/Observatory/KSCTelescope_Lvl";
        private const int ModelCount = 3;

        /// <summary>The layer of local scenery: the one the game looks for clicks on buildings in.</summary>
        private const int SceneryLayer = 15;

        /// <summary>
        /// Size of the models at the KSC, relative to the files: the plate (138 m across) then fills the space between
        /// the Tracking Station and R&amp;D (147 m).
        /// </summary>
        public const float Scale = 3f;

        /// <summary>Lays the plate's long side along the Tracking Station, with the domes at the south end, away from the KSC.</summary>
        private const float Turn = 90f;

        /// <summary>
        /// The plate from its middle, in metres at the KSC: to the long sides (east and west), to the corners at their ends
        /// and to the pointed tips (north and south).
        /// </summary>
        public const float HalfWidth = 23f * Scale, HalfSide = 30f * Scale, HalfLength = 44.7f * Scale;

        private const string LawnTexture = "Telescope_Lawn";

        /// <summary>Null if the model is missing (the caller then falls back to no building).</summary>
        public static GameObject Create(int levelNumber, Transform parent, out string source)
        {
            source = ModelUrl + Mathf.Clamp(levelNumber, 1, ModelCount);
            var model = GameDatabase.Instance.GetModel(source);
            if (model == null)
            {
                Log.Warn($"Observatory building: the model {source} is not in the game database.");
                return null;
            }
            model.name = ModelName;
            foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = SceneryLayer;
            var transform = model.transform;
            transform.SetParent(parent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.Euler(0f, Turn, 0f);
            transform.localScale = Vector3.one * Scale;
            model.SetActive(true);
            return model;
        }

        /// <summary>
        /// The renderers of the model's lawn, ready for the KSC's ground material. Until they get it they show the grass
        /// the model comes with.
        /// </summary>
        public static void CollectLawn(GameObject model, List<MeshRenderer> lawn)
        {
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material == null || material.mainTexture == null) continue;
                if (!material.mainTexture.name.EndsWith(LawnTexture, StringComparison.Ordinal)) continue;
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                if (!mesh.isReadable) continue;
                ObservatoryGrass.Map(mesh, Scale);
                lawn.Add(renderer);
            }
        }

        /// <summary>
        /// Bounds of the model's meshes in the axes of <paramref name="space"/> (renderer bounds are aligned with the
        /// world, whose up is not the ground's).
        /// </summary>
        public static bool TryBounds(GameObject model, Transform space, out Bounds bounds)
        {
            bounds = new Bounds();
            var any = false;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || filter.GetComponent<MeshRenderer>() == null) continue;
                var matrix = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var local = mesh.bounds;
                for (var corner = 0; corner < 8; corner++)
                {
                    var point = local.center + Vector3.Scale(local.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    point = matrix.MultiplyPoint3x4(point);
                    if (!any)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }
            return any;
        }
    }
}
