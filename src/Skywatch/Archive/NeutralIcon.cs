using KSP.UI.Screens;
using UnityEngine;

namespace Skywatch.Archive
{
    /// <summary>
    /// The picture of a body that has not been seen yet: a plain grey disc in place of the row's 3D model. A
    /// placeholder, made in code.
    /// </summary>
    internal static class NeutralIcon
    {
        public const string TextureName = "SkywatchNeutralBody";
        private const int Size = 128;
        // Shares of the thumbnail's width: the game's models fill about as much of a planet's row and of a moon's.
        private const float PlanetRadius = 0.36f;
        private const float MoonRadius = 0.17f;
        // The game draws rows from this depth in the tree on smaller.
        private const int MoonLevel = 2;
        private static readonly Color Fill = new Color(0.42f, 0.45f, 0.47f, 1f);

        private static Texture2D _planet;
        private static Texture2D _moon;

        public static void Apply(RDPlanetListItemContainer row)
        {
            if (row.planetRawImage == null) return;
            // Renderers rather than the object: a planet pack mod may set the object active again.
            if (row.planet != null)
            {
                foreach (var renderer in row.planet.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
            }
            if (row.hierarchy_level < MoonLevel)
            {
                if (_planet == null) _planet = Disc(PlanetRadius);
                row.planetRawImage.texture = _planet;
            }
            else
            {
                if (_moon == null) _moon = Disc(MoonRadius);
                row.planetRawImage.texture = _moon;
            }
        }

        /// <summary>
        /// Outside the disc every channel is zero, and edge colours are scaled by their alpha: the row's image does not
        /// blend by alpha alone, so a colour left in a transparent pixel shows.
        /// </summary>
        private static Texture2D Disc(float share)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.ARGB32, false)
            {
                name = TextureName,
                // Kept between scenes: only a static field refers to it while the R&D is closed.
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
            };
            var center = (Size - 1) / 2f;
            var radius = Size * share;
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var dx = x - center;
                    var dy = y - center;
                    var alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * Size + x] = new Color(Fill.r * alpha, Fill.g * alpha, Fill.b * alpha, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
