using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Options
{
    /// <summary>An activity stopped because the save has discovery off, and what is given back for it.</summary>
    public sealed class CancelledActivity
    {
        public CancelledActivity(Activity activity, double refund)
        {
            Activity = activity;
            Refund = refund;
        }

        public Activity Activity { get; }

        /// <summary>Funds charged when it started; 0 if it was free or its cost was not recorded.</summary>
        public double Refund { get; }
    }

    /// <summary>
    /// A save with discovery off (edited by hand, or written by a tool) can still hold running activities. They are
    /// cancelled and what they cost is refunded; the Observatory offers none from then on.
    /// </summary>
    public static class DiscoveryOff
    {
        /// <summary>Removes every running activity from the state when the options ask for it; returns them.</summary>
        public static IList<CancelledActivity> CancelRunning(ObservatoryState state, GameModeKind mode,
            GameOptions options)
        {
            var result = new List<CancelledActivity>();
            if (state == null || (options ?? GameOptions.Defaults).DiscoveryOn) return result;
            if (mode != GameModeKind.Career && mode != GameModeKind.Science) return result;

            foreach (var activity in new List<Activity>(state.Activities))
            {
                if (!state.Remove(activity)) continue;
                result.Add(new CancelledActivity(activity, mode == GameModeKind.Career ? activity.Cost : 0));
            }
            return result;
        }
    }
}
