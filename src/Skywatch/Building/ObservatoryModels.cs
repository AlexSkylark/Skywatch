using System;
using System.Collections.Generic;
using Skywatch.Core.Settings;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// The building's models. Chain: the level's configured model, then the placeholder built in code (grey boxes for
    /// the buildings of an observatory, one of them with a dome). Each returned model stands on the origin of its parent,
    /// centred on it.
    /// </summary>
    internal static class ObservatoryModels
    {
        private const string ModelName = "SkywatchObservatoryModel";

        /// <summary>The layer of local scenery, for parts of the model that come without one.</summary>
        private const int SceneryLayer = 15;

        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>Null only if even the placeholder cannot be built.</summary>
        public static GameObject Create(int levelNumber, LevelSettings level, Transform parent, out string source)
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

            source = "placeholder";
            // Each level is a site of its own (anchored at its entrance), so the placeholder ignores the level's model scale.
            return TryCreate(() => Placeholder(levelNumber), parent, 1.0, "the placeholder", true);
        }

        private static GameObject TryCreate(Func<GameObject> build, Transform parent, double scale, string what,
            bool anchored = false)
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
                Place(model, parent, (float)scale, anchored);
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

        private const int TextureSize = 64;

        private static Texture2D _texture;
        private static Material[] _materials;

        // Materials: a plain grey for each kind of surface (see Materials).
        private const int Walls = 0, Towers = 1, Roofs = 2, Roads = 3, Lot = 4, Grass = 5;

        /// <summary>Height of the pads' top above the ground, where the buildings stand (the roads lie a little lower).</summary>
        private const float Floor = 0.17f;

        /// <summary>How far the grass reaches below the ground, so uneven ground does not show under it.</summary>
        private const float Skirt = 6f;

        /// <summary>The ground's extent in the model's frame (x east, z north), to find the ground's highest point.</summary>
        public const float FootprintWest = -90.6f, FootprintEast = 103f, FootprintNorth = -8f, FootprintSouth = -201.6f;

        /// <summary>Where the layouts' centre lies in the model's frame, in metres across.</summary>
        private const float ContentShift = 6.2f, ContentZ = -104.8f;

        /// <summary>The sites are drawn at their first size, then squeezed on the ground (not in height) to fit the KSC.</summary>
        private const float Squeeze = 0.66f;

        /// <summary>The buildings' height relative to their first size.</summary>
        private const float Height = 0.92f;

        /// <summary>Factor on the drawn road widths (the ground width is that times the squeeze).</summary>
        private const float RoadWiden = 1.0f;

        /// <summary>Metres of ground one repeat of the stock grass texture covers (the stock sites: about 4.4).</summary>
        private const float GrassTile = 4.4f;

        /// <summary>
        /// A site of the observatory as a zone of its own, like the KSC's real buildings: a trapezoid of grass (the way
        /// the stock buildings have theirs), a ring of roads and, inside it, boxes in plain greys standing for buildings;
        /// a road runs on from the ring to the roads of R&amp;D. Level 1 is a dome with a few small structures, level 2
        /// a few buildings, level 3 a complex; the grass is the same size for all (R&amp;D's), so the first levels stand
        /// in more empty ground. Meant to be replaced by real art; it exists so the building can be seen, clicked and told apart by
        /// level. Metres; the origin is the middle of the narrow side, x across, z toward the KSC.
        /// </summary>
        private static GameObject Placeholder(int level)
        {
            var materials = Materials();
            if (materials == null) return null;
            var root = new GameObject("SkywatchPlaceholder");
            var site = new GameObject("site").transform;
            site.SetParent(root.transform, false);
            site.localPosition = new Vector3(ContentShift, 0f, ContentZ);
            site.localScale = new Vector3(Squeeze, Height, Squeeze);
            switch (Mathf.Clamp(level, 1, 3))
            {
                case 1: SiteOne(site, materials); break;
                case 2: SiteTwo(site, materials); break;
                default: SiteThree(site, materials); break;
            }
            return root;
        }

        /// <summary>
        /// The ground of the site: a square (194 m) between R&amp;D and the Tracking Station: its west corner of the north side
        /// meets R&amp;D's south-east side and its east side runs along the Tracking Station's west side. Metres in the model's
        /// frame (x east, z north, the origin where the default spot puts it), clockwise from above.
        /// </summary>
        private static readonly Vector2[] GroundShape =
        {
            new Vector2(-90.6f, -8f), new Vector2(103f, -8f), new Vector2(103f, -201.6f), new Vector2(-90.6f, -201.6f),
        };

        /// <summary>A point of the model's frame in the frame of the (squeezed, shifted) site the layouts are drawn in.</summary>
        private static Vector2 ToSite(Vector2 p) => new Vector2((p.x - ContentShift) / Squeeze, (p.y - ContentZ) / Squeeze);

        /// <summary>
        /// The grass, the ring of roads inside it and short roads from the ring to the neighbours' roads, at the four
        /// corners where the ground meets them.
        /// </summary>
        private static void Zone(Transform t, Material[] m)
        {
            var ground = new Vector2[GroundShape.Length];
            var ring = new Vector2[GroundShape.Length];
            var centre = Vector2.zero;
            foreach (var p in GroundShape) centre += p / GroundShape.Length;
            for (var i = 0; i < ground.Length; i++)
            {
                ground[i] = ToSite(GroundShape[i]);
                ring[i] = ToSite(centre + (GroundShape[i] - centre) * 0.92f);
            }
            Slab(t, ground, 0f, -Skirt, m[Grass]);
            for (var i = 0; i < ring.Length; i++) Road(t, ring[i], ring[(i + 1) % ring.Length], 9f, m);
            // To the neighbours' asphalt: straight across to the Tracking Station's side from the east corners of the ring,
            // and to the corner that meets R&D from the north-west one.
            Link(t, ring[1], ground[1], ground[2], m);
            Link(t, ring[2], ground[1], ground[2], m);
            Road(t, ring[0], ground[0], 11f, m, false);
        }

        /// <summary>A road from a point to the nearest point of the line through two others, straight across.</summary>
        private static void Link(Transform t, Vector2 from, Vector2 a, Vector2 b, Material[] m)
        {
            var along = (b - a).normalized;
            var foot = a + along * Vector2.Dot(from - a, along);
            Road(t, from, foot, 11f, m, false);
        }

        // The same buildings in every level: one hall (39 x 21 m on the ground once squeezed, 14 m high, like R&D's), one dome
        // (about 20 m high), one mast and one dish. What changes from level to level is how many there are and how they lie.
        // The layouts were chosen on docs/art/observatory-layouts (level 1 A, level 2 B, level 3 B).
        private const float HallWidth = 52f, HallDepth = 28f, HallHeight = 14f, MastHeight = 22f, DishHeight = 16f;

        /// <summary>One hall; <paramref name="across"/> turns it a quarter so it is long in z.</summary>
        private static void Hall(Transform t, float x, float z, Material[] m, bool across = false) =>
            Block(t, x, z, across ? HallDepth : HallWidth, across ? HallWidth : HallDepth, HallHeight, m[Walls], m[Lot]);

        private static void MainDome(Transform t, float x, float z, Material[] m) =>
            Dome(t, x, z, 56f, 56f, 8f, 52f, 9f, m);

        private static void SiteOne(Transform t, Material[] m)
        {
            Zone(t, m);
            // The way in, straight to the dome.
            Road(t, new Vector2(0f, 135f), new Vector2(0f, -7f), 9f, m);
            MainDome(t, 0f, -7f, m);
            Hall(t, -85f, 45f, m);
            Hall(t, 85f, 45f, m);
            Hall(t, -85f, -60f, m);
            Hall(t, 85f, -60f, m);
            Mast(t, -45f, -60f, MastHeight, m);
            Mast(t, 45f, -60f, MastHeight, m);
        }

        /// <summary>Halls around a grass courtyard with a mast, the dome closing the back.</summary>
        private static void SiteTwo(Transform t, Material[] m)
        {
            Zone(t, m);
            // The road through the courtyard: in from the entrance, around the courtyard, on to the dome.
            Road(t, new Vector2(0f, 135f), new Vector2(0f, 53f), 9f, m);
            Road(t, new Vector2(-62f, -38f), new Vector2(62f, -38f), 6f, m);
            Road(t, new Vector2(62f, -38f), new Vector2(62f, 53f), 6f, m);
            Road(t, new Vector2(62f, 53f), new Vector2(-62f, 53f), 6f, m);
            Road(t, new Vector2(-62f, 53f), new Vector2(-62f, -38f), 6f, m);
            Road(t, new Vector2(0f, -38f), new Vector2(0f, -56f), 9f, m);
            Hall(t, -45f, 88f, m);
            Hall(t, 45f, 88f, m);
            Hall(t, -100f, 7f, m, true);
            Hall(t, 100f, 7f, m, true);
            MainDome(t, 0f, -70f, m);
            Hall(t, -95f, -85f, m);
            Hall(t, 95f, -85f, m);
            Mast(t, 0f, 7f, MastHeight, m);
        }

        /// <summary>A complex: an inner ring of road around the main dome, halls in rows, an antenna farm.</summary>
        private static void SiteThree(Transform t, Material[] m)
        {
            Zone(t, m);
            Road(t, new Vector2(0f, 135f), new Vector2(0f, 37f), 9f, m);
            Road(t, new Vector2(-52f, -67f), new Vector2(52f, -67f), 6f, m);
            Road(t, new Vector2(52f, -67f), new Vector2(52f, 37f), 6f, m);
            Road(t, new Vector2(52f, 37f), new Vector2(-52f, 37f), 6f, m);
            Road(t, new Vector2(-52f, 37f), new Vector2(-52f, -67f), 6f, m);
            Road(t, new Vector2(-110f, -82f), new Vector2(110f, -82f), 6f, m);
            Road(t, new Vector2(0f, -67f), new Vector2(0f, -82f), 9f, m);
            MainDome(t, 0f, -15f, m);
            Hall(t, -60f, 105f, m);
            Hall(t, 60f, 105f, m);
            Hall(t, -100f, 66f, m);
            Hall(t, 100f, 66f, m);
            Hall(t, -105f, -20f, m, true);
            Hall(t, 105f, -20f, m, true);
            Hall(t, -90f, -104f, m);
            Hall(t, 0f, -104f, m);
            Hall(t, 90f, -104f, m);
            Dish(t, -45f, -95f, DishHeight, 16f, m);
            Dish(t, 45f, -95f, DishHeight, 16f, m);
            Mast(t, -120f, 60f, MastHeight, m);
            Mast(t, 120f, 60f, MastHeight, m);
        }

        /// <summary>A box standing on a pad, centred at (x, z), with a collider (the model's parts to click on).</summary>
        private static void Block(Transform parent, float x, float z, float width, float depth, float height, Material material,
            Material pad)
        {
            // The pad the building stands on, a little wider than it.
            Shape(PrimitiveType.Cube, parent, new Vector3(x, Floor / 2f, z), new Vector3(width + 6f, Floor, depth + 6f), pad);
            Shape(PrimitiveType.Cube, parent, new Vector3(x, Floor + height / 2f, z), new Vector3(width, height, depth), material,
                true);
        }

        /// <summary>
        /// A box with a flattened dome on top: <paramref name="dome"/> wide and <paramref name="domeHeight"/> high above the
        /// box (the dome's lower half sits inside the box).
        /// </summary>
        private static void Dome(Transform parent, float x, float z, float width, float depth, float height, float dome,
            float domeHeight, Material[] m)
        {
            Block(parent, x, z, width, depth, height, m[Walls], m[Lot]);
            Shape(PrimitiveType.Sphere, parent, new Vector3(x, Floor + height, z), new Vector3(dome, 2f * domeHeight, dome),
                m[Towers]);
        }

        /// <summary>A thin mast on the grass.</summary>
        private static void Mast(Transform parent, float x, float z, float height, Material[] m)
        {
            // Cylinder primitives are 2 units high.
            Shape(PrimitiveType.Cylinder, parent, new Vector3(x, height / 2f, z), new Vector3(0.8f, height / 2f, 0.8f),
                m[Towers]);
        }

        /// <summary>A satellite dish: a pedestal with a tilted flat dome on top, <paramref name="height"/> high in all.</summary>
        private static void Dish(Transform parent, float x, float z, float height, float diameter, Material[] m)
        {
            var thickness = diameter * 0.3f;
            var pedestal = height - thickness;
            Shape(PrimitiveType.Cylinder, parent, new Vector3(x, pedestal / 2f, z), new Vector3(2.4f, pedestal / 2f, 2.4f), m[Walls]);
            var dish = Shape(PrimitiveType.Sphere, parent, new Vector3(x, pedestal + thickness / 2f, z),
                new Vector3(diameter, thickness, diameter), m[Roofs]);
            dish.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
        }

        /// <summary>A strip of road between two points, on the grass.</summary>
        private static void Road(Transform parent, Vector2 from, Vector2 to, float width, Material[] m, bool roundEnds = true)
        {
            // Widths are as drawn at the first size; scaled so the roads are about as wide as the KSC's.
            width *= RoadWiden / Squeeze;
            var delta = to - from;
            var length = delta.magnitude;
            if (length < 0.1f) return;
            var middle = (from + to) / 2f;
            var thickness = Floor - 0.03f;
            var shape = Shape(PrimitiveType.Cube, parent, new Vector3(middle.x, thickness / 2f, middle.y),
                new Vector3(width, thickness, length), m[Roads]);
            shape.transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 0f);
            // Round ends, so roads meeting at an angle make one surface (the roads are plain, with no edges to show seams).
            if (!roundEnds) return;
            foreach (var end in new[] { from, to })
                Shape(PrimitiveType.Cylinder, parent, new Vector3(end.x, thickness / 2f, end.y),
                    new Vector3(width, thickness / 2f, width), m[Roads]);
        }

        /// <summary>
        /// The grass: a slab with the outline of <paramref name="outline"/> (four points, clockwise seen from above) from
        /// <paramref name="bottom"/> to <paramref name="top"/>. The stock ground material draws the grass from the first
        /// UVs (tiled every few metres) and the roads and tarmac of a building from a mask in the second; every point of
        /// the second UVs sits on a part of the mask that holds only grass.
        /// </summary>
        private static void Slab(Transform parent, Vector2[] outline, float top, float bottom, Material material)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var maskUvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (var p in outline)
            {
                vertices.Add(new Vector3(p.x, top, p.y));
                uvs.Add(p / GrassTile);
                maskUvs.Add(new Vector2(0.02f, 0.02f));
            }
            var n = outline.Length;
            foreach (var p in outline)
            {
                vertices.Add(new Vector3(p.x, bottom, p.y));
                uvs.Add(p / GrassTile);
                maskUvs.Add(new Vector2(0.02f, 0.02f));
            }
            // The top is a fan from the middle (the shapes are not convex, but every corner is seen from there).
            var middle = Vector2.zero;
            foreach (var p in outline) middle += p / n;
            vertices.Add(new Vector3(middle.x, top, middle.y));
            uvs.Add(middle / GrassTile);
            maskUvs.Add(new Vector2(0.02f, 0.02f));
            for (var i = 0; i < n; i++) triangles.AddRange(new[] { 2 * n, i, (i + 1) % n });
            for (var i = 0; i < n; i++)
            {
                var j = (i + 1) % n;
                // Sides face outward: with the outline clockwise from above, top i, top j, bottom j winds clockwise
                // seen from outside.
                triangles.AddRange(new[] { i, j, n + j, i, n + j, n + i });
            }
            var mesh = new Mesh { name = "SkywatchPlaceholderGrass" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, maskUvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var slab = new GameObject("SkywatchPlaceholderGrass") { layer = SceneryLayer };
            slab.transform.SetParent(parent, false);
            slab.AddComponent<MeshFilter>().sharedMesh = mesh;
            slab.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Opaque greys sharing one texture (a flat grey with a darker edge, so the boxes read as blocks).</summary>
        private static Material[] Materials()
        {
            if (_materials != null && _materials[0] != null && _texture != null) return _materials;
            var shader = Shader.Find("KSP/Diffuse");
            if (shader == null) return null;

            _texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGB24, true)
            {
                name = "SkywatchPlaceholder",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
            };
            var pixels = new Color32[TextureSize * TextureSize];
            for (var y = 0; y < TextureSize; y++)
            {
                for (var x = 0; x < TextureSize; x++)
                {
                    var edge = x < 2 || y < 2 || x >= TextureSize - 2 || y >= TextureSize - 2;
                    var grey = (byte)(edge ? 150 : 190);
                    pixels[y * TextureSize + x] = new Color32(grey, grey, grey, 255);
                }
            }
            _texture.SetPixels32(pixels);
            _texture.Apply(true, true);

            var tints = new[] { 0.62f, 0.5f, 0.74f, 0.7f, 0.55f };
            var materials = new Material[tints.Length + 1];
            for (var i = 0; i < tints.Length; i++)
            {
                materials[i] = new Material(shader)
                {
                    name = "SkywatchPlaceholder" + i,
                    mainTexture = _texture,
                    color = new Color(tints[i], tints[i], tints[i]),
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
            // The roads are one flat grey, with no darker edge, so the strips read as one road.
            materials[Roads] = new Material(shader)
            {
                name = "SkywatchPlaceholderRoad",
                color = new Color(1f, 1f, 1f),
                hideFlags = HideFlags.HideAndDontSave,
            };
            materials[Grass] = GrassMaterial() ?? new Material(shader)
            {
                name = "SkywatchPlaceholderGrass",
                color = new Color(0.36f, 0.47f, 0.2f),
                hideFlags = HideFlags.HideAndDontSave,
            };
            _materials = materials;
            return _materials;
        }

        /// <summary>The material of a stock building's ground (the grass of the KSC), so ours looks the same; null if none.</summary>
        private static Material GrassMaterial()
        {
            if (PSystemSetup.Instance == null) return null;
            foreach (var facility in PSystemSetup.Instance.SpaceCenterFacilities)
            {
                if (facility == null || facility.facilityTransform == null) continue;
                foreach (var renderer in facility.facilityTransform.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var material = renderer.sharedMaterial;
                    if (material == null || material.shader == null) continue;
                    if (renderer.name.IndexOf("ground", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        material.shader.name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0)
                        return material;
                }
            }
            return null;
        }

        private static GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material,
            bool collider = false)
        {
            var shape = GameObject.CreatePrimitive(type);
            if (!collider) UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.layer = SceneryLayer;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<MeshRenderer>().sharedMaterial = material;
            return shape;
        }

        /// <summary>Parents the model, scales it, stands it on the parent's origin and makes sure it can be hit.</summary>
        private static void Place(GameObject model, Transform parent, float scale, bool anchored)
        {
            model.name = ModelName;
            var transform = model.transform;
            transform.SetParent(parent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = transform.localScale * scale;
            model.SetActive(true);

            // An anchored model keeps its own origin (the placeholder's entrance, on the ground).
            if (!anchored)
            {
                if (!TryBounds(model, parent, out var bounds))
                    throw new InvalidOperationException("the model has nothing to draw");
                transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            }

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
    }
}
