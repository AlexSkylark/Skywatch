#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Activities;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Survey;
using Skywatch.Observatory.Instrument;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Running activities are consistent: at most one per instrument and per target body, end not before start, every
    /// instrument exists, none is past its end (the controller completes a due activity on the next frame; the checks run
    /// later), and every observation or study targets an existing body still in its source stage (otherwise it should
    /// have been stopped), and every sector survey names a sector 1 to 8 with a capability that surveys sectors.
    /// </summary>
    internal sealed class ObservatoryActivityValidTest : ISelfTest
    {
        public string Id => "observatory-activity-valid";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && SkywatchScenario.Instance.Observatory != null;

        public SelfTestResult Run()
        {
            var state = SkywatchScenario.Instance.Observatory;
            var problems = new List<string>();
            var busy = new HashSet<string>();
            var targets = new HashSet<string>();
            var now = Planetarium.GetUniversalTime();
            foreach (var activity in state.Activities)
            {
                if (activity.EndUT < activity.StartUT) problems.Add($"activity {activity.Number} ends before it starts");
                if (activity.IsDue(now)) problems.Add($"activity {activity.Number} is past its end and was not completed");
                if (ActivityKinds.TryGetAction(activity.Kind, out _))
                {
                    if (!targets.Add(activity.TargetBody)) problems.Add($"{activity.TargetBody} is the target of two activities");
                    if (ActivityRules.IsStopped(activity, SkywatchScenario.Instance.Ledger))
                        problems.Add($"activity {activity.Number} should have been stopped ({activity.TargetBody})");
                }
                if (activity.Kind == ActivityKinds.SurveySector)
                {
                    if (!Core.Sectors.SectorKeys.ParseRegion(activity.Region).HasValue)
                        problems.Add($"activity {activity.Number} surveys invalid sector '{activity.Region}'");
                    foreach (var instrument in activity.Instruments)
                    {
                        if (!instrument.Capability.Supports(Core.Observation.ObservationTypes.SectorSurvey))
                            problems.Add($"activity {activity.Number} surveys a sector with an instrument that cannot");
                    }
                }
                foreach (var instrument in activity.Instruments)
                {
                    if (instrument.Id != KscObservatory.Id) problems.Add($"activity {activity.Number} uses unknown instrument {instrument.Id}");
                    if (!busy.Add(instrument.Id)) problems.Add($"instrument {instrument.Id} runs two activities");
                }
            }
            return SelfTestResult.FailIfAny(Id, $"{state.Activities.Count} activities", problems);
        }
    }
}
#endif
