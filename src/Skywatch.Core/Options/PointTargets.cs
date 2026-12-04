using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Options
{
    /// <summary>
    /// A point is never a target (docs/specs/v0.1-points.md, "Discovery"). A save written when a barycenter counted as a
    /// body can hold a running activity on it: it is stopped on load and what it cost is given back, like the activities
    /// a save with discovery off cancels.
    /// </summary>
    public static class PointTargets
    {
        /// <summary>Removes every running activity whose target is a point from the state; returns them.</summary>
        public static IList<CancelledActivity> CancelRunning(ObservatoryState state, SeenSystem system, GameModeKind mode)
        {
            var result = new List<CancelledActivity>();
            if (state == null || system == null) return result;

            foreach (var activity in new List<Activity>(state.Activities))
            {
                if (activity.TargetBody == null || !system.IsPoint(activity.TargetBody)) continue;
                if (!state.Remove(activity)) continue;
                result.Add(new CancelledActivity(activity, mode == GameModeKind.Career ? activity.Cost : 0));
            }
            return result;
        }
    }
}
