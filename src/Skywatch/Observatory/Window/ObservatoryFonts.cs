using System;
using System.IO;
using UnityEngine;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The window's fonts, from the mod's AssetBundle (built by tools/build-fonts.sh; licences beside it). Loaded once
    /// and kept; any that is missing stays null, and the window keeps the game's own font for it.
    /// </summary>
    internal static class ObservatoryFonts
    {
        private const string BundlePath = "GameData/Skywatch/Fonts/skywatch-fonts";

        // The window's ordinary size; without one a style takes the size the font file was imported at.
        private const int OrdinarySize = 14;

        private static bool _tried;

        /// <summary>Saira: ordinary text.</summary>
        public static Font Text { get; private set; }

        /// <summary>Saira bold: the level and the selected sector.</summary>
        public static Font Bold { get; private set; }

        /// <summary>Michroma: headings.</summary>
        public static Font Title { get; private set; }

        /// <summary>Nunito: small, dim text.</summary>
        public static Font Small { get; private set; }

        public static void Load()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                var bundle = AssetBundle.LoadFromFile(Path.Combine(KSPUtil.ApplicationRootPath, BundlePath));
                if (bundle == null)
                {
                    Log.Warn("Fonts not found at " + BundlePath + "; using the game's.");
                }
                else
                {
                    Text = bundle.LoadAsset<Font>("SairaRegular");
                    Bold = bundle.LoadAsset<Font>("SairaBold");
                    Title = bundle.LoadAsset<Font>("MichromaRegular");
                    Small = bundle.LoadAsset<Font>("NunitoRegular");
                    // The loaded fonts stay.
                    bundle.Unload(false);
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "Loading the fonts");
            }
#if DEBUG
            if (Text != null && Bold != null && Title != null && Small != null)
                Log.Info("[SELFTEST] PASS observatory-fonts-loaded");
            else
                Log.Warn("[SELFTEST] FAIL observatory-fonts-loaded: a font of the bundle is missing");
#endif
        }

        /// <summary>Gives a style one of these fonts, if it was loaded. A bold face needs no synthetic bold.</summary>
        public static void Use(GUIStyle style, Font font, int size = 0)
        {
            if (font == null) return;
            style.font = font;
            if (style.fontStyle == FontStyle.Bold) style.fontStyle = FontStyle.Normal;
            if (size > 0) style.fontSize = size;
            else if (style.fontSize == 0) style.fontSize = OrdinarySize;
        }
    }
}
