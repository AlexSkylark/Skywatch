using System;
using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Sectors
{
    /// <summary>
    /// Where every body is in the sky of the home world at one moment (docs/specs/v0.1-sky-sectors.md, "Sectors"):
    /// the longitude of its system body, seen from the home world's centre. The home system (the home planet and its
    /// descendants) is in no sector.
    /// </summary>
    public sealed class SectorMap
    {
        private readonly BodyHierarchy _hierarchy;
        private readonly HomeSystem _system;
        private readonly SkyFrame _frame;
        private readonly Func<string, SkyVector?> _position;
        private readonly SkyVector? _observer;
        private readonly HashSet<string> _homeSystem;

        /// <param name="position">Position of a body in the frame's coordinates (any common origin); null if unknown.</param>
        public SectorMap(BodyHierarchy hierarchy, HomeSystem system, string homeWorld, SkyFrame frame,
            Func<string, SkyVector?> position)
        {
            _hierarchy = hierarchy ?? throw new ArgumentNullException(nameof(hierarchy));
            _system = system ?? throw new ArgumentNullException(nameof(system));
            _frame = frame ?? throw new ArgumentNullException(nameof(frame));
            _position = position ?? throw new ArgumentNullException(nameof(position));

            HomeWorld = homeWorld;
            HomePlanet = system.PlanetOf(homeWorld);
            _homeSystem = new HashSet<string>(system.Surroundings(HomePlanet), StringComparer.Ordinal);
            _observer = homeWorld != null ? position(homeWorld) : null;
            RootStar = RootOf(homeWorld);
        }

        public string HomeWorld { get; }
        public string HomePlanet { get; }

        /// <summary>The root of the home world's hierarchy.</summary>
        public string RootStar { get; }

        public SkyFrame Frame => _frame;

        public bool IsInHomeSystem(string body) => body != null && _homeSystem.Contains(body);

        /// <summary>
        /// The ancestor of a body whose parent is a star, or the body itself if its parent is a star or if it is a
        /// star. Null for bodies that are neither.
        /// </summary>
        public string SystemBody(string body)
        {
            if (body == null) return null;
            return _system.IsStar(body) ? body : _system.PlanetOf(body);
        }

        /// <summary>The longitude of a body's system body; null for the home system and without positions.</summary>
        public double? LongitudeOf(string body)
        {
            if (IsInHomeSystem(body) || !_observer.HasValue) return null;
            var systemBody = SystemBody(body);
            if (systemBody == null) return null;
            var position = _position(systemBody);
            if (!position.HasValue) return null;
            return _frame.Longitude(position.Value - _observer.Value);
        }

        /// <summary>The sector a body is in; null if it is in none.</summary>
        public int? SectorOf(string body)
        {
            var longitude = LongitudeOf(body);
            return longitude.HasValue ? SectorGrid.Of(longitude.Value) : (int?)null;
        }

        /// <summary>Every body of one sector, in body order.</summary>
        public IList<string> BodiesIn(int sector)
        {
            var result = new List<string>();
            foreach (var body in _system.Bodies)
            {
                if (SectorOf(body.Name) == sector) result.Add(body.Name);
            }
            return result;
        }

        private string RootOf(string body)
        {
            var current = body;
            while (current != null && _hierarchy.GetParent(current) != null) current = _hierarchy.GetParent(current);
            return current;
        }
    }

    /// <summary>The survey region of one sector (membership at the evaluation time, as the map was built).</summary>
    public sealed class SectorRegion : ISurveyRegion
    {
        private readonly SectorMap _map;

        public SectorRegion(int sector, SectorMap map)
        {
            if (!SectorGrid.IsValid(sector)) throw new ArgumentOutOfRangeException(nameof(sector));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            Sector = sector;
        }

        public int Sector { get; }

        public string Name => SectorKeys.Region(Sector);

        public bool Contains(SurveyTarget target) => target != null && _map.SectorOf(target.Id) == Sector;
    }
}
