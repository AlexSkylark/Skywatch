using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// Debug builds only: records every text that does not fit on one line where it is drawn (wrapped or clipped), so
    /// the automated tests can check the layout. Off unless a test turns it on.
    /// </summary>
    internal sealed partial class ObservatoryWindow
    {
#if DEBUG
        internal bool MeasureLayout;

        /// <summary>One entry per text that did not fit: the width it needs, the width it had, the text.</summary>
        internal readonly HashSet<string> LayoutOverflows = new HashSet<string>();

        /// <summary>Texts drawn that show a localization key or a character the window's fonts lack.</summary>
        internal readonly HashSet<string> TextProblems = new HashSet<string>();

        private static bool FontHas(char c)
        {
            if (c == '\n' || c == '\t' || (c >= 0x20 && c <= 0x7E)) return true;
            if (c >= 0x00A0 && c <= 0x017F) return "ŢţĳĲſ".IndexOf(c) < 0;
            return "·−–—…’“”€".IndexOf(c) >= 0;
        }

        private void CheckShownText(string text)
        {
            if (text.Contains("#LOC_")) TextProblems.Add("shows a key: " + text);
            if (text.Contains(@"\u")) TextProblems.Add("shows an escape that was not read: " + text);
            foreach (var c in text)
            {
                if (FontHas(c)) continue;
                TextProblems.Add($"character U+{(int)c:X4} not in the fonts: {text}");
                break;
            }
        }
#endif

        /// <summary>Call with the rectangle a text was drawn in.</summary>
        [Conditional("DEBUG")]
        private void Measure(Rect rect, string text, GUIStyle style)
        {
#if DEBUG
            if (!MeasureLayout || Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            var pieces = _funds.Pieces(text);
            if (pieces != null)
            {
                // The icon stands for the mark: the line is measured with it, one line wide.
                CheckShownText(text.Replace(ObservatoryText.FundsMark, ""));
                if (_funds.WidthOf(pieces, style) > rect.width + 1f)
                    LayoutOverflows.Add($"needs {_funds.WidthOf(pieces, style):0}, has {rect.width:0}: {text}");
                return;
            }
            CheckShownText(text);
            var width = rect.width;
            var content = new GUIContent(text);
            var oneLine = style.wordWrap
                ? style.CalcHeight(content, width) <= style.CalcHeight(content, 10000f) + 1f
                : style.CalcSize(content).x <= width + 1f;
            if (oneLine) return;
            var unwrapped = new GUIStyle(style) { wordWrap = false };
            LayoutOverflows.Add($"needs {unwrapped.CalcSize(content).x:0}, has {width:0}: {text}");
#endif
        }
    }
}
