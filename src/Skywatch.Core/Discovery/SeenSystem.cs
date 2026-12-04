using System;
using System.Collections.Generic;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// The system as the sky shows it: the real bodies with every point (a planet pack's barycenter) taken out
    /// (docs/specs/v0.1-points.md, "The seen system"). Every discovery rule reads <see cref="SeenHierarchy"/> and
    /// <see cref="Seen"/>; physics (positions, distances, the light source) keeps <see cref="RealHierarchy"/>.
    ///
    /// - The <b>primary</b> of a point is the body that takes its place: among its children (a child point counts as
    ///   its own primary) the star with the largest radius, else the body with the largest radius, ties in body order.
    ///   A point with no body below it (through points only) has no primary: it is an empty point.
    /// - A <b>star point</b> has a star among its children (child points counted through). Its stars take the seen
    ///   parent of the outermost point they sit in, side by side; its other children orbit its primary.
    /// - A <b>planet point</b> is any other point: its primary takes the point's place, the others orbit the primary.
    /// - Seen semi-major axis: the bodies that take the point's place take the point's; the others keep their own.
    ///
    /// Defensive like <see cref="BodyHierarchy"/>: building never throws. A failure falls back to the real system
    /// with every point treated as a body (<see cref="Failed"/>), for the caller to log.
    /// </summary>
    public sealed class SeenSystem
    {
        private readonly List<BodyDescriptor> _real = new List<BodyDescriptor>();
        private readonly Dictionary<string, BodyDescriptor> _byName =
            new Dictionary<string, BodyDescriptor>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _order = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _children =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly List<string> _points = new List<string>();
        private readonly HashSet<string> _pointSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _primary = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _starPoint = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly List<BodyDescriptor> _seen = new List<BodyDescriptor>();
        private readonly List<string> _warnings = new List<string>();
        private static readonly IList<string> NoNames = new List<string>();

        public SeenSystem(IEnumerable<BodyDescriptor> bodies)
        {
            if (bodies != null)
            {
                foreach (var body in bodies)
                {
                    if (body == null || _byName.ContainsKey(body.Name)) continue;
                    _byName[body.Name] = body;
                    _order[body.Name] = _real.Count;
                    _real.Add(body);
                }
            }

            RealHierarchy = new BodyHierarchy(_real);
            foreach (var warning in RealHierarchy.Warnings) _warnings.Add(warning);

            try
            {
                Build();
            }
            catch (Exception e)
            {
                Failed = true;
                Error = e.Message;
                _points.Clear();
                _pointSet.Clear();
                _primary.Clear();
                _starPoint.Clear();
                _seen.Clear();
                foreach (var body in _real) _seen.Add(Copy(body, body.ParentName, body.SemiMajorAxis));
            }

            SeenHierarchy = new BodyHierarchy(_seen);
        }

        /// <summary>The bodies the game reports (first of duplicate names), points included, in input order.</summary>
        public IList<BodyDescriptor> Real => _real;

        /// <summary>The bodies of the seen system, in input order, without the points.</summary>
        public IList<BodyDescriptor> Seen => _seen;

        /// <summary>The parents the game gives. Physics reads this one.</summary>
        public BodyHierarchy RealHierarchy { get; }

        /// <summary>The parents the sky shows. Every discovery rule reads this one.</summary>
        public BodyHierarchy SeenHierarchy { get; }

        /// <summary>The points, in body order.</summary>
        public IList<string> Points => _points;

        /// <summary>True if building the seen system failed and the real one stands in (see <see cref="Error"/>).</summary>
        public bool Failed { get; }

        public string Error { get; }

        /// <summary>Problems found while building the hierarchies, for the caller to log.</summary>
        public IList<string> Warnings => _warnings;

        public bool IsPoint(string bodyName) => bodyName != null && _pointSet.Contains(bodyName);

        /// <summary>The body that takes a point's place; null for an empty point and for a body that is not a point.</summary>
        public string PrimaryOf(string point) =>
            point != null && _primary.TryGetValue(point, out var primary) ? primary : null;

        /// <summary>The point's direct children in the real hierarchy (child points included), in body order.</summary>
        public IList<string> RealChildren(string point) =>
            point != null && _children.TryGetValue(point, out var list) ? list : NoNames;

        /// <summary>True if the point has a star among its children, child points counted through.</summary>
        public bool IsStarPoint(string point) => point != null && _starPoint.TryGetValue(point, out var s) && s;

        /// <summary>
        /// The stars that share a star point with <paramref name="star"/>, itself included, in body order (nested star
        /// points: the stars of the outermost one). Empty for a body that is not a star of a star point.
        /// </summary>
        public IList<string> StarGroup(string star)
        {
            if (star == null || !_byName.TryGetValue(star, out var body) || !body.IsStar || body.IsRoot) return NoNames;
            var parent = RealHierarchy.GetParent(star);
            if (parent == null || !IsPoint(parent)) return NoNames;
            var group = new List<string>();
            CollectStars(Outermost(parent), group);
            group.Sort((a, b) => _order[a].CompareTo(_order[b]));
            return group;
        }

        /// <summary>
        /// The stars that share a star point with the home world's lineage: the stars of every star point among the
        /// home world's real ancestors, in body order. A second sun in the home sky is never a discovery.
        /// </summary>
        public ISet<string> HomeCompanionStars(string homeWorldName)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            if (homeWorldName == null || !_byName.ContainsKey(homeWorldName)) return result;
            foreach (var ancestor in RealHierarchy.GetAncestors(homeWorldName))
            {
                if (!IsStarPoint(ancestor)) continue;
                var stars = new List<string>();
                CollectStars(ancestor, stars);
                foreach (var star in stars) result.Add(star);
            }
            return result;
        }

        /// <summary>
        /// The body that lights <paramref name="bodyName"/>, on the real hierarchy: its nearest ancestor that is a star
        /// (a root counts) or a star point. A star point lights what orbits it from its own position, the centre of its
        /// stars; a planet of a planet point is lit by the star above the point. Null for a root and for unknown names.
        /// Physics (distances, magnitudes) reads this, never the seen hierarchy.
        /// </summary>
        public string LightSourceOf(string bodyName)
        {
            if (bodyName == null || !_byName.ContainsKey(bodyName)) return null;
            foreach (var ancestor in RealHierarchy.GetAncestors(bodyName))
            {
                var body = _byName[ancestor];
                if (IsPoint(ancestor) ? IsStarPoint(ancestor) : body.IsStar || body.IsRoot) return ancestor;
            }
            return null;
        }

        /// <summary>
        /// What carries a body around its light source: the body itself or the ancestor whose real parent is
        /// <see cref="LightSourceOf"/>. Null if the body has no light source.
        /// </summary>
        public BodyDescriptor OrbitAroundLight(string bodyName)
        {
            var light = LightSourceOf(bodyName);
            if (light == null) return null;
            var current = bodyName;
            while (current != null)
            {
                var parent = RealHierarchy.GetParent(current);
                if (parent == light) return _byName[current];
                current = parent;
            }
            return null;
        }

        /// <summary>
        /// The semi-major axis of <see cref="OrbitAroundLight"/>: for the home world, the home orbit radius that the
        /// magnitude is measured against. A home world inside a planet point gives the point's; one that orbits a
        /// star of a star point gives its own. 0 if unknown.
        /// </summary>
        public double LightOrbitRadius(string bodyName)
        {
            var orbit = OrbitAroundLight(bodyName);
            return orbit != null ? orbit.SemiMajorAxis : 0;
        }

        private void Build()
        {
            foreach (var body in _real)
            {
                var parent = RealHierarchy.GetParent(body.Name);
                if (parent != null)
                {
                    if (!_children.TryGetValue(parent, out var list))
                    {
                        list = new List<string>();
                        _children[parent] = list;
                    }
                    list.Add(body.Name);
                }
                // Not the root, not the home world, and it has a parent: the KSP layer decides "draws nothing".
                if (body.IsPoint && !body.IsRoot && !body.IsHomeWorld && parent != null)
                {
                    _points.Add(body.Name);
                    _pointSet.Add(body.Name);
                }
            }

            foreach (var point in _points)
            {
                _primary[point] = ChoosePrimary(point);
                _starPoint[point] = HasStar(point);
            }

            foreach (var body in _real)
            {
                if (_pointSet.Contains(body.Name)) continue;
                string parentName;
                var sma = body.SemiMajorAxis;
                var parent = RealHierarchy.GetParent(body.Name);
                if (parent == null)
                {
                    parentName = null;
                }
                else if (!_pointSet.Contains(parent))
                {
                    parentName = parent;
                }
                else if (body.IsStar)
                {
                    // A star of a star point stands where the outermost point is, side by side with its partners.
                    var top = Outermost(parent);
                    parentName = RealHierarchy.GetParent(top);
                    sma = _byName[top].SemiMajorAxis;
                }
                else
                {
                    var head = _primary[parent];
                    if (head != body.Name)
                    {
                        parentName = head;
                    }
                    else
                    {
                        var node = Node(parent);
                        parentName = node.Key;
                        sma = node.Value;
                    }
                }
                _seen.Add(Copy(body, parentName, sma));
            }
        }

        /// <summary>
        /// Where the primary of planet point <paramref name="point"/> stands: the point's seen parent and its
        /// semi-major axis. A point inside another point whose primary is the same body defers to the outer one.
        /// </summary>
        private KeyValuePair<string, double> Node(string point)
        {
            var parent = RealHierarchy.GetParent(point);
            var sma = _byName[point].SemiMajorAxis;
            if (!_pointSet.Contains(parent)) return new KeyValuePair<string, double>(parent, sma);
            if (_primary[parent] != _primary[point]) return new KeyValuePair<string, double>(_primary[parent], sma);
            return Node(parent);
        }

        private string ChoosePrimary(string point)
        {
            var candidates = new List<string>();
            CollectCandidates(point, candidates);
            if (candidates.Count == 0) return null;

            var stars = new List<string>();
            foreach (var name in candidates)
            {
                if (_byName[name].IsStar) stars.Add(name);
            }
            var pool = stars.Count > 0 ? stars : candidates;

            string best = null;
            foreach (var name in pool)
            {
                if (best == null) { best = name; continue; }
                var radius = _byName[name].Radius;
                var bestRadius = _byName[best].Radius;
                if (radius > bestRadius || (radius == bestRadius && _order[name] < _order[best])) best = name;
            }
            return best;
        }

        /// <summary>The bodies that compete to take a point's place: its children, a child point counted as its primary.</summary>
        private void CollectCandidates(string point, List<string> into)
        {
            foreach (var child in RealChildren(point))
            {
                if (!_pointSet.Contains(child)) { into.Add(child); continue; }
                CollectCandidates(child, into);
            }
        }

        private bool HasStar(string point)
        {
            foreach (var child in RealChildren(point))
            {
                if (_pointSet.Contains(child) ? HasStar(child) : _byName[child].IsStar) return true;
            }
            return false;
        }

        private void CollectStars(string point, List<string> into)
        {
            foreach (var child in RealChildren(point))
            {
                if (_pointSet.Contains(child)) CollectStars(child, into);
                else if (_byName[child].IsStar) into.Add(child);
            }
        }

        /// <summary>The outermost point of the chain of points that holds <paramref name="point"/>.</summary>
        private string Outermost(string point)
        {
            var top = point;
            while (true)
            {
                var parent = RealHierarchy.GetParent(top);
                if (parent == null || !_pointSet.Contains(parent)) return top;
                top = parent;
            }
        }

        private static BodyDescriptor Copy(BodyDescriptor body, string parentName, double semiMajorAxis) =>
            new BodyDescriptor(body.Name, parentName, body.IsHomeWorld, body.IsRoot, body.Radius, semiMajorAxis,
                body.IsStar, isPoint: false);
    }
}
