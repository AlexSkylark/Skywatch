using System;
using System.Collections.Generic;

namespace Skywatch.Core.Sectors
{
    /// <summary>One decorative star of the sky band: position as fractions of the band, opacity and size.</summary>
    public readonly struct BackgroundStar
    {
        public BackgroundStar(double x, double y, double alpha, int size)
        {
            X = x;
            Y = y;
            Alpha = alpha;
            Size = size;
        }

        public double X { get; }
        public double Y { get; }
        public double Alpha { get; }
        public int Size { get; }
    }

    /// <summary>
    /// The decoration behind the sky band. It depends on nothing (not the save, the bodies or the time), so it can never
    /// hint at a hidden body, and its stars stay dimmer and smaller than any body marker.
    /// </summary>
    public static class Starfield
    {
        public const double MinAlpha = 0.22;
        public const double MaxAlpha = 0.49;
        public const int MaxSize = 2;

        private const int Seed = 1610;
        private const double LargeShare = 0.14;

        public static IList<BackgroundStar> Generate(int count)
        {
            var random = new Random(Seed);
            var stars = new List<BackgroundStar>(Math.Max(0, count));
            for (var i = 0; i < count; i++)
            {
                var x = random.NextDouble();
                var y = random.NextDouble();
                var brightness = random.NextDouble();
                var size = random.NextDouble() < LargeShare ? MaxSize : 1;
                // Squared: most stars are faint.
                stars.Add(new BackgroundStar(x, y, MinAlpha + (MaxAlpha - MinAlpha) * brightness * brightness, size));
            }
            return stars;
        }
    }
}
