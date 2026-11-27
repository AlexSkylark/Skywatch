using System.Collections.Generic;

namespace Skywatch.Visibility
{
    /// <summary>
    /// Keeps non-focusable bodies out of the map camera's target list (PlanetariumCamera.targets), which
    /// drives Tab cycling, double-click picking and the nearest-target fallback. Other focus paths are
    /// covered by the PlanetariumCamera.SetTarget patch.
    ///
    /// Only entries Skywatch removed are put back, at their original position, so Tab order and MapView's
    /// saved focus index stay stable. Bodies the game or Kopernicus left out of the list (unselectable
    /// bodies, barycenters) are never added. The list object is read fresh every time: Kopernicus replaces it.
    /// </summary>
    internal static class FocusTargets
    {
        private static readonly List<MapObject> Removed = new List<MapObject>();
        private static List<MapObject> _originalOrder;
        private static List<MapObject> _knownList;

        public static bool WasRemovedBySkywatch(MapObject mapObject) =>
            mapObject != null && Removed.Contains(mapObject);

        /// <summary>Removes or restores each body's entry according to the presentation cache.</summary>
        public static void Apply(IList<CelestialBody> bodies)
        {
            var camera = PlanetariumCamera.fetch;
            if (camera == null || camera.targets == null || bodies == null) return;

            if (!ReferenceEquals(camera.targets, _knownList))
            {
                // New or replaced list: what we removed from the old one is not ours to restore here.
                Removed.Clear();
                _knownList = camera.targets;
                _originalOrder = new List<MapObject>(camera.targets);
            }

            foreach (var body in bodies)
            {
                if (body == null) continue;
                var mapObject = body.MapObject;
                if (mapObject == null) continue;

                if (PresentationCache.BlocksFocus(body))
                {
                    if (!camera.targets.Contains(mapObject)) continue;
                    // RemoveTarget (not targets.Remove) refocuses if this was the current target.
                    camera.RemoveTarget(mapObject);
                    Removed.Add(mapObject);
                }
                else if (Removed.Contains(mapObject))
                {
                    Removed.Remove(mapObject);
                    if (!camera.targets.Contains(mapObject))
                        camera.targets.Insert(InsertIndex(camera.targets, mapObject), mapObject);
                }
            }
        }

        /// <summary>Puts back everything Skywatch removed (game unloaded).</summary>
        public static void RestoreAll()
        {
            var camera = PlanetariumCamera.fetch;
            if (camera != null && camera.targets != null && ReferenceEquals(camera.targets, _knownList))
            {
                foreach (var mapObject in Removed)
                {
                    if (mapObject != null && !camera.targets.Contains(mapObject))
                        camera.targets.Insert(InsertIndex(camera.targets, mapObject), mapObject);
                }
            }
            Removed.Clear();
            _knownList = null;
            _originalOrder = null;
        }

        /// <summary>Index that keeps the original order: after every entry that preceded it originally.</summary>
        private static int InsertIndex(List<MapObject> targets, MapObject mapObject)
        {
            if (_originalOrder == null) return targets.Count;
            var originalIndex = _originalOrder.IndexOf(mapObject);
            if (originalIndex < 0) return targets.Count;

            var index = 0;
            for (var i = 0; i < targets.Count; i++)
            {
                var other = _originalOrder.IndexOf(targets[i]);
                if (other >= 0 && other < originalIndex) index = i + 1;
            }
            return index;
        }
    }
}
