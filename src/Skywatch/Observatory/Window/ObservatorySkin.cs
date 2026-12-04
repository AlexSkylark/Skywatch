using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Sectors;
using UnityEngine;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The Observatory window's own dark blue-green skin, built in code from a copy of the game's skin (which keeps its font):
    /// rounded 9-slice textures, a black 1 px border, and only the window and its bars slightly transparent. Owned by the
    /// window: every texture and the skin are destroyed with it. Also holds the shapes, textures and colours of the sky
    /// band and the colours of the discovery states.
    /// </summary>
    internal sealed class ObservatorySkin
    {
        // The only translucent surfaces: the window, and less so its title and footer bars, which are darker.
        private static readonly Color32 WindowFill = new Color32(29, 37, 42, 224);
        private static readonly Color32 BarFill = new Color32(19, 25, 29, 247);
        private static readonly Color32 Black = new Color32(11, 16, 19, 255);
        private static readonly Color32 BoxFill = new Color32(38, 49, 55, 255);
        private static readonly Color32 BoxLine = new Color32(60, 77, 84, 255);
        private static readonly Color32 ButtonFill = new Color32(35, 46, 52, 255);
        private static readonly Color32 HoverFill = new Color32(52, 69, 76, 255);
        private static readonly Color32 ActiveFill = new Color32(68, 89, 97, 255);
        private static readonly Color32 Accent = new Color32(139, 190, 192, 255);
        private static readonly Color32 DisabledFill = new Color32(31, 40, 45, 255);
        // Buttons are outlines on the window, as flat as the rest.
        private static readonly Color32 ButtonLine = new Color32(90, 119, 126, 255);
        private static readonly Color32 DisabledLine = new Color32(55, 69, 75, 255);
        private static readonly Color32 RowHover = new Color32(39, 51, 57, 255);
        private static readonly Color32 RowPicked = new Color32(52, 72, 80, 255);
        // The selected cell stays dark under its light outline, so the marks keep their contrast.
        private static readonly Color32 SelectedCellFill = new Color32(52, 69, 76, 255);

        public static readonly Color Text = new Color32(234, 240, 236, 255);
        public static readonly Color SecondaryText = new Color32(143, 164, 168, 255);

        // Discovery states: always shown together with their word.
        private static readonly Color ResolvedText = new Color32(240, 180, 70, 255);
        private static readonly Color SurveyedText = new Color32(105, 170, 255, 255);
        private static readonly Color CharacterizedText = new Color32(110, 205, 125, 255);

        // The sky band.
        private static readonly Color SkyTop = new Color32(12, 21, 28, 255);
        private static readonly Color SkyBottom = new Color32(21, 35, 43, 255);
        private static readonly Color StarLight = new Color32(210, 230, 232, 255);
        private static readonly Color EclipticLine = new Color32(94, 130, 140, 255);
        private static readonly Color DividerLine = new Color32(40, 61, 70, 255);
        public static readonly Color OppositionLine = new Color(0.65f, 0.78f, 0.8f, 0.65f);
        public static readonly Color SelectedFill = new Color(0.5f, 0.82f, 0.85f, 0.13f);
        public static readonly Color SelectedBorder = new Color32(110, 176, 184, 255);
        public static readonly Color Separator = new Color32(56, 71, 78, 255);
        public static readonly Color Activity = new Color32(139, 204, 214, 255);
        public static readonly Color Warning = new Color32(215, 125, 110, 255);
        public static readonly Color StarSectorTint = new Color(1f, 0.62f, 0.2f, 0.09f);
        public static readonly Color ClosedShade = new Color(0.13f, 0.17f, 0.19f, 0.75f);
        public static readonly Color ClosedContent = new Color(1f, 1f, 1f, 0.35f);

        private const int DashPeriod = 8;
        private const int GlowSize = 64;
        private const int StarCount = 380;

        private Texture2D _sky;

        private const int TextureSize = 18;
        private const int Radius = 6;
        // The window itself is rounder than what is inside it.
        private const int WindowRadius = 14;
        private const int TitleBar = (int)ObservatoryWindow.TitleHeight;
        private const int FooterBar = (int)ObservatoryWindow.FooterHeight;
        private const int ShapeSize = 32;

        private readonly Dictionary<int, Texture2D> _ellipses = new Dictionary<int, Texture2D>();
        private readonly List<Texture2D> _textures = new List<Texture2D>();

        public ObservatorySkin(GUISkin game)
        {
            Skin = Object.Instantiate(game);
            Skin.name = "SkywatchObservatory";
            Skin.hideFlags = HideFlags.HideAndDontSave;

            var window = WindowFrame();
            Skin.window = Style(Skin.window, window, window, window, window, Text);
            // The bars are never stretched.
            Skin.window.border = new RectOffset(WindowRadius + 1, WindowRadius + 1, TitleBar, FooterBar);
            Skin.window.padding = new RectOffset(10, 10, 26, 10);
            // The title sits in the middle of its bar.
            Skin.window.contentOffset = new Vector2(0f, -23f);
            Skin.window.alignment = TextAnchor.UpperCenter;
            Skin.window.fontStyle = FontStyle.Bold;

            var box = Rounded(BoxFill, BoxLine);
            Skin.box = Style(Skin.box, box, box, box, box, Text);
            Skin.box.padding = new RectOffset(8, 8, 4, 4);

            var normal = Rounded(ButtonFill, ButtonLine);
            var hover = Rounded(HoverFill, ButtonLine);
            var active = Rounded(ActiveFill, ButtonLine);
            var selected = Rounded(ActiveFill, Accent);
            Skin.button = Style(Skin.button, normal, hover, active, selected, Text);
            Skin.button.padding = new RectOffset(8, 8, 4, 4);
            Skin.toggle = Style(Skin.button, normal, hover, active, selected, Text);

            var disabled = Rounded(DisabledFill, DisabledLine);
            Disabled = Style(Skin.button, disabled, disabled, disabled, disabled, SecondaryText);

            Skin.label = TextStyle(Skin.label, Text);
            Secondary = TextStyle(Skin.label, SecondaryText);
            Secondary.wordWrap = true;
            Secondary.stretchWidth = true;

            var none = new GUIStyle();
            Skin.scrollView = new GUIStyle(none) { name = Skin.scrollView.name };
            Scrollbar(Skin.verticalScrollbar, Rounded(BoxFill, Black));
            Scrollbar(Skin.verticalScrollbarThumb, Rounded(HoverFill, Black));
            Scrollbar(Skin.horizontalScrollbar, Rounded(BoxFill, Black));
            Scrollbar(Skin.horizontalScrollbarThumb, Rounded(HoverFill, Black));
            Blank(Skin.verticalScrollbarUpButton);
            Blank(Skin.verticalScrollbarDownButton);
            Blank(Skin.horizontalScrollbarLeftButton);
            Blank(Skin.horizontalScrollbarRightButton);

            Tooltip = Style(Skin.box, Rounded(ButtonFill, Accent), null, null, null, Text);
            Tooltip.wordWrap = true;
            Tooltip.alignment = TextAnchor.UpperLeft;
            Tooltip.padding = new RectOffset(8, 8, 5, 5);

            var cellHover = Rounded(ButtonFill, BoxLine);
            Cell = Style(Skin.box, box, cellHover, cellHover, box, Text);
            Cell.padding = new RectOffset(0, 0, 0, 0);
            Cell.margin = new RectOffset(0, 0, 0, 0);
            var chosen = Rounded(SelectedCellFill, Accent);
            CellSelected = Style(Cell, chosen, chosen, chosen, chosen, Text);

            // A catalog row has no box of its own: only the selected one is highlighted.
            var hovered = Rounded(RowHover, RowHover);
            Row = new GUIStyle { border = new RectOffset(Radius + 1, Radius + 1, Radius + 1, Radius + 1) };
            Row.hover.background = hovered;
            Row.active.background = hovered;
            var picked = Rounded(RowPicked, RowPicked);
            RowSelected = Style(Row, picked, picked, picked, picked, Text);

            Disc = Shape("disc", d => Mathf.Clamp01(15f - d));
            Ring = Shape("ring", d => Mathf.Clamp01(1.8f - Mathf.Abs(d - 12.5f)));
            Halo = DashedRing();
            // A thicker stroke, so a hollow moon still reads at a few pixels.
            SmallRing = Shape("small ring", d => Mathf.Clamp01(3.2f - Mathf.Abs(d - 11.5f)));
            Pixel = Solid();
            // After the styles are made: each carries its own font from the game's skin.
            ObservatoryFonts.Load();
            Skin.font = ObservatoryFonts.Text != null ? ObservatoryFonts.Text : Skin.font;
            foreach (var style in new[]
                     {
                         Skin.button, Skin.toggle, Skin.box, Skin.label, Disabled, Secondary, Tooltip, Cell, CellSelected,
                         Row, RowSelected,
                     })
            {
                ObservatoryFonts.Use(style, ObservatoryFonts.Text);
            }
            ObservatoryFonts.Use(Skin.window, ObservatoryFonts.Title, 17);
            Glow = SoftGlow();
            Dashes = VerticalDashes();
        }

        public GUISkin Skin { get; }

        /// <summary>A button that cannot be used: opaque and grey (never the translucent disabled look).</summary>
        public GUIStyle Disabled { get; }

        public GUIStyle Secondary { get; }
        public GUIStyle Tooltip { get; }
        public GUIStyle Cell { get; }
        public GUIStyle CellSelected { get; }
        public GUIStyle Row { get; }
        public GUIStyle RowSelected { get; }

        public Texture2D Disc { get; }
        public Texture2D Ring { get; }
        public Texture2D Halo { get; }
        public Texture2D SmallRing { get; }
        public Texture2D Pixel { get; }

        /// <summary>A soft round light, drawn around a star.</summary>
        public Texture2D Glow { get; }

        /// <summary>One dash and one gap, repeating downwards.</summary>
        public Texture2D Dashes { get; }

        public static int DashLength => DashPeriod;

        public static Color StateColor(DiscoveryState state)
        {
            switch (state)
            {
                case DiscoveryState.Resolved: return ResolvedText;
                case DiscoveryState.Surveyed: return SurveyedText;
                case DiscoveryState.Characterized: return CharacterizedText;
                default: return SecondaryText;
            }
        }

        /// <summary>
        /// The night sky of the band at one size in screen pixels: gradient, the fixed starfield, the ecliptic and the
        /// sector dividers. Generated again only when the size changes (window width or UI scale).
        /// </summary>
        public Texture2D SkyBand(int width, int height, float scale, float eclipticY)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            if (_sky != null && _sky.width == width && _sky.height == height) return _sky;
            if (_sky != null)
            {
                _textures.Remove(_sky);
                Object.Destroy(_sky);
            }

            _sky = NewTexture("sky", width, height);
            _sky.filterMode = FilterMode.Point;
            var pixels = new Color32[width * height];
            // Rows are stored bottom first; "top" counts from the top of the band.
            for (var top = 0; top < height; top++)
            {
                Color32 color = Color.Lerp(SkyTop, SkyBottom, height > 1 ? top / (height - 1f) : 0f);
                for (var x = 0; x < width; x++) pixels[(height - 1 - top) * width + x] = color;
            }

            var unit = Mathf.Max(1, Mathf.RoundToInt(scale));
            foreach (var star in Starfield.Generate(StarCount))
            {
                var size = Mathf.Max(1, Mathf.RoundToInt(star.Size * scale));
                Blend(pixels, width, height, (int)(star.X * (width - size)), (int)(star.Y * (height - size)), size, size,
                    StarLight, (float)star.Alpha);
            }
            for (var sector = 1; sector < SectorGrid.Count; sector++)
                Blend(pixels, width, height, width * sector / SectorGrid.Count, 0, unit, height, DividerLine, 1f);
            var line = Mathf.RoundToInt(eclipticY * scale);
            var dash = Mathf.Max(1, Mathf.RoundToInt(2f * scale));
            for (var x = 0; x < width; x += dash * 3)
                Blend(pixels, width, height, x, line, dash, unit, EclipticLine, 0.8f);

            _sky.SetPixels32(pixels);
            _sky.Apply(false, true);
            return _sky;
        }

        private static void Blend(Color32[] pixels, int width, int height, int left, int top, int w, int h, Color color,
            float alpha)
        {
            for (var y = Mathf.Max(0, top); y < Mathf.Min(height, top + h); y++)
            {
                for (var x = Mathf.Max(0, left); x < Mathf.Min(width, left + w); x++)
                {
                    var i = (height - 1 - y) * width + x;
                    pixels[i] = Color.Lerp(pixels[i], color, alpha);
                }
            }
        }

        /// <summary>
        /// A thin ellipse of exactly this many screen pixels, so the line is not stretched; made once for each size.
        /// </summary>
        public Texture2D Ellipse(int width, int height)
        {
            var key = width << 16 | height;
            if (_ellipses.TryGetValue(key, out var texture) && texture != null) return texture;
            texture = NewTexture("ellipse", width, height);
            var pixels = new Color32[width * height];
            var a = width / 2f - 1f;
            var b = height / 2f - 1f;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var dx = x + 0.5f - width / 2f;
                    var dy = y + 0.5f - height / 2f;
                    var f = Mathf.Sqrt(dx * dx / (a * a) + dy * dy / (b * b));
                    // Distance to the line, in pixels: the ellipse's equation over its gradient.
                    var slope = Mathf.Sqrt(dx * dx / (a * a * a * a) + dy * dy / (b * b * b * b));
                    var alpha = slope > 0f ? Mathf.Clamp01(1.25f - Mathf.Abs(f - 1f) * f / slope) : 0f;
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(255 * alpha));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _ellipses[key] = texture;
            return texture;
        }

        private Texture2D SoftGlow()
        {
            var texture = NewTexture("glow", GlowSize, GlowSize);
            var pixels = new Color32[GlowSize * GlowSize];
            var center = (GlowSize - 1) / 2f;
            for (var y = 0; y < GlowSize; y++)
            {
                for (var x = 0; x < GlowSize; x++)
                {
                    var d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    var fall = Mathf.Clamp01(1f - d / center);
                    pixels[y * GlowSize + x] = new Color32(255, 255, 255, (byte)(200 * fall * fall));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Texture2D VerticalDashes()
        {
            var texture = NewTexture("dashes", 1, DashPeriod);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Point;
            var pixels = new Color32[DashPeriod];
            for (var y = 0; y < DashPeriod; y++)
                pixels[y] = new Color32(255, 255, 255, (byte)(y < DashPeriod / 2 ? 255 : 0));
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        public void Destroy()
        {
            foreach (var texture in _textures)
            {
                if (texture != null) Object.Destroy(texture);
            }
            _textures.Clear();
            _sky = null;
            if (Skin != null) Object.Destroy(Skin);
        }

        private static GUIStyle Style(GUIStyle basis, Texture2D normal, Texture2D hover, Texture2D active, Texture2D on,
            Color text)
        {
            var style = new GUIStyle(basis)
            {
                border = new RectOffset(Radius + 1, Radius + 1, Radius + 1, Radius + 1),
                overflow = new RectOffset(0, 0, 0, 0),
            };
            Set(style.normal, normal, text);
            Set(style.hover, hover ?? normal, text);
            Set(style.active, active ?? normal, text);
            Set(style.focused, normal, text);
            Set(style.onNormal, on ?? normal, text);
            Set(style.onHover, on ?? normal, text);
            Set(style.onActive, active ?? normal, text);
            Set(style.onFocused, on ?? normal, text);
            return style;
        }

        private static GUIStyle TextStyle(GUIStyle basis, Color color)
        {
            var style = new GUIStyle(basis);
            foreach (var state in new[]
                     {
                         style.normal, style.hover, style.active, style.focused,
                         style.onNormal, style.onHover, style.onActive, style.onFocused,
                     })
            {
                state.textColor = color;
            }
            return style;
        }

        private static void Set(GUIStyleState state, Texture2D background, Color text)
        {
            state.background = background;
            state.textColor = text;
        }

        // Scrollbar parts are looked up by style name, so the copied styles are changed in place.
        private static void Scrollbar(GUIStyle style, Texture2D background)
        {
            style.border = new RectOffset(Radius, Radius, Radius, Radius);
            style.overflow = new RectOffset(0, 0, 0, 0);
            foreach (var state in new[] { style.normal, style.hover, style.active, style.focused })
                state.background = background;
        }

        private static void Blank(GUIStyle style)
        {
            style.fixedHeight = 0f;
            style.fixedWidth = 0f;
            foreach (var state in new[] { style.normal, style.hover, style.active, style.focused })
                state.background = null;
        }

        private Texture2D NewTexture(string name, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Skywatch " + name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            _textures.Add(texture);
            return texture;
        }

        /// <summary>A rounded rectangle with a 1 px border, for 9-slice stretching.</summary>
        private Texture2D Rounded(Color32 fill, Color32 line)
        {
            return RoundedBox(TextureSize, TextureSize, Radius, line, y => fill);
        }

        /// <summary>The window: its own rounder corners, with the title and footer bars built in.</summary>
        private Texture2D WindowFrame()
        {
            // A few rows and columns between the corners and the bars, to stretch.
            const int stretch = TextureSize - Radius * 2;
            var height = TitleBar + FooterBar + stretch;
            // Rows are counted from the bottom.
            return RoundedBox(WindowRadius * 2 + stretch, height, WindowRadius, Black,
                y => y < FooterBar || y >= height - TitleBar ? BarFill : WindowFill);
        }

        private Texture2D RoundedBox(int width, int height, int radius, Color32 line, System.Func<int, Color32> fill)
        {
            var texture = NewTexture("box", width, height);
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                var row = fill(y);
                for (var x = 0; x < width; x++)
                {
                    // Distance outside the rounded rectangle's inner core, measured from pixel centres.
                    var dx = Mathf.Max(0f, Mathf.Max(radius - (x + 0.5f), x + 0.5f - (width - radius)));
                    var dy = Mathf.Max(0f, Mathf.Max(radius - (y + 0.5f), y + 0.5f - (height - radius)));
                    var corner = Mathf.Sqrt(dx * dx + dy * dy);
                    var edge = Mathf.Min(Mathf.Min(x + 0.5f, width - x - 0.5f),
                        Mathf.Min(y + 0.5f, height - y - 0.5f));
                    var inside = dx > 0f && dy > 0f ? radius - corner : edge;
                    var color = Color32.Lerp(line, row, Mathf.Clamp01(inside - 0.5f));
                    color.a = (byte)(color.a * Mathf.Clamp01(inside + 0.5f));
                    pixels[y * width + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Texture2D Shape(string name, System.Func<float, float> alphaAt)
        {
            var texture = NewTexture(name, ShapeSize, ShapeSize);
            var pixels = new Color32[ShapeSize * ShapeSize];
            var center = (ShapeSize - 1) / 2f;
            for (var y = 0; y < ShapeSize; y++)
            {
                for (var x = 0; x < ShapeSize; x++)
                {
                    var d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    pixels[y * ShapeSize + x] = new Color32(255, 255, 255, (byte)(255 * alphaAt(d)));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Texture2D DashedRing()
        {
            var texture = NewTexture("halo", ShapeSize, ShapeSize);
            var pixels = new Color32[ShapeSize * ShapeSize];
            var center = (ShapeSize - 1) / 2f;
            for (var y = 0; y < ShapeSize; y++)
            {
                for (var x = 0; x < ShapeSize; x++)
                {
                    var d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    var alpha = Mathf.Clamp01(1.5f - Mathf.Abs(d - 14.5f));
                    // Eight dashes around the circle.
                    var turn = Mathf.Atan2(y - center, x - center) / (2f * Mathf.PI) + 0.5f;
                    if (Mathf.Repeat(turn * 8f, 1f) > 0.55f) alpha = 0f;
                    pixels[y * ShapeSize + x] = new Color32(255, 255, 255, (byte)(255 * alpha));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Texture2D Solid()
        {
            var texture = NewTexture("pixel", 1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply(false, true);
            return texture;
        }
    }
}
