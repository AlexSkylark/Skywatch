using UnityEngine;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The Observatory toolbar icon. Uses GameData/Skywatch/Icons/observatory.(png|dds...) if present; otherwise a
    /// placeholder drawn in code (a ring with a dot, original art). Created once per session.
    /// </summary>
    internal static class ToolbarIcon
    {
        public const string TexturePath = "Skywatch/Icons/observatory";
        private const int Size = 38;

        private static Texture2D _texture;

        public static Texture2D Get()
        {
            if (_texture != null) return _texture;

            if (GameDatabase.Instance != null && GameDatabase.Instance.ExistsTexture(TexturePath))
                _texture = GameDatabase.Instance.GetTexture(TexturePath, false);
            if (_texture == null)
                _texture = DrawPlaceholder();
            return _texture;
        }

        private static Texture2D DrawPlaceholder()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.ARGB32, false) { name = "SkywatchObservatoryIcon" };
            var center = (Size - 1) / 2f;
            var clear = new Color(1f, 1f, 1f, 0f);
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var dx = x - center;
                    var dy = y - center;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var ring = Mathf.Clamp01(1.5f - Mathf.Abs(distance - 14f));
                    var dot = Mathf.Clamp01(5f - distance);
                    var alpha = Mathf.Max(ring, dot);
                    texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
