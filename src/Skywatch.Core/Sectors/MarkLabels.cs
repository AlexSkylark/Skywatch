using System;
using System.Collections.Generic;

namespace Skywatch.Core.Sectors
{
    /// <summary>A rectangle in the drawing's units, from its top-left corner.</summary>
    public readonly struct LabelBox
    {
        public LabelBox(double left, double top, double width, double height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        public double Left { get; }
        public double Top { get; }
        public double Width { get; }
        public double Height { get; }

        public bool Overlaps(LabelBox other) =>
            Left < other.Left + other.Width && other.Left < Left + Width &&
            Top < other.Top + other.Height && other.Top < Top + Height;
    }

    /// <summary>A dot to name: its centre, half its size and the size of its name.</summary>
    public readonly struct NamedMark
    {
        public NamedMark(double x, double y, double radius, double width, double height)
        {
            X = x;
            Y = y;
            Radius = radius;
            Width = width;
            Height = height;
        }

        public double X { get; }
        public double Y { get; }
        public double Radius { get; }
        public double Width { get; }
        public double Height { get; }
    }

    /// <summary>
    /// Puts each name right next to its dot (under it, over it, to a side, then one or two lines further), never on another name
    /// or dot. Earlier marks choose first; a name with no room is null and left to the tooltip.
    /// </summary>
    public static class MarkLabels
    {
        public static IList<LabelBox?> Place(IList<NamedMark> marks, double width, double height,
            IList<LabelBox> taken = null)
        {
            var used = new List<LabelBox>(taken ?? new LabelBox[0]);
            foreach (var mark in marks)
                used.Add(new LabelBox(mark.X - mark.Radius, mark.Y - mark.Radius, 2 * mark.Radius, 2 * mark.Radius));

            var result = new LabelBox?[marks.Count];
            for (var i = 0; i < marks.Count; i++)
            {
                foreach (var candidate in Around(marks[i]))
                {
                    // A name near a side is pushed inside; above and below it must fit as it is.
                    var box = new LabelBox(Math.Max(0, Math.Min(width - candidate.Width, candidate.Left)), candidate.Top,
                        candidate.Width, candidate.Height);
                    if (box.Top < 0 || box.Top + box.Height > height || !Free(box, used)) continue;
                    result[i] = box;
                    used.Add(box);
                    break;
                }
            }
            return result;
        }

        private static IEnumerable<LabelBox> Around(NamedMark m)
        {
            var below = m.Y + m.Radius;
            var above = m.Y - m.Radius - m.Height;
            yield return new LabelBox(m.X - m.Width / 2, below, m.Width, m.Height);
            yield return new LabelBox(m.X - m.Width / 2, above, m.Width, m.Height);
            yield return new LabelBox(m.X + m.Radius + 1, m.Y - m.Height / 2, m.Width, m.Height);
            yield return new LabelBox(m.X - m.Radius - 1 - m.Width, m.Y - m.Height / 2, m.Width, m.Height);
            yield return new LabelBox(m.X - m.Width / 2, below + m.Height, m.Width, m.Height);
            yield return new LabelBox(m.X - m.Width / 2, above - m.Height, m.Width, m.Height);
            yield return new LabelBox(m.X - m.Width / 2, below + 2 * m.Height, m.Width, m.Height);
            yield return new LabelBox(m.X - m.Width / 2, above - 2 * m.Height, m.Width, m.Height);
        }

        private static bool Free(LabelBox box, List<LabelBox> used)
        {
            foreach (var other in used)
            {
                if (box.Overlaps(other)) return false;
            }
            return true;
        }
    }
}
