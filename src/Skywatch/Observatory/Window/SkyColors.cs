using System;
using System.Reflection;
using UnityEngine;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The colours of the sky strip: a body's colour in the map (the full-brightness colour of its orbit's icon, which
    /// planet packs set), and a star's own light. Read only for known bodies; colour is never the only cue.
    /// </summary>
    internal static class SkyColors
    {
        private static readonly Color Missing = new Color(0.62f, 0.64f, 0.68f);
        private static readonly Color Sunlight = new Color(1f, 0.86f, 0.3f);
        // The least luminance that still reads on the dark window.
        private const float Dimmest = 0.5f;

        private static FieldInfo _nodeColor;
        private static bool _lookedForNodeColor;

        public static Color Body(CelestialBody body)
        {
            if (body == null) return Missing;
            try
            {
                OrbitRendererData data;
                if (PSystemManager.OrbitRendererDataCache != null &&
                    PSystemManager.OrbitRendererDataCache.TryGetValue(body, out data) && data != null)
                {
                    var field = NodeColorField();
                    // Without the field, the orbit line's colour is half the brightness of the icon's.
                    var color = field != null ? (Color)field.GetValue(data) : data.orbitColor * 2f;
                    return Readable(color);
                }
                if (body.orbitDriver != null && body.orbitDriver.Renderer != null)
                    return Readable(body.orbitDriver.Renderer.nodeColor);
            }
            catch (Exception e)
            {
                Log.Exception(e, "Orbit colour of " + body.bodyName);
            }
            return Missing;
        }

        public static Color Star(CelestialBody body)
        {
            if (body == null || body.scaledBody == null) return Sunlight;
            try
            {
                // Kopernicus keeps a star's light in this component; found by name so there is no dependency on it.
                foreach (var component in body.scaledBody.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null || component.GetType().FullName != "Kopernicus.Components.LightShifter") continue;
                    Color color;
                    if (TryTinted(component, "sunLensFlareColor", out color) ||
                        TryTinted(component, "sunlightColor", out color))
                        return color;
                }
                var renderer = body.scaledBody.GetComponent<Renderer>();
                var material = renderer != null ? renderer.sharedMaterial : null;
                if (material != null && material.HasProperty("_EmitColor0"))
                {
                    var emitted = material.GetColor("_EmitColor0");
                    if (IsTinted(emitted)) return Readable(emitted);
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "Star colour of " + body.bodyName);
            }
            return Sunlight;
        }

        private static bool TryTinted(object component, string field, out Color color)
        {
            color = Sunlight;
            var info = component.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance);
            if (info == null || info.FieldType != typeof(Color)) return false;
            var value = (Color)info.GetValue(component);
            if (!IsTinted(value)) return false;
            color = Readable(value);
            return true;
        }

        // White (the default light) and black say nothing about the star.
        private static bool IsTinted(Color c)
        {
            var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return max > 0.1f && max - min > 0.05f;
        }

        private static Color Readable(Color c)
        {
            var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (!(max > 0.01f)) return Missing;
            var luminance = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            // Dark colours (deep blue above all) are lightened toward white, keeping their hue recognisable.
            if (luminance < Dimmest) c = Color.Lerp(c, Color.white, (Dimmest - luminance) / (1f - luminance));
            c.a = 1f;
            return c;
        }

        private static FieldInfo NodeColorField()
        {
            if (!_lookedForNodeColor)
            {
                _lookedForNodeColor = true;
                _nodeColor = typeof(OrbitRendererData).GetField("nodeColor", BindingFlags.NonPublic | BindingFlags.Instance);
                if (_nodeColor == null) Log.Warn("Orbit icon colour not found; using the orbit line colour.");
            }
            return _nodeColor;
        }
    }
}
