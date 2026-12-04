#if DEBUG
using System;
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Activities;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.PerSave;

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
                    PointRules.StateOf(scenario.Ledger, scenario.Seen, body.bodyName) < DiscoveryState.Resolved)
                {
                    offenders.Add(subject.id + " (body not visible)");
                    continue;
                }
                var raw = body.scienceValues != null ? body.scienceValues.InSpaceHighDataValue : (double?)null;
                // The rewards option can be lowered after science was paid: what a subject holds is then judged against the
                // largest option, and it may stand above its current cap, which only has to be the one the option gives.
                var largest = new GameOptions(true, false, true, GameOptions.MaxFactor, 1);
                var ceiling = Rewards.CampaignCeiling(scenario.Ledger.Get(body.bodyName), raw, SettingsLoader.Current, largest);
                var cap = Rewards.CampaignCap(raw, SettingsLoader.Current, OptionsReader.Current());
                if (subject.science > ceiling + Tolerance || Math.Abs(subject.scienceCap - cap) > Tolerance)
                    offenders.Add($"{subject.id} ({subject.science} of {subject.scienceCap}, stages allow {ceiling}, cap should be {cap})");
            }
            return count == 0 ? null : SelfTestResult.FailIfAny(Id, "unexpected campaigns", offenders);
        }
    }
}
#endif
