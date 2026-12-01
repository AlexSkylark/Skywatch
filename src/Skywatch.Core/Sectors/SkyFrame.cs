using System;

namespace Skywatch.Core.Sectors
{
    /// <summary>
    /// A plain vector in one right-handed frame fixed in space. The KSP layer converts the game's positions into that
    /// frame; Core only subtracts, projects and measures angles.
    /// </summary>
    public readonly struct SkyVector
    {
        public SkyVector(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        public bool IsFinite => IsNumber(X) && IsNumber(Y) && IsNumber(Z);

        public static SkyVector operator +(SkyVector a, SkyVector b) => new SkyVector(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static SkyVector operator -(SkyVector a, SkyVector b) => new SkyVector(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static SkyVector operator *(SkyVector a, double s) => new SkyVector(a.X * s, a.Y * s, a.Z * s);

        public double Dot(SkyVector other) => X * other.X + Y * other.Y + Z * other.Z;

        public SkyVector Cross(SkyVector other) =>
            new SkyVector(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z, X * other.Y - Y * other.X);

        /// <summary>The unit vector; zero for a zero or invalid vector.</summary>
        public SkyVector Normalized()
        {
            var length = Length;
            return length > 0 && IsNumber(length) ? this * (1 / length) : new SkyVector(0, 0, 0);
        }

        public override string ToString() => $"({X}, {Y}, {Z})";

        private static bool IsNumber(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>
    /// The ecliptic (the plane of the home planet's orbit) and the direction where longitude is 0. Longitude grows with
    /// the home planet's motion, because the normal is the direction of its orbit's angular momentum.
    /// </summary>
    public sealed class SkyFrame
    {
        // Below this share of the reference axis, its projection no longer fixes a stable zero.
        private const double SmallestAxisProjection = 0.01;
        private const double PoleLimit = 1e-6;

        private readonly SkyVector _zero;
        private readonly SkyVector _quarter;

        private SkyFrame(SkyVector normal, SkyVector zero)
        {
            Normal = normal;
            _zero = zero;
            _quarter = normal.Cross(zero);
        }

        /// <summary>Unit normal of the ecliptic.</summary>
        public SkyVector Normal { get; }

        /// <summary>
        /// Builds the frame. The zero is the reference axis projected on the ecliptic; when that projection is shorter
        /// than 1% of the axis, the <paramref name="fallback"/> direction (the home planet at game time 0) is used.
        /// Null when no usable frame exists.
        /// </summary>
        public static SkyFrame Create(SkyVector orbitNormal, SkyVector referenceAxis, SkyVector fallback)
        {
            var normal = orbitNormal.Normalized();
            if (!(normal.Length > 0.5)) return null;

            var zero = Project(referenceAxis.Normalized(), normal);
            if (!(zero.Length >= SmallestAxisProjection)) zero = Project(fallback.Normalized(), normal);
            return zero.Length > PoleLimit ? new SkyFrame(normal, zero.Normalized()) : null;
        }

        /// <summary>
        /// Ecliptic longitude of a direction in degrees, [0, 360). A direction on the ecliptic pole (or an unusable
        /// one) has longitude 0.
        /// </summary>
        public double Longitude(SkyVector direction)
        {
            var length = direction.Length;
            if (!(length > 0) || !direction.IsFinite) return 0;
            var x = direction.Dot(_zero);
            var y = direction.Dot(_quarter);
            if (Math.Sqrt(x * x + y * y) < PoleLimit * length) return 0;
            return SectorGrid.Wrap(Math.Atan2(y, x) * 180 / Math.PI);
        }

        /// <summary>
        /// The ecliptic direction perpendicular to a line of sight, positive toward increasing longitude. Zero when
        /// the line of sight points at a pole.
        /// </summary>
        public SkyVector Across(SkyVector lineOfSight) => Normal.Cross(Project(lineOfSight, Normal)).Normalized();

        private static SkyVector Project(SkyVector v, SkyVector normal) => v - normal * v.Dot(normal);
    }

    /// <summary>The 8 sectors of 45° of ecliptic longitude, numbered 1 to 8: sector N is [45·(N−1)°, 45·N°).</summary>
    public static class SectorGrid
    {
        public const int Count = 8;
        public const double Width = 360.0 / Count;

        /// <summary>An angle in [0, 360); 0 for an invalid one.</summary>
        public static double Wrap(double degrees)
        {
            if (double.IsNaN(degrees) || double.IsInfinity(degrees)) return 0;
            var result = degrees % 360;
            if (result < 0) result += 360;
            // A tiny negative angle rounds up to exactly 360.
            return result >= 360 ? 0 : result;
        }

        public static int Of(double longitude)
        {
            var sector = 1 + (int)Math.Floor(Wrap(longitude) / Width);
            return Math.Min(Count, Math.Max(1, sector));
        }

        public static bool IsValid(int sector) => sector >= 1 && sector <= Count;

        public static double Start(int sector) => (sector - 1) * Width;

        public static double End(int sector) => sector * Width;
    }
}
