using System;
using System.Collections.Generic;
using System.Text;
using Skywatch.Core.Settings;
using Upgradeables;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// The building's models. Chain: the level's configured model, then the dome of the stock R&amp;D building at its
    /// top level (the placeholder), then a primitive built in code. Each returned model stands on the origin of its
    /// parent, centred on it.
    /// </summary>
    internal static class ObservatoryModels
    {
        private const string DomeFacility = "ResearchAndDevelopment";
        private const string DomeName = "Observatory";
        private const string ModelName = "SkywatchObservatoryModel";

        /// <summary>The layer of local scenery, for parts of the model that come without one.</summary>
        private const int SceneryLayer = 15;

        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>Null only if even the primitive cannot be built.</summary>
        public static GameObject Create(LevelSettings level, Transform parent, out string source)
        {
            if (level.Model != LevelSettings.PlaceholderModel)
            {
                var custom = TryCreate(() => FromGameData(level.Model), parent, level.ModelScale, "model " + level.Model);
                if (custom != null)
                {
                    source = level.Model;
                    return custom;
                }
            }

            var dome = TryCreate(FromDome, parent, level.ModelScale, "the R&D dome");
            if (dome != null)
            {
                source = "R&D dome";
                return dome;
            }

            source = "primitive";
            return TryCreate(Primitive, parent, level.ModelScale, "the primitive");
        }

        private static GameObject TryCreate(Func<GameObject> build, Transform parent, double scale, string what)
        {
            GameObject model = null;
            try
            {
                model = build();
                if (model == null)
                {
                    ReportOnce($"Observatory building: {what} is not available.");
                    return null;
                }
                Place(model, parent, (float)scale);
                return model;
            }
            catch (Exception e)
            {
                ReportOnce($"Observatory building: {what} failed: {e.Message}");
                if (model != null) UnityEngine.Object.Destroy(model);
                return null;
            }
        }

        private static void ReportOnce(string message)
        {
            if (Reported.Add(message)) Log.Info(message);
        }

        private static GameObject FromGameData(string url)
        {
            if (GameDatabase.Instance == null) return null;
            var model = GameDatabase.Instance.GetModel(url);
            if (model == null) return null;
            model.SetActive(true);
            return model;
        }

        private static GameObject FromDome()
        {
            var facility = PSystemSetup.Instance != null
                ? PSystemSetup.Instance.GetSpaceCenterFacility(DomeFacility)
                : null;
            if (facility == null || facility.facilityTransform == null) return null;
            var upgradeable = facility.facilityTransform.GetComponentInParent<UpgradeableFacility>();
            if (upgradeable == null) upgradeable = facility.facilityTransform.GetComponentInChildren<UpgradeableFacility>(true);
            if (upgradeable == null || upgradeable.UpgradeLevels == null || upgradeable.UpgradeLevels.Length == 0)
                return null;

            var prefab = upgradeable.UpgradeLevels[upgradeable.UpgradeLevels.Length - 1].facilityPrefab;
            if (prefab == null) return null;
            var dome = FindChild(prefab.transform, DomeName);
            if (dome == null)
            {
                Log.Debug("Observatory building: no dome in the R&D prefab: " + Describe(prefab.transform));
                return null;
            }

            // Cloned under an inactive holder so no component of the copy wakes up (a destructible would register
            // itself in the save).
            var holder = new GameObject("SkywatchDomeHolder");
            holder.SetActive(false);
            try
            {
                var clone = UnityEngine.Object.Instantiate(dome.gameObject, holder.transform, false);
                Strip(clone);
                clone.transform.SetParent(null, false);
                return clone;
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }
        }

        private static Transform FindChild(Transform root, string name)
        {
            var direct = root.Find(name);
            if (direct != null) return direct;
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name) return child;
            }
            return null;
        }

        /// <summary>Removes everything that makes the dome part of the R&amp;D building.</summary>
        private static void Strip(GameObject clone)
        {
            foreach (var destructible in clone.GetComponentsInChildren<DestructibleBuilding>(true))
            {
                if (destructible.CollapsibleObjects == null) continue;
                foreach (var collapsible in destructible.CollapsibleObjects)
                {
                    // The ruins shown after a collapse.
                    if (collapsible != null && collapsible.replacementObject != null)
                        collapsible.replacementObject.SetActive(false);
                }
            }
            foreach (var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                Log.Debug($"Observatory building: removed {behaviour.GetType().Name} from {behaviour.name}.");
                UnityEngine.Object.DestroyImmediate(behaviour);
            }
            // A tagged collider makes a vessel on it count as landed at the building the tag names.
            foreach (var transform in clone.GetComponentsInChildren<Transform>(true))
                transform.gameObject.tag = "Untagged";
            clone.SetActive(true);
        }

        private static GameObject Primitive()
        {
            var shader = Shader.Find("KSP/Diffuse");
            if (shader == null) return null;
            var material = new Material(shader) { color = new Color(0.55f, 0.55f, 0.55f) };

            var root = new GameObject("SkywatchPrimitive");
            // Cylinder primitives are 2 units high and 1 across.
            Shape(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 4f, 0f), new Vector3(12f, 4f, 12f), material);
            Shape(PrimitiveType.Sphere, root.transform, new Vector3(0f, 8f, 0f), new Vector3(12f, 12f, 12f), material);
            return root;
        }

        private static void Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var shape = GameObject.CreatePrimitive(type);
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.layer = SceneryLayer;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Parents the model, scales it, stands it on the parent's origin and makes sure it can be hit.</summary>
        private static void Place(GameObject model, Transform parent, float scale)
        {
            model.name = ModelName;
            var transform = model.transform;
            transform.SetParent(parent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = transform.localScale * scale;
            model.SetActive(true);

            if (!TryBounds(model, parent, out var bounds))
                throw new InvalidOperationException("the model has nothing to draw");
            transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);

            if (model.GetComponentInChildren<Collider>() == null) AddCollider(model, parent);
        }

        private static void AddCollider(GameObject model, Transform parent)
        {
            if (!TryBounds(model, parent, out var bounds)) return;
            var holder = new GameObject("SkywatchObservatoryCollider") { layer = SceneryLayer };
            holder.transform.SetParent(parent, false);
            var box = holder.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            holder.transform.SetParent(model.transform, true);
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

        private static string Describe(Transform root)
        {
            var text = new StringBuilder();
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.parent == root) text.Append(child.name).Append("; ");
            }
            return text.ToString();
        }
    }
}
