#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Reading every body again now gives the same points as the session's first reading (the one that discovery uses).
    /// Skywatch hides meshes after that first reading, and the game's own fader changes a drawn body's renderers all the
    /// time: if the second reading differed, a body could change from a point to a body, or the reverse, mid-session.
    /// What Skywatch itself disabled counts as drawn in the reading, so a hidden planet is never taken for a point.
    /// </summary>
    internal sealed class PointsReadOnceTest : ISelfTest
    {
        public string Id => "points-read-once";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && FlightGlobals.Bodies != null;

        public SelfTestResult Run()
        {
            var offenders = new List<string>();
            var points = 0;
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null) continue;
                var session = SkywatchScenario.IsPoint(body);
                if (session) points++;
                var now = SkywatchScenario.ReadPointNow(body);
                if (session != now) offenders.Add($"{body.bodyName} was {(session ? "a point" : "a body")}, reads as {(now ? "a point" : "a body")} now");
            }
            return SelfTestResult.FailIfAny(Id, $"readings differ ({points} points in the session)", offenders);
        }
    }
}
#endif
