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

        /// <summary>Placeholder: the toolbar icon on a plate whose shade follows the button's state.</summary>
        private static ButtonSpritesMgr.ButtonSprites Sprites()
        {
            if (_sprites != null) return _sprites;
            _sprites = new ButtonSpritesMgr.ButtonSprites
            {
                // Normal, hover, active, disabled.
                Sprites = new[] { Sprite(0.20f, 0.8f), Sprite(0.32f, 1f), Sprite(0.45f, 1f), Sprite(0.12f, 0.4f) },
            };
            return _sprites;
        }

        private static Sprite Sprite(float plate, float ink)
        {
            var icon = ToolbarIcon.Get();
            var size = icon.width;
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            // The icon from the game's database may not be readable, so the ring is drawn again.
            var center = (size - 1) / 2f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x - center;
                    var dy = y - center;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy) / center;
                    var mark = Mathf.Max(Mathf.Clamp01(1.5f - Mathf.Abs(distance - 0.7f) * center),
                        Mathf.Clamp01((0.25f - distance) * center));
                    var shade = Mathf.Lerp(plate, ink, mark);
                    texture.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }
            texture.Apply();
            return UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
