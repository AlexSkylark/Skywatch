using UnityEngine;

/// <summary>
/// Draws the placeholder diagrams on a transparent picture, in page coordinates (origin at the top-left corner).
/// Everything is drawn on the CPU, so it works with the editor running without a graphics device.
/// </summary>
public sealed class Painter
{
    private readonly int _width;
    private readonly int _height;
    private readonly Color[] _pixels;

    public Painter(int width, int height)
    {
        _width = width;
        _height = height;
        _pixels = new Color[width * height];
    }

    public byte[] Png()
    {
        var texture = new Texture2D(_width, _height, TextureFormat.RGBA32, false);
        texture.SetPixels(_pixels);
        var png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);
        return png;
    }

    public void Disc(float x, float y, float radius, Color color)
    {
        Shape(x - radius, y - radius, x + radius, y + radius, color,
            p => Vector2.Distance(p, new Vector2(x, y)) - radius);
    }

    public void Ring(float x, float y, float radius, float thickness, Color color) =>
        Arc(x, y, radius, 0f, 360f, thickness, color);

    /// <summary>Angles in degrees, clockwise on screen from the positive x axis. A dash length of 0 is a solid line.</summary>
    public void Arc(float x, float y, float radius, float from, float to, float thickness, Color color, float dash = 0f)
    {
        var length = Mathf.Abs(to - from) * Mathf.Deg2Rad * radius;
        var steps = Mathf.Max(2, Mathf.CeilToInt(length / 4f));
        var points = new Vector2[steps + 1];
        for (var i = 0; i <= steps; i++)
        {
            var angle = Mathf.Lerp(from, to, (float)i / steps) * Mathf.Deg2Rad;
            points[i] = new Vector2(x + Mathf.Cos(angle) * radius, y + Mathf.Sin(angle) * radius);
        }
        Path(thickness, color, dash, points);
    }

    public void Line(float x1, float y1, float x2, float y2, float thickness, Color color, float dash = 0f) =>
        Path(thickness, color, dash, new Vector2(x1, y1), new Vector2(x2, y2));

    public void Path(float thickness, Color color, float dash, params Vector2[] points)
    {
        // One distance field for the whole path, so joints are not painted twice.
        var half = thickness / 2f;
        float left = points[0].x, right = points[0].x, top = points[0].y, bottom = points[0].y;
        var starts = new float[points.Length];
        for (var i = 1; i < points.Length; i++)
        {
            left = Mathf.Min(left, points[i].x);
            right = Mathf.Max(right, points[i].x);
            top = Mathf.Min(top, points[i].y);
            bottom = Mathf.Max(bottom, points[i].y);
            starts[i] = starts[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }

        Shape(left - half, top - half, right + half, bottom + half, color, p =>
        {
            var best = float.MaxValue;
            for (var i = 1; i < points.Length; i++)
            {
                var a = points[i - 1];
                var segment = points[i] - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, segment) / Mathf.Max(segment.sqrMagnitude, 0.0001f));
                var along = starts[i - 1] + t * segment.magnitude;
                if (dash > 0f && Mathf.Repeat(along, dash * 2f) > dash) continue;
                best = Mathf.Min(best, Vector2.Distance(p, a + segment * t));
            }
            return best - half;
        });
    }

    public void Fill(float x, float y, float width, float height, Color color)
    {
        Shape(x, y, x + width, y + height, color,
            p => Mathf.Max(Mathf.Max(x - p.x, p.x - x - width), Mathf.Max(y - p.y, p.y - y - height)));
    }

    /// <summary>A filled slice of a ring around the point; angles as in <see cref="Arc"/>.</summary>
    public void Wedge(float x, float y, float inner, float outer, float from, float to, Color color)
    {
        var middle = (from + to) / 2f * Mathf.Deg2Rad;
        var half = Mathf.Abs(to - from) / 2f * Mathf.Deg2Rad;
        var axis = new Vector2(Mathf.Cos(middle), Mathf.Sin(middle));
        var centre = new Vector2(x, y);
        Shape(x - outer, y - outer, x + outer, y + outer, color, p =>
        {
            var offset = p - centre;
            var radius = offset.magnitude;
            var angle = Vector2.Angle(axis, offset) * Mathf.Deg2Rad;
            return Mathf.Max(Mathf.Max(radius - outer, inner - radius), (angle - half) * radius);
        });
    }

    public void Box(float x, float y, float width, float height, float thickness, Color color, float dash = 0f)
    {
        Path(thickness, color, dash, new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height),
            new Vector2(x, y + height), new Vector2(x, y));
    }

    public void Arrow(float x1, float y1, float x2, float y2, float thickness, Color color)
    {
        var tip = new Vector2(x2, y2);
        var back = (new Vector2(x1, y1) - tip).normalized * 9f;
        var side = new Vector2(-back.y, back.x) * 0.7f;
        Line(x1, y1, x2, y2, thickness, color);
        Path(thickness, color, 0f, tip + back + side, tip, tip + back - side);
    }

    /// <summary>A '~' (or water): one or more waves centred on the point.</summary>
    public void Wave(float x, float y, float width, float amplitude, float waves, float thickness, Color color)
    {
        var points = new Vector2[33];
        for (var i = 0; i < points.Length; i++)
        {
            var t = i / (points.Length - 1f);
            points[i] = new Vector2(x - width / 2f + width * t, y - Mathf.Sin(t * waves * Mathf.PI * 2f) * amplitude);
        }
        Path(thickness, color, 0f, points);
    }

    public void Plus(float x, float y, float size, float thickness, Color color)
    {
        Line(x - size / 2f, y, x + size / 2f, y, thickness, color);
        Line(x, y - size / 2f, x, y + size / 2f, thickness, color);
    }

    /// <summary>Paints the pixels where the distance is negative, with a one pixel soft edge.</summary>
    private void Shape(float left, float top, float right, float bottom, Color color,
        System.Func<Vector2, float> distance)
    {
        var x0 = Mathf.Max(0, Mathf.FloorToInt(left) - 1);
        var x1 = Mathf.Min(_width - 1, Mathf.CeilToInt(right) + 1);
        var y0 = Mathf.Max(0, Mathf.FloorToInt(top) - 1);
        var y1 = Mathf.Min(_height - 1, Mathf.CeilToInt(bottom) + 1);
        for (var y = y0; y <= y1; y++)
        for (var x = x0; x <= x1; x++)
        {
            var coverage = Mathf.Clamp01(0.5f - distance(new Vector2(x + 0.5f, y + 0.5f)));
            if (coverage <= 0f) continue;
            var index = (_height - 1 - y) * _width + x; // textures start at the bottom row
            var below = _pixels[index];
            var alpha = color.a * coverage;
            var total = alpha + below.a * (1f - alpha);
            var mixed = (color * alpha + below * (below.a * (1f - alpha))) / total;
            mixed.a = total;
            _pixels[index] = mixed;
        }
    }
}
