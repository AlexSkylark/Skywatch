#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Core.Survey;
using Skywatch.Observatory;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every observing campaign in the R&amp;D data belongs to a registered body visible as Resolved or above, and holds
    /// no more than the shares of the stages that body has reached, nor more than its cap. Skipped without R&amp;D or
    /// campaigns. Lowering an already paid body in the DevWindow makes this fail on purpose.
    /// </summary>
    internal sealed class CampaignSubjectsVisibleTest : ISelfTest
    {
        private const float Tolerance = 0.01f;

        public string Id => "campaign-subjects-visible";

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
                if (!CampaignSubjects.IsCampaignSubject(subject)) continue;
                count++;
                var body = CampaignSubjects.BodyOf(subject);
                if (body == null || !scenario.Ledger.IsRegistered(body.bodyName) ||
                    DiscoveryVisibility.VisibleState(scenario.Ledger, scenario.Hierarchy, body.bodyName) < DiscoveryState.Resolved)
                {
                    offenders.Add(subject.id + " (body not visible)");
                    continue;
                }
                var raw = body.scienceValues != null ? body.scienceValues.InSpaceHighDataValue : (double?)null;
                var ceiling = Rewards.CampaignCeiling(scenario.Ledger.Get(body.bodyName), raw, SettingsLoader.Current);
                if (subject.science > ceiling + Tolerance || subject.science > subject.scienceCap + Tolerance)
                    offenders.Add($"{subject.id} ({subject.science} of {subject.scienceCap}, stages allow {ceiling})");
            }
            return count == 0 ? null : SelfTestResult.FailIfAny(Id, "unexpected campaigns", offenders);
        }
    }
}
#endif
