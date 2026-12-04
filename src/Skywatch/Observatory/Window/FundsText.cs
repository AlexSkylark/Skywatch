using System;
using System.Collections.Generic;
using UnityEngine;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The funds glyph inside the window's own text. A text that holds <see cref="ObservatoryText.FundsMark"/> is drawn in
    /// three pieces (the text before, the glyph, the text after) by <see cref="DrawText"/>, <see cref="DrawButton"/> and
    /// the tooltip, and measured by <see cref="WidthOf"/>; every other text goes through the plain calls. A text holds the
    /// mark at most once. The glyph is the font's own "V" with the bars of an "F" added to its right arm (VF, for funds), the
    /// bars as thick as the font's strokes and in the text's colour, so it reads as a character of the text. The pieces of a text are cached, so
    /// drawing allocates nothing once a text has been seen.
    /// </summary>
    internal sealed class FundsText
    {
        /// <summary>The thickness of the F's bars over the font size (a regular weight's stem).</summary>
        private const float BarThicknessScale = 0.08f;

        /// <summary>How far the F's top bar reaches past the V's right edge, over the V's ink width.</summary>
        private const float TopBarReach = 0.4f;

        /// <summary>How far the middle bar reaches, over the V's ink width, from the V's right edge.</summary>
        private const float MiddleBarReach = 0.25f;

        /// <summary>The room after the glyph over the font size: a letter's side bearing, so it reads as part of the number.</summary>
        private const float GlyphGapScale = 0.0f;

        /// <summary>The height of the capitals and digits over the font size.</summary>
        private const float CapHeightScale = 0.72f;

        private const int DefaultFontSize = 13;
        private const int CacheLimit = 128;

        private readonly Dictionary<string, string[]> _pieces = new Dictionary<string, string[]>();
        private readonly Dictionary<GUIStyle, GUIStyle> _bare = new Dictionary<GUIStyle, GUIStyle>();
        private readonly GUIContent _blank = new GUIContent("");
        private readonly GUIContent _scratch = new GUIContent();

#if DEBUG
        /// <summary>How many glyphs the window has drawn (for the automated tests).</summary>
        internal int IconsDrawn;
#endif

        /// <summary>The text before and after the mark, or null when the text holds none.</summary>
        internal string[] Pieces(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var at = text.IndexOf(ObservatoryText.FundsMark, StringComparison.Ordinal);
            if (at < 0) return null;
            string[] pieces;
            if (_pieces.TryGetValue(text, out pieces)) return pieces;
            if (_pieces.Count >= CacheLimit) _pieces.Clear();
            pieces = new[] { text.Substring(0, at), text.Substring(at + ObservatoryText.FundsMark.Length) };
            _pieces[text] = pieces;
            return pieces;
        }

        /// <summary>
        /// The style of a piece of text: the same font and colour in every state, no padding, no background (a button's
        /// would draw a box around each piece), one line, left of the line's own place.
        /// </summary>
        private GUIStyle Bare(GUIStyle style)
        {
            GUIStyle bare;
            if (_bare.TryGetValue(style, out bare)) return bare;
            if (_bare.Count >= CacheLimit) _bare.Clear();
            bare = new GUIStyle(style)
            {
                padding = new RectOffset(),
                alignment = (TextAnchor)((int)style.alignment / 3 * 3),
                wordWrap = false,
                clipping = TextClipping.Overflow,
            };
            var color = style.normal.textColor;
            foreach (var state in new[] { bare.normal, bare.hover, bare.active, bare.focused, bare.onNormal, bare.onHover,
                         bare.onActive, bare.onFocused })
            {
                state.background = null;
                state.textColor = color;
            }
            _bare[style] = bare;
            return bare;
        }

        private float PieceWidth(string piece, GUIStyle bare)
        {
            if (piece.Length == 0) return 0f;
            _scratch.text = piece;
            return bare.CalcSize(_scratch).x;
        }

        private static float FontSizeOf(GUIStyle bare) => bare.fontSize > 0 ? bare.fontSize : DefaultFontSize;

        /// <summary>The font's "V": advance and ink bounds in the style's size (proportions of a text font without one).</summary>
        private static CharacterInfo VInfo(GUIStyle bare)
        {
            var size = Mathf.RoundToInt(FontSizeOf(bare));
            var font = bare.font;
            CharacterInfo info;
            if (font != null)
            {
                font.RequestCharactersInTexture("V", size, bare.fontStyle);
                if (font.GetCharacterInfo('V', out info, size, bare.fontStyle) && info.maxX > info.minX) return info;
            }
            info = new CharacterInfo
            {
                advance = Mathf.RoundToInt(size * 0.62f),
                minX = 0,
                maxX = Mathf.RoundToInt(size * 0.6f),
                minY = 0,
                maxY = Mathf.RoundToInt(size * 0.72f),
            };
            return info;
        }

        private static float BarThickness(GUIStyle bare) => Mathf.Max(0.9f, FontSizeOf(bare) * BarThicknessScale);

        /// <summary>The room the glyph takes: the V, the reach of the F's top bar past it, and a gap.</summary>
        private static float GlyphSlot(GUIStyle bare)
        {
            var info = VInfo(bare);
            var reach = (info.maxX - info.minX) * TopBarReach;
            return Mathf.Max(info.advance, info.maxX + reach) + FontSizeOf(bare) * GlyphGapScale;
        }

        /// <summary>
        /// Where the baseline of a line of this style falls in a rectangle, from the font's own metrics (ascent and line
        /// height, scaled from the font's size to the style's). Without metrics the usual proportions of a text font.
        /// </summary>
        private static float BaselineIn(Rect rect, GUIStyle bare, int row)
        {
            var size = FontSizeOf(bare);
            var ascent = size * 1.0f;
            var line = size * 1.36f;
            var font = bare.font;
            if (font != null && font.fontSize > 0 && font.lineHeight > 0 && font.ascent > 0)
            {
                var k = size / font.fontSize;
                ascent = font.ascent * k;
                line = font.lineHeight * k;
            }
            return row == 0 ? rect.y + ascent
                : row == 2 ? rect.yMax - (line - ascent)
                : rect.center.y - line / 2f + ascent;
        }

        /// <summary>The width of a text with the glyph, padding included, as <c>CalcSize</c> reports a plain text's.</summary>
        internal float WidthOf(string[] pieces, GUIStyle style)
        {
            var bare = Bare(style);
            return PieceWidth(pieces[0], bare) + GlyphSlot(bare) + PieceWidth(pieces[1], bare) + style.padding.horizontal;
        }

        /// <summary>One line of text that may hold the funds glyph, in the rectangle and alignment of the style.</summary>
        internal void DrawText(Rect rect, string text, GUIStyle style)
        {
            var pieces = Pieces(text);
            if (pieces == null)
            {
                GUI.Label(rect, text, style);
                return;
            }
            DrawPieces(rect, pieces, style);
        }

        /// <summary>A button whose text may hold the funds glyph; the tooltip of the content still works.</summary>
        internal bool DrawButton(Rect rect, GUIContent content, GUIStyle style)
        {
            var pieces = Pieces(content.text);
            if (pieces == null) return GUI.Button(rect, content, style);
            _blank.tooltip = content.tooltip;
            var clicked = GUI.Button(rect, _blank, style);
            DrawPieces(rect, pieces, style);
            return clicked;
        }

        internal void DrawPieces(Rect rect, string[] pieces, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint) return;
            var bare = Bare(style);
            var inner = new Rect(rect.x + style.padding.left, rect.y + style.padding.top,
                rect.width - style.padding.horizontal, rect.height - style.padding.vertical);
            var before = PieceWidth(pieces[0], bare);
            var slot = GlyphSlot(bare);
            var after = PieceWidth(pieces[1], bare);
            var total = before + slot + after;

            var horizontal = (int)style.alignment % 3;
            var x = horizontal == 2 ? inner.xMax - total : horizontal == 1 ? inner.center.x - total / 2f : inner.x;

            if (before > 0f) GUI.Label(new Rect(x, inner.y, before + 1f, inner.height), pieces[0], bare);
            x += before;
            DrawGlyph(new Rect(x, inner.y, slot, inner.height), bare, (int)style.alignment / 3);
            x += slot;
            if (after > 0f) GUI.Label(new Rect(x, inner.y, after + 1f, inner.height), pieces[1], bare);
        }

        /// <summary>
        /// The glyph in the slot: the font's "V" where the font puts its letters (so on the text's baseline), and the F's top
        /// and middle bars as rectangles from the V's right arm (<paramref name="row"/>: where the style puts the line, 0
        /// top, 1 middle, 2 bottom).
        /// </summary>
        private void DrawGlyph(Rect slot, GUIStyle bare, int row)
        {
            var info = VInfo(bare);
            var color = GUI.color;
            GUI.Label(slot, "V", bare);

            var baseline = BaselineIn(slot, bare, row);
            var thickness = BarThickness(bare);
            var inkWidth = info.maxX - info.minX;
            var height = FontSizeOf(bare) * CapHeightScale;
            var top = Mathf.Round(baseline - height) + 0.5f;
            var right = slot.x + info.maxX - thickness;
            var apex = slot.x + info.minX + inkWidth / 2f;

            var text = bare.normal.textColor;
            GUI.color = new Color(text.r, text.g, text.b, text.a * (GUI.enabled ? color.a : color.a * 0.5f));
            // Whole pixels for where each bar starts and for how long it is, so the bars are the same length wherever the
            // text falls (a fractional position would blur an end and make the bar look longer or shorter).
            var topLength = Mathf.Round(thickness + inkWidth * TopBarReach);
            GUI.DrawTexture(new Rect(Mathf.Round(right - thickness), top, topLength, thickness), Texture2D.whiteTexture);
            // The middle bar starts where the arm's outer edge is at that height.
            var middle = Mathf.Round(top + height * 0.5f);
            var edge = right - (right - apex - thickness / 2f) * 0.5f;
            var middleLength = Mathf.Round(thickness + inkWidth * MiddleBarReach + (right - edge));
            GUI.DrawTexture(new Rect(Mathf.Round(edge - thickness), middle, middleLength, thickness), Texture2D.whiteTexture);
            GUI.color = color;
#if DEBUG
            IconsDrawn++;
#endif
        }
    }
}
