using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The funds icon inside the window's own text. A text that holds <see cref="ObservatoryText.FundsMark"/> is drawn in
    /// three pieces (the text before, the game's icon, the text after) by <see cref="DrawText"/>, <see cref="DrawButton"/> and
    /// the tooltip, and measured by <see cref="WidthFor"/>; every other text goes through the plain calls. A text holds the
    /// mark at most once. The pieces of a text are cached, so drawing allocates nothing once a text has been seen.
    /// </summary>
    internal sealed partial class ObservatoryWindow
    {
        /// <summary>The green the stock writes funds in (#B4D455).</summary>
        private static readonly Color FundsTint = new Color(0.706f, 0.835f, 0.333f);

        /// <summary>The icon's height over the text's size, and the room after it as a part of its height.</summary>
        private const float IconScale = 1.15f;
        private const float IconGapScale = 0.2f;
        private const int CacheLimit = 128;

        private readonly Dictionary<string, string[]> _pieces = new Dictionary<string, string[]>();
        private readonly Dictionary<GUIStyle, GUIStyle> _bare = new Dictionary<GUIStyle, GUIStyle>();
        private readonly GUIContent _blank = new GUIContent("");
        private string[] _tooltipPieces;

#if DEBUG
        /// <summary>How many icons the window has drawn (for the automated tests).</summary>
        internal int IconsDrawn;
#endif

        /// <summary>The text before and after the mark, or null when the text holds none.</summary>
        private string[] Pieces(string text)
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

        /// <summary>The style of a piece of text: the same font, no padding, one line, left of the line's own place.</summary>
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
            _bare[style] = bare;
            return bare;
        }

        private float PieceWidth(string piece, GUIStyle bare)
        {
            if (piece.Length == 0) return 0f;
            _scratch.text = piece;
            return bare.CalcSize(_scratch).x;
        }

        private static float IconHeight(GUIStyle bare) => (bare.fontSize > 0 ? bare.fontSize : 13) * IconScale;

        /// <summary>The room the icon takes: its width and a gap, or the width of the mark when the icon is missing.</summary>
        private float IconSlot(GUIStyle bare)
        {
            if (!FundsIcon.TryGet()) return PieceWidth(ObservatoryText.FundsMark, bare);
            var height = IconHeight(bare);
            return height * FundsIcon.Aspect + height * IconGapScale;
        }

        /// <summary>The width of a text with the icon, padding included, as <c>CalcSize</c> reports a plain text's.</summary>
        private float WidthOf(string[] pieces, GUIStyle style)
        {
            var bare = Bare(style);
            return PieceWidth(pieces[0], bare) + IconSlot(bare) + PieceWidth(pieces[1], bare) + style.padding.horizontal;
        }

        /// <summary>One line of text that may hold the funds icon, in the rectangle and alignment of the style.</summary>
        private void DrawText(Rect rect, string text, GUIStyle style)
        {
            var pieces = Pieces(text);
            if (pieces == null)
            {
                GUI.Label(rect, text, style);
                return;
            }
            DrawPieces(rect, pieces, style);
        }

        /// <summary>A button whose text may hold the funds icon; the tooltip of the content still works.</summary>
        private bool DrawButton(Rect rect, GUIContent content, GUIStyle style)
        {
            var pieces = Pieces(content.text);
            if (pieces == null) return GUI.Button(rect, content, style);
            _blank.tooltip = content.tooltip;
            var clicked = GUI.Button(rect, _blank, style);
            DrawPieces(rect, pieces, style);
            return clicked;
        }

        private void DrawPieces(Rect rect, string[] pieces, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint) return;
            var bare = Bare(style);
            var inner = new Rect(rect.x + style.padding.left, rect.y + style.padding.top,
                rect.width - style.padding.horizontal, rect.height - style.padding.vertical);
            var before = PieceWidth(pieces[0], bare);
            var slot = IconSlot(bare);
            var after = PieceWidth(pieces[1], bare);
            var total = before + slot + after;

            var horizontal = (int)style.alignment % 3;
            var x = horizontal == 2 ? inner.xMax - total : horizontal == 1 ? inner.center.x - total / 2f : inner.x;

            if (before > 0f) GUI.Label(new Rect(x, inner.y, before + 1f, inner.height), pieces[0], bare);
            x += before;
            DrawIcon(new Rect(x, inner.y, slot, inner.height), bare, (int)style.alignment / 3);
            x += slot;
            if (after > 0f) GUI.Label(new Rect(x, inner.y, after + 1f, inner.height), pieces[1], bare);
        }

        /// <summary>The icon in the slot, centred on the text's line (<paramref name="row"/>: 0 top, 1 middle, 2 bottom).</summary>
        private void DrawIcon(Rect slot, GUIStyle bare, int row)
        {
            Texture sheet;
            Rect uv;
            if (!FundsIcon.TryGet(out sheet, out uv))
            {
                GUI.Label(slot, ObservatoryText.FundsMark, bare);
                return;
            }
            var height = IconHeight(bare);
            var line = (bare.fontSize > 0 ? bare.fontSize : 13) * 1.3f;
            var middle = row == 0 ? slot.y + line / 2f : row == 2 ? slot.yMax - line / 2f : slot.center.y;
            var icon = new Rect(slot.x, middle - height / 2f, height * FundsIcon.Aspect, height);
            var color = GUI.color;
            GUI.color = new Color(FundsTint.r, FundsTint.g, FundsTint.b, GUI.enabled ? color.a : color.a * 0.5f);
            GUI.DrawTextureWithTexCoords(icon, sheet, uv);
            GUI.color = color;
#if DEBUG
            IconsDrawn++;
#endif
        }
    }
}
