#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every body whose visible state is <see cref="_state"/> is presented as the table in Core says
    /// (BodyPresentation). Skipped (no line) when no body has that state. One instance per state:
    /// unknown-bodies-hidden, resolved-orbit-only, surveyed-not-targetable, characterized-full.
    /// </summary>
    internal sealed class PresentationStateTest : ISelfTest
    {
        private readonly DiscoveryState _state;

        public PresentationStateTest(string id, DiscoveryState state)
        {
            Id = id;
            _state = state;
        }

        public string Id { get; }

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && FlightGlobals.Bodies != null;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var expected = BodyPresentation.For(_state);
            var offenders = new List<string>();
            var checkedBodies = 0;
            var targetProblem = false;

            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null) continue;
                if (DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, body.bodyName) != _state) continue;
                checkedBodies++;

                var problems = PresentationCheck.Mismatches(expected, PresentationObserver.Observe(body, expected));
                if (problems.Count == 0) continue;
                foreach (var problem in problems)
                {
                    if (problem.StartsWith("target")) targetProblem = true;
                }
                offenders.Add(PresentationCheck.Describe(body.bodyName, problems));
            }

            if (checkedBodies == 0) return null;
            if (offenders.Count == 0) return SelfTestResult.Pass(Id);

            var detail = "wrong presentation: " + string.Join(", ", offenders);
            if (targetProblem)
            {
                detail += "; target is read from the guard decision (weaker check), SetVesselTarget patch " +
                          (PresentationObserver.TargetPatchInstalled() ? "installed" : "NOT installed");
            }
            return SelfTestResult.Fail(Id, detail);
        }
    }
}
#endif
