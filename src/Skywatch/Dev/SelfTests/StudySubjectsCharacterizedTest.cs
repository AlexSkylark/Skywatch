#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every Skywatch study subject in the R&amp;D data belongs to a registered body visible as Characterized, and its
    /// science does not exceed its cap. Skipped without R&amp;D or study subjects. Lowering a studied body in the
    /// DevWindow makes this fail on purpose.
    /// </summary>
    internal sealed class StudySubjectsCharacterizedTest : ISelfTest
    {
        public string Id => "study-subjects-characterized";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION) &&
            SkywatchScenario.Instance != null && ResearchAndDevelopment.Instance != null;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var offenders = new List<string>();
            var count = 0;
            foreach (var subject in ResearchAndDevelopment.GetSubjects())
            {
                if (!StudySubjects.IsStudySubject(subject)) continue;
                count++;
                var body = StudySubjects.BodyOf(subject);
                if (body == null || !scenario.Ledger.IsRegistered(body.bodyName) ||
                    DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, body.bodyName) < DiscoveryState.Characterized)
                    offenders.Add(subject.id + " (body not characterized)");
                if (subject.science > subject.scienceCap + 0.01f)
                    offenders.Add($"{subject.id} ({subject.science} of {subject.scienceCap})");
            }
            return count == 0 ? null : SelfTestResult.FailIfAny(Id, "unexpected study subjects", offenders);
        }
    }
}
#endif
