using TMPro;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The game's funds icon for the window's own (IMGUI) text, taken from the sprite asset the funds tag of TextMeshPro
    /// names. Found as the tag's parser finds it: registered by text already parsed, else loaded by name. When it cannot
    /// be found the callers draw <see cref="ObservatoryText.FundsMark"/> itself, so a missing asset never shows a box.
    /// </summary>
    internal static class FundsIcon
    {
        private const string AssetName = "CurrencySpriteAsset";
        private const string SpriteName = "Funds";

        private const float RetrySeconds = 5f;

        private static float _nextTry;
        private static bool _looked;
        private static Texture _sheet;
        private static Rect _uv;
        private static float _aspect;
        private static string _problem;

        /// <summary>Why the icon was not found; null when it was or has not been looked for.</summary>
        public static string Problem => _problem;

        /// <summary>Width over height of the icon.</summary>
        public static float Aspect => TryGet() ? _aspect : 0f;

        /// <summary>The atlas and the sprite's rectangle in it as texture coordinates.</summary>
        public static bool TryGet(out Texture sheet, out Rect uv)
        {
            var found = TryGet();
            sheet = _sheet;
            uv = _uv;
            return found;
        }

        public static bool TryGet()
        {
            if (_looked) return _sheet != null;
            // The window asks every frame: a missing asset is looked for again only now and then.
            if (Time.realtimeSinceStartup < _nextTry) return false;
            TMP_SpriteAsset asset;
            if (!MaterialReferenceManager.TryGetSpriteAsset(TMP_TextUtilities.GetSimpleHashCode(AssetName), out asset) ||
                asset == null)
                asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + AssetName);
            if (asset == null)
            {
                _nextTry = Time.realtimeSinceStartup + RetrySeconds;
                _problem = "no sprite asset " + AssetName;
                return false;
            }

            _looked = true;
            var index = asset.GetSpriteIndexFromName(SpriteName);
            var sheet = asset.spriteSheet;
            if (index < 0 || asset.spriteInfoList == null || index >= asset.spriteInfoList.Count || sheet == null)
            {
                _problem = "no sprite named " + SpriteName + " in " + AssetName;
                return false;
            }

            var sprite = asset.spriteInfoList[index];
            if (sprite.width <= 0f || sprite.height <= 0f || sheet.width <= 0 || sheet.height <= 0)
            {
                _problem = "the " + SpriteName + " sprite has an empty rectangle";
                return false;
            }

            _sheet = sheet;
            _uv = new Rect(sprite.x / sheet.width, sprite.y / sheet.height, sprite.width / sheet.width,
                sprite.height / sheet.height);
            _aspect = sprite.width / sprite.height;
            _problem = null;
            return true;
        }
    }
}
