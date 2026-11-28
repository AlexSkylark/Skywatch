using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Skywatch.Observatory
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
#endif

        /// <summary>Call right after drawing a control with this text.</summary>
        [Conditional("DEBUG")]
        private void Measure(string text, GUIStyle style)
        {
#if DEBUG
            if (!MeasureLayout || Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            var width = GUILayoutUtility.GetLastRect().width;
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
