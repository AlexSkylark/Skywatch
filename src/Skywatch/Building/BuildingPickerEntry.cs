using System;
using System.Collections.Generic;
using KSP.UI;
using KSP.UI.Screens.SpaceCenter;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// Appends the Observatory to the stock building list. The list finds buildings by name and is built about a
    /// second after the Space Center loads, so the entry has to be in place before that.
    /// </summary>
    internal static class BuildingPickerEntry
    {
        private static ButtonSpritesMgr.ButtonSprites _sprites;

        public static void Add()
        {
            try
            {
                var picker = UnityEngine.Object.FindObjectOfType<BuildingPicker>();
                if (picker == null || picker.faciltyInfos == null)
                {
                    Log.Warn("Observatory building: no building list to add to.");
                    return;
                }
                var entries = new List<BuildingPicker.FacilityUIInfo>(picker.faciltyInfos);
                if (entries.Exists(e => e != null && e.name == ObservatoryBuilding.FacilityName)) return;
                entries.Add(new BuildingPicker.FacilityUIInfo
                {
                    name = ObservatoryBuilding.FacilityName,
                    spriteSet = Sprites(),
                });
                picker.faciltyInfos = entries.ToArray();
            }
            catch (Exception e)
            {
                Log.Exception(e, "BuildingPickerEntry.Add");
            }
        }

        /// <summary>Placeholder: the toolbar ring on a plate drawn like the stock building buttons.</summary>
        private static ButtonSpritesMgr.ButtonSprites Sprites()
        {
            if (_sprites != null) return _sprites;
            _sprites = new ButtonSpritesMgr.ButtonSprites
            {
                // Normal, hover, active, disabled.
                Sprites = new[] { Sprite(1f, 0f), Sprite(1.18f, 0f), Sprite(1.3f, 0.12f), Sprite(0.6f, 0f, 0.55f) },
            };
            return _sprites;
        }

        private const int PlateSize = 48;
        private const float Corner = 3.5f;

        /// <summary>Empty margin around the plate, like the stock sprites'.</summary>
        private const float Inset = 4.5f;

        /// <summary>
        /// The stock buttons' look: a steel-blue plate that darkens toward the bottom, a lighter edge on top and a
        /// darker one below, rounded corners and a dark mark. <paramref name="light"/> scales the plate,
        /// <paramref name="glow"/> adds blue, <paramref name="fade"/> dims the whole button.
        /// </summary>
        private static Sprite Sprite(float light, float glow, float fade = 1f)
        {
            var size = PlateSize;
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            var center = (size - 1) / 2f;
            var top = new Color(0.40f, 0.46f, 0.55f);
            var bottom = new Color(0.17f, 0.21f, 0.32f);
            var ink = new Color(0.12f, 0.14f, 0.17f);
            var half = size / 2f - Inset;
            for (var y = 0; y < size; y++)
            {
                // y = 0 is the bottom row of the texture.
                var v = Mathf.Clamp01((y - Inset) / (size - 1f - 2f * Inset)); // 1 at the top of the plate
                for (var x = 0; x < size; x++)
                {
                    // Distance inside a rounded square: negative inside.
                    var qx = Mathf.Abs(x - center) - (half - Corner);
                    var qy = Mathf.Abs(y - center) - (half - Corner);
                    var outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    var distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - Corner;
                    var alpha = Mathf.Clamp01(0.5f - distance);
                    if (alpha <= 0f)
                    {
                        texture.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                        continue;
                    }
                    var colour = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.65f, v)));
                    colour = new Color(colour.r * light, colour.g * light, colour.b * light + glow);
                    // A thin edge: lighter on top, darker at the bottom.
                    var edge = -distance;
                    if (edge < 1.2f) colour = Color.Lerp(colour, v > 0.5f ? new Color(0.62f, 0.68f, 0.76f) : new Color(0.08f, 0.1f, 0.16f), 0.6f);
                    var dx = x - center;
                    var dy = y - center;
                    var radius = Mathf.Sqrt(dx * dx + dy * dy) / (center - Inset);
                    var mark = Mathf.Max(Mathf.Clamp01(2.2f - Mathf.Abs(radius - 0.62f) * (center - Inset)),
                        Mathf.Clamp01((0.2f - radius) * (center - Inset)));
                    colour = Color.Lerp(colour, ink, mark);
                    colour = Color.Lerp(new Color(0.2f, 0.2f, 0.22f), colour, fade);
                    texture.SetPixel(x, y, new Color(colour.r, colour.g, colour.b, alpha));
                }
            }
            texture.Apply();
            return UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
