using System.Collections.Generic;
using UnityEngine;

namespace Skywatch.Visibility
{
    /// <summary>
    /// Hides and restores a body's scaled-space mesh (what Tracking Station, map view and the flight
    /// camera draw). The scaled body lives for the whole session and is shared by every scene.
    ///
    /// The game re-enables renderers every frame (ScaledSpaceFader.Update, AtmosphereFromGround.LateUpdate),
    /// so the components that drive them are disabled too. Only components that were enabled are touched,
    /// and restoring re-enables exactly those: anything the game or a planet pack hides on its own
    /// (Kopernicus invisibleScaledSpace, barycenters) stays hidden. The scaled body GameObject itself is
    /// never deactivated: it is the body's MapObject.
    /// </summary>
    internal static class ScaledMeshHider
    {
        private sealed class HiddenRecord
        {
            public readonly List<Behaviour> Behaviours = new List<Behaviour>();
            public readonly List<Renderer> Renderers = new List<Renderer>();
        }

        private static readonly Dictionary<CelestialBody, HiddenRecord> Hidden =
            new Dictionary<CelestialBody, HiddenRecord>();

        public static bool IsHidden(CelestialBody body) => body != null && Hidden.ContainsKey(body);

        /// <summary>True if Skywatch disabled this renderer (for the self-tests).</summary>
        public static bool WasDisabledBySkywatch(CelestialBody body, Renderer renderer)
        {
            return body != null && Hidden.TryGetValue(body, out var record) && record.Renderers.Contains(renderer);
        }

        public static void Hide(CelestialBody body)
        {
            if (body == null || body.scaledBody == null || Hidden.ContainsKey(body)) return;

            var record = new HiddenRecord();
            var root = body.scaledBody;

            // Drivers first, so nothing turns a renderer back on in between.
            foreach (var fader in root.GetComponentsInChildren<ScaledSpaceFader>(true))
                DisableBehaviour(record, fader);
            foreach (var atmosphere in root.GetComponentsInChildren<AtmosphereFromGround>(true))
                DisableBehaviour(record, atmosphere);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || !renderer.enabled) continue;
                renderer.enabled = false;
                record.Renderers.Add(renderer);
            }

            Hidden[body] = record;
            Log.Debug($"Mesh hidden: {body.bodyName} ({record.Behaviours.Count} drivers, {record.Renderers.Count} renderers).");
        }

        public static void Restore(CelestialBody body)
        {
            if (body == null || !Hidden.TryGetValue(body, out var record)) return;
            Hidden.Remove(body);

            foreach (var renderer in record.Renderers)
            {
                if (renderer != null) renderer.enabled = true;
            }
            foreach (var behaviour in record.Behaviours)
            {
                if (behaviour != null) behaviour.enabled = true;
            }
            Log.Debug($"Mesh restored: {body.bodyName}.");
        }

        /// <summary>Restores every body (game unloaded): no hidden state may leak into another save.</summary>
        public static void RestoreAll()
        {
            foreach (var body in new List<CelestialBody>(Hidden.Keys))
                Restore(body);
            Hidden.Clear();
        }

        private static void DisableBehaviour(HiddenRecord record, Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            record.Behaviours.Add(behaviour);
        }
    }
}
